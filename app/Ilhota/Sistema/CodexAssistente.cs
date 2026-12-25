using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Ilhota.Sistema;

// Cliente local do protocolo oficial Codex app-server (JSONL/stdio).
// A sessão Ilhota é separada das sessões abertas no aplicativo oficial.
static class CodexAssistente
{
    static readonly SemaphoreSlim inicio = new(1, 1), envio = new(1, 1);
    static Cliente cliente;
    static string thread = "", turno = "", loginId = "";
    static volatile bool ocupado, entrando, instalando;
    static CancellationTokenSource ciclo = new();
    static string Home => Path.Combine(Dados.PastaLocal, "assistente-codex");
    static string Trabalho => Path.Combine(Home, "trabalho");
    static void Emitir(object o) => Assistente.Emitir("chatgpt", o);
    static JsonElement Prop(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? v : default;
    static string Str(JsonElement e, string k) => Prop(e, k) is var v && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    static bool Sim(JsonElement e, string k) => Prop(e, k).ValueKind == JsonValueKind.True;

    public static string Achar()
    {
        var raiz = CodexInstalacao.Raiz(Home);
        if (CodexInstalacao.Completo(raiz)) return CodexInstalacao.Executavel(raiz);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var perfilCodex = Environment.GetEnvironmentVariable("CODEX_HOME");
        if (string.IsNullOrWhiteSpace(perfilCodex)) perfilCodex = Path.Combine(user, ".codex");
        var pastas = new[] { Environment.GetEnvironmentVariable("CODEX_INSTALL_DIR"), Path.Combine(local, "Programs", "OpenAI", "Codex", "bin"),
            Path.Combine(perfilCodex, "packages", "standalone", "current", "bin"), Path.Combine(perfilCodex, "packages", "standalone", "current"),
            Path.Combine(user, ".local", "bin"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm"),
            Path.Combine(local, "Microsoft", "WinGet", "Links") }
            .Concat(((Environment.GetEnvironmentVariable("PATH") ?? "") + ";" + (Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? "")).Split(';'));
        foreach (var d in pastas.Where(x => !string.IsNullOrWhiteSpace(x)))
            foreach (var exe in new[] { "codex.exe", "codex.cmd" })
            {
                try
                {
                    var p = Path.Combine(d.Trim().Trim('"'), exe);
                    if (Path.IsPathFullyQualified(p) && File.Exists(p)) return p;
                }
                catch (ArgumentException) { }
            }
        return null;
    }

    public static async Task<(bool ok, string erro)> Instalar()
    {
        if (instalando) return (true, "");
        instalando = true;
        try
        {
            return await CodexInstalacao.Instalar(Home, texto => Emitir(new { tipo = "instalando", texto }));
        }
        finally { instalando = false; }
    }

    static async Task<Cliente> Conectar()
    {
        await inicio.WaitAsync();
        try
        {
            if (cliente?.Vivo == true) return cliente;
            var exe = Achar() ?? throw new InvalidOperationException("Codex não instalado.");
            Directory.CreateDirectory(Trabalho);
            var psi = Assistente.Inicio(exe, "app-server --listen stdio://");
            psi.WorkingDirectory = Trabalho;
            psi.Environment["CODEX_HOME"] = Home;
            psi.Environment["ILHOTA_ASSISTENTE_INTERNO"] = "1";
            // Não usar uma chave API do ambiente por engano; o login gerenciado é obrigatório.
            psi.Environment.Remove("OPENAI_API_KEY");
            psi.RedirectStandardInput = true; psi.StandardInputEncoding = new UTF8Encoding(false);
            var c = new Cliente(Process.Start(psi));
            cliente = c;
            thread = turno = "";
            try
            {
                await c.Rpc("initialize", new { clientInfo = new { name = "ilhota", title = "Ilhota", version = Dados.Versao }, capabilities = new { experimentalApi = true } });
                c.Escrever(new { method = "initialized" });
                return c;
            }
            catch { c.Fechar(); if (cliente == c) cliente = null; throw; }
        }
        finally { inicio.Release(); }
    }

    public static async Task<Dictionary<string, object>> Estado()
    {
        var r = new Dictionary<string, object> { ["ia"] = "chatgpt", ["instalado"] = Achar() != null, ["logado"] = false, ["ocupado"] = ocupado, ["entrando"] = entrando, ["instalando"] = instalando, ["externa"] = PonteExterna.Habilitada("chatgpt") };
        if (instalando || !(bool)r["instalado"]) return r;
        try
        {
            var c = await Conectar();
            var a = await c.Rpc("account/read", new { refreshToken = false });
            r["logado"] = Str(Prop(a, "account"), "type") == "chatgpt";
        }
        catch { r["erro"] = "Não consegui consultar o Codex. Confira a instalação e tente novamente."; }
        return r;
    }

    public static async Task Entrar()
    {
        if (entrando) return;
        entrando = true;
        Emitir(new { tipo = "entrando" });
        try
        {
            var c = await Conectar();
            var r = await c.Rpc("account/login/start", new { type = "chatgpt", useHostedLoginSuccessPage = true, appBrand = "chatgpt" });
            loginId = Str(r, "loginId");
            var url = Str(r, "authUrl");
            if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme != "https" ||
                !(u.Host == "chatgpt.com" || u.Host == "auth.openai.com" || u.Host == "openai.com"))
                throw new InvalidOperationException("Endereço de login inesperado.");
            // A senha e o código da conta ficam na página oficial.
            Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
        }
        catch
        {
            entrando = false;
            Emitir(new { tipo = "erroLogin", texto = "Não consegui iniciar o login do ChatGPT. Tente novamente." });
            var r = await Estado(); r["tipo"] = "estado"; Emitir(r);
        }
    }

    public static async Task CancelarLogin()
    {
        var c = cliente; string id = loginId;
        entrando = false; loginId = "";
        if (c?.Vivo == true && id != "") { try { await c.Rpc("account/login/cancel", new { loginId = id }); } catch { } }
        var r = await Estado(); r["tipo"] = "estado"; Emitir(r);
    }

    public static async Task<object> Uso()
    {
        try
        {
            var r = await (await Conectar()).Rpc("account/rateLimits/read", new { });
            return Limites(r);
        }
        catch { return null; }
    }

    internal static object Limites(JsonElement r)
    {
        var rl = Prop(r, "rateLimits");
        var porId = Prop(r, "rateLimitsByLimitId");
        if (Prop(porId, "codex").ValueKind == JsonValueKind.Object) rl = Prop(porId, "codex");
        object Janela(JsonElement v)
        {
            if (v.ValueKind != JsonValueKind.Object || Prop(v, "usedPercent").ValueKind != JsonValueKind.Number || !Prop(v, "usedPercent").TryGetDouble(out var u)) return null;
            string volta = null;
            if (Prop(v, "resetsAt").ValueKind == JsonValueKind.Number && Prop(v, "resetsAt").TryGetInt64(out var epoch))
                try { volta = DateTimeOffset.FromUnixTimeSeconds(epoch).ToString("o"); } catch { }
            int? minutos = Prop(v, "windowDurationMins").ValueKind == JsonValueKind.Number && Prop(v, "windowDurationMins").TryGetInt32(out var m) ? m : null;
            return new { usado = Math.Clamp(u, 0, 100), volta, minutos };
        }
        return new { cinco = Janela(Prop(rl, "primary")), semana = Janela(Prop(rl, "secondary")), plano = Str(rl, "planType") };
    }

    static object[] Ferramentas() => Assistente.Ferramentas.Lista
        .Select(o => JsonSerializer.SerializeToElement(o)).Select(e => (object)new
        { type = "function", name = Str(e, "name"), description = Str(e, "description"), inputSchema = Prop(e, "inputSchema") })
        .ToArray();

    public static async Task Enviar(string texto)
    {
        await envio.WaitAsync();
        try
        {
            if (ocupado || string.IsNullOrWhiteSpace(texto)) return;
            var c = await Conectar();
            var a = await c.Rpc("account/read", new { refreshToken = false });
            if (Str(Prop(a, "account"), "type") != "chatgpt") throw new InvalidOperationException("É preciso entrar na conta ChatGPT.");
            if (thread == "")
            {
                var r = await c.Rpc("thread/start", new
                {
                    cwd = Trabalho, approvalPolicy = "never", sandbox = "read-only",
                    serviceName = "ilhota", ephemeral = true,
                    developerInstructions = Assistente.Instrucoes().Replace("mcp__ilhota__", "") +
                        "\nUse as ferramentas da Ilhota, não execute comandos para contornar os cartões de permissão. Para ler/escrever texto use ler_arquivo/escrever_arquivo; para perguntas use perguntar.",
                    dynamicTools = Ferramentas()
                });
                thread = Str(Prop(r, "thread"), "id");
                if (thread == "") throw new InvalidOperationException("O Codex não iniciou a conversa.");
            }
            ciclo.Cancel(); ciclo = new CancellationTokenSource();
            turno = ""; ocupado = true;
            Emitir(new { tipo = "eu", texto });
            var t = await c.Rpc("turn/start", new { threadId = thread, input = new[] { new { type = "text", text = texto } },
                approvalPolicy = "never", sandboxPolicy = new { type = "readOnly" } });
            if (ocupado && cliente == c) turno = Str(Prop(t, "turn"), "id");
        }
        catch
        {
            ocupado = false; ciclo.Cancel(); Interacoes.Cancelar("chatgpt");
            Emitir(new { tipo = "erro", texto = "Não consegui iniciar a conversa do ChatGPT. Confira o login e a versão do Codex." });
            Emitir(new { tipo = "fim" });
        }
        finally { envio.Release(); }
    }

    public static async Task Parar()
    {
        var c = cliente;
        ciclo.Cancel(); Interacoes.Cancelar("chatgpt");
        if (c?.Vivo != true || thread == "" || turno == "") { Nova(); return; }
        try { await c.Rpc("turn/interrupt", new { threadId = thread, turnId = turno }); }
        catch { Nova(); }
    }

    public static void Nova()
    {
        ciclo.Cancel(); Interacoes.Cancelar("chatgpt");
        var c = cliente; cliente = null; c?.Fechar();
        thread = turno = loginId = ""; ocupado = entrando = false;
        Emitir(new { tipo = "nova" });
    }

    static bool DaConversa(JsonElement p) => thread != "" && Str(p, "threadId") == thread;
    static bool DoTurno(JsonElement p) => DaConversa(p) && ocupado && (turno == "" || Str(p, "turnId") == turno);
    static void Evento(Cliente c, string metodo, JsonElement p)
    {
        if (cliente != c) return;
        switch (metodo)
        {
            case "account/login/completed":
                if (loginId != "" && Str(p, "loginId") != loginId) return;
                entrando = false; loginId = "";
                _ = Task.Run(async () => { if (!Sim(p, "success")) Emitir(new { tipo = "erroLogin", texto = "Login não concluído." }); var r = await Estado(); r["tipo"] = "estado"; Emitir(r); });
                return;
            case "account/rateLimits/updated": Emitir(new { tipo = "uso", uso = Limites(p) }); return;
            case "turn/started":
                if (DaConversa(p) && ocupado) { turno = Str(Prop(p, "turn"), "id"); Emitir(new { tipo = "pensando" }); }
                return;
            case "turn/completed":
                if (!DaConversa(p) || !ocupado || (turno != "" && Str(Prop(p, "turn"), "id") != turno)) return;
                ocupado = false; ciclo.Cancel(); Interacoes.Cancelar("chatgpt");
                if (Str(Prop(p, "turn"), "status") == "failed") Emitir(new { tipo = "erro", texto = "O ChatGPT não concluiu esta resposta." });
                turno = ""; Emitir(new { tipo = "fim" }); return;
        }
        if (!DoTurno(p)) return;
        if (metodo == "item/agentMessage/delta") Emitir(new { tipo = "delta", texto = Str(p, "delta") });
        if (metodo is "item/started" or "item/completed")
        {
            var item = Prop(p, "item"); var id = Str(item, "id"); var tipo = Str(item, "type");
            if (tipo == "agentMessage" && metodo == "item/completed") Emitir(new { tipo = "mensagemFim", texto = Str(item, "text") });
            if (tipo is "dynamicToolCall" or "commandExecution" or "webSearch")
            {
                if (metodo == "item/started") Emitir(new { tipo = "passo", id, texto = tipo == "dynamicToolCall" ? "Usando " + Str(item, "tool").Replace('_', ' ') : tipo == "webSearch" ? "Pesquisando na internet" : "Consultando arquivos" });
                else Emitir(new { tipo = "passoFeito", id, erro = Str(item, "status") == "failed" });
            }
        }
    }

    static async Task Pedido(Cliente c, JsonElement id, string metodo, JsonElement p, CancellationToken token)
    {
        try
        {
            if (cliente != c || !DoTurno(p) || token.IsCancellationRequested)
            { c.Erro(id, "Solicitação fora da conversa ativa."); return; }
            if (metodo == "item/tool/call")
            {
                string nome = Str(p, "tool");
                var args = Prop(p, "arguments");
                string texto = await Assistente.Ferramentas.Chamar("chatgpt", nome, args, token);
                c.Resposta(id, new { contentItems = new[] { new { type = "inputText", text = texto } }, success = !token.IsCancellationRequested });
            }
            else if (metodo is "item/tool/requestUserInput" or "tool/requestUserInput")
            {
                var qs = Assistente.Perguntas(p, true);
                if (qs.Length == 0) { c.Erro(id, "Nenhuma pergunta válida."); return; }
                var d = await Interacoes.Pedir("chatgpt", "ChatGPT tem uma pergunta", "", perguntas: qs, cancelamento: token);
                if (!d.sim || token.IsCancellationRequested) { c.Resposta(id, new { answers = new { } }); return; }
                c.Resposta(id, new { answers = d.respostas.ToDictionary(x => x.Key, x => new { answers = x.Value }) });
            }
            // Sem escalonamento de shell, configurações ou acesso arbitrário. As
            // permissões da Ilhota ocorrem no executor das ferramentas, com o plano exato.
            else if (metodo is "item/commandExecution/requestApproval" or "item/fileChange/requestApproval")
                c.Resposta(id, new { decision = "decline" });
            else if (metodo == "item/permissions/requestApproval")
                c.Resposta(id, new { permissions = new { }, scope = "turn" });
            else c.Erro(id, "Esta solicitação deve ser tratada pelo aplicativo de origem.");
        }
        catch
        {
            try { c.Erro(id, "A ação foi cancelada ou não pôde ser executada."); } catch { }
        }
    }

    sealed class Cliente
    {
        readonly Process p;
        readonly object escritor = new();
        readonly ConcurrentDictionary<long, TaskCompletionSource<JsonElement>> pendentes = new();
        long contador;
        public bool Vivo { get { try { return !p.HasExited; } catch { return false; } } }
        public Cliente(Process processo)
        {
            p = processo;
            _ = Task.Run(Ler);
            _ = Task.Run(async () => { try { while (await p.StandardError.ReadLineAsync() != null) { } } catch { } });
        }
        public void Escrever(object m)
        {
            lock (escritor) { p.StandardInput.WriteLine(JsonSerializer.Serialize(m)); p.StandardInput.Flush(); }
        }
        public void Resposta(JsonElement id, object result) => Escrever(new { id, result });
        public void Erro(JsonElement id, string mensagem) => Escrever(new { id, error = new { code = -32000, message = mensagem } });
        public async Task<JsonElement> Rpc(string method, object pars)
        {
            long id = Interlocked.Increment(ref contador);
            var t = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
            pendentes[id] = t;
            try
            {
                Escrever(new { method, id, @params = pars });
                return await t.Task.WaitAsync(TimeSpan.FromSeconds(45));
            }
            finally { pendentes.TryRemove(id, out _); }
        }
        async Task Ler()
        {
            try
            {
                string linha;
                while ((linha = await p.StandardOutput.ReadLineAsync()) != null)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(linha);
                        var m = doc.RootElement; var metodo = Str(m, "method"); var id = Prop(m, "id");
                        if (metodo != "")
                        {
                            var par = Prop(m, "params").Clone();
                            if (id.ValueKind != JsonValueKind.Undefined)
                            {
                                var req = id.Clone(); var ct = ciclo.Token;
                                _ = Task.Run(() => Pedido(this, req, metodo, par, ct));
                            }
                            else Evento(this, metodo, par);
                        }
                        else if (id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out var n) && pendentes.TryRemove(n, out var t))
                        {
                            if (Prop(m, "error").ValueKind == JsonValueKind.Object) t.TrySetException(new InvalidOperationException("O Codex recusou " + n));
                            else t.TrySetResult(Prop(m, "result").Clone());
                        }
                    }
                    catch { Dados.Log("assistente ChatGPT: mensagem do protocolo não processada"); }
                }
            }
            catch { }
            finally
            {
                foreach (var t in pendentes.Values) t.TrySetException(new IOException("Codex encerrado."));
                if (cliente == this)
                {
                    cliente = null; thread = turno = loginId = "";
                    ciclo.Cancel(); Interacoes.Cancelar("chatgpt");
                    bool estava = ocupado; ocupado = entrando = false;
                    if (estava) Emitir(new { tipo = "erro", texto = "O Codex encerrou a conversa." });
                    Emitir(new { tipo = "fim" });
                }
                p.Dispose();
            }
        }
        public void Fechar() { try { if (!p.HasExited) p.Kill(true); } catch { } }
    }
}
