using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace Ilhota.Sistema;

// Parte 2: o assistente da ilha. Roda o Claude Code escondido (assinatura de quem usa, sem API paga):
//   claude -p --input-format stream-json --output-format stream-json --permission-prompt-tool stdio
// - A conversa vai e volta em JSON pelo stdin/stdout (um processo por conversa).
// - Quando ele quer fazer algo que precisa de permissão, o Claude Code pergunta para NÓS (control_request
//   "can_use_tool"); a ilha mostra o cartão Permitir/Negar e devolve a resposta.
// - As "mãos" na ilha e no PC são um servidor MCP aqui dentro (HTTP só em 127.0.0.1, com senha aleatória).
static class Assistente
{
    public static Action<object> ParaPagina = _ => { };          // Gerente manda para as ilhas: ilhota.assistente(...)
    public static Func<string, Task<string>> PerguntarPagina;   // roda JS na página e devolve o resultado (agenda e tempo)

    static Process proc, loginClaude; static string urlLoginClaude; static StreamWriter entrada; static readonly object trava = new();
    static string pastaTrabalho;
    static readonly SemaphoreSlim envio = new(1, 1);
    static CancellationTokenSource ciclo = new();
    public static Action<object> ParaChatGPT = _ => { };
    public static void Emitir(string ia, object o) { if (ia == "chatgpt") ParaChatGPT(o); else ParaPagina(o); }
    static readonly ConcurrentDictionary<string, List<(string de, string para)>> desfazer = new();
    static volatile bool trabalhando, instalando;
    static readonly SemaphoreSlim instalacao = new(1, 1);
    static bool recebeuTexto;
    static readonly SemaphoreSlim ligacao = new(1, 1);

    // ---------------------------------------------------------------- onde está o Claude Code
    public static string AcharClaude()
    {
        var gerenciado = ClaudeInstalacao.Achar(ClaudeInstalacao.Home);
        if (gerenciado != null) return gerenciado;
        string perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var l = new List<string>
        {
            Path.Combine(perfil, ".local", "bin", "claude.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet", "Links", "claude.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "npm", "claude.cmd"),
        };
        foreach (var d in ((Environment.GetEnvironmentVariable("PATH") ?? "") + ";" + (Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? "")).Split(';'))
        {
            var dir = d.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(dir)) continue;
            l.Add(Path.Combine(dir, "claude.exe")); l.Add(Path.Combine(dir, "claude.cmd"));
        }
        return l.FirstOrDefault(File.Exists);
    }

    internal static ProcessStartInfo Inicio(string exe, string args)
    {
        var psi = exe.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)
            ? new ProcessStartInfo("cmd.exe", "/d /s /c \"\"" + exe + "\" " + args + "\"")
            : new ProcessStartInfo(exe, args);
        psi.UseShellExecute = false; psi.CreateNoWindow = true;
        psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
        psi.StandardOutputEncoding = Encoding.UTF8; psi.StandardErrorEncoding = Encoding.UTF8;
        psi.WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (ClaudeInstalacao.Gerenciado(exe)) psi.Environment["DISABLE_UPDATES"] = "1";
        return psi;
    }

    internal static async Task<(int codigo, string saida)> Rodar(string exe, string args, int ms)
    {
        try
        {
            using var p = Process.Start(Inicio(exe, args));
            var t = p.StandardOutput.ReadToEndAsync(); var e = p.StandardError.ReadToEndAsync();
            if (!await Task.Run(() => p.WaitForExit(ms))) { try { p.Kill(true); } catch { } return (-1, "demorou demais"); }
            return (p.ExitCode, (await t) + (await e));
        }
        catch (Exception x) { return (-1, x.Message); }
    }

    // instalado? logado? — a página mostra o passo certo
    public static async Task<Dictionary<string, object>> Estado()
    {
        var r = new Dictionary<string, object> { ["ia"] = "claude", ["ocupado"] = trabalhando, ["entrando"] = loginClaude != null };
        if (instalando) { r["instalando"] = true; r["logado"] = false; return r; }
        string exe = AcharClaude();
        r["instalado"] = exe != null; r["externa"] = PonteExterna.Habilitada("claude");
        if (exe == null) { r["logado"] = false; return r; }
        var (cod, saida) = await Rodar(exe, "auth status --json", 20000);
        bool legivel = ClaudeInstalacao.LerAutenticacao(saida, out bool logado);
        r["logado"] = logado;
        if (!legivel) r["erro"] = "Não consegui consultar o Claude Code. Você pode reparar a instalação.";
        if (!logado) Dados.Log("assistente: Claude Code instalado, sem login (" + cod + ")");
        return r;
    }

    // Instalação gerenciada somente sob pedido explícito pelo botão.
    public static async Task<(bool ok, string erro)> Instalar()
    {
        await instalacao.WaitAsync();
        instalando = true;
        try
        {
            return await ClaudeInstalacao.Instalar(ClaudeInstalacao.Home, texto => ParaPagina(new { tipo = "instalando", texto }));
        }
        finally { instalando = false; instalacao.Release(); }
    }

    // Entrar na conta: o próprio Claude Code abre o navegador (a senha fica com a Anthropic, nunca passa pela ilha)
    public static async Task<bool> Entrar()
    {
        string exe = AcharClaude(); if (exe == null) return false;
        Process p;
        lock (trava)
        {
            if (loginClaude != null) return false;
            try
            {
                var psi = Inicio(exe, "auth login");
                psi.RedirectStandardInput = true;
                psi.StandardInputEncoding = new UTF8Encoding(false);
                p = Process.Start(psi); loginClaude = p; urlLoginClaude = null;
            }
            catch { return false; }
        }
        try
        {
            // O CLI oficial mantém a autenticação. Também aceita o código exibido
            // pela página oficial quando o retorno localhost não está disponível.
            var o = LerLogin(p, p.StandardOutput); var e = LerLogin(p, p.StandardError);
            if (!await Task.Run(() => p.WaitForExit(10 * 60 * 1000))) { try { p.Kill(true); } catch { } return false; }
            await Task.WhenAll(o, e);
            return p.ExitCode == 0;
        }
        finally { lock (trava) { if (loginClaude == p) { loginClaude = null; urlLoginClaude = null; } } p.Dispose(); }
    }
    static async Task LerLogin(Process p, StreamReader r)
    {
        var b = new char[1024]; var trecho = "";
        try
        {
            int n;
            while ((n = await r.ReadAsync(b, 0, b.Length)) > 0)
            {
                trecho += new string(b, 0, n);
                if (trecho.Length > 8192) trecho = trecho[^8192..];
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(trecho, @"https://[^\s\x1b<>""']+"))
                {
                    if (!Uri.TryCreate(m.Value, UriKind.Absolute, out var u) || !(u.Host == "claude.ai" || u.Host == "claude.com" || u.Host == "console.anthropic.com" || u.Host == "platform.claude.com") ||
                        !u.AbsolutePath.Contains("oauth", StringComparison.OrdinalIgnoreCase)) continue;
                    lock (trava) { if (loginClaude == p) urlLoginClaude = u.AbsoluteUri; }
                }
            }
        }
        catch { }
    }
    public static void ReabrirLogin()
    {
        string url; lock (trava) url = urlLoginClaude;
        if (url == null) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }
    public static void CodigoLogin(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo) || codigo.Length > 4096 || codigo.Contains('\r') || codigo.Contains('\n')) return;
        lock (trava) { try { if (loginClaude != null && !loginClaude.HasExited) { loginClaude.StandardInput.WriteLine(codigo.Trim()); loginClaude.StandardInput.Flush(); } } catch { } }
    }
    public static void CancelarLogin()
    {
        lock (trava) { try { if (loginClaude != null && !loginClaude.HasExited) loginClaude.Kill(true); } catch { } }
    }

    // ---------------------------------------------------------------- conversa
    public static async Task Enviar(string texto)
    {
        await envio.WaitAsync();
        try
        {
            if (trabalhando || string.IsNullOrWhiteSpace(texto)) return;
            if (!Rodando() && !await Comecar()) { ParaPagina(new { tipo = "fim" }); return; }
            ciclo.Cancel(); ciclo = new CancellationTokenSource();
            trabalhando = true; recebeuTexto = false;
            ParaPagina(new { tipo = "eu", texto });
            Escrever(new { type = "user", message = new { role = "user", content = new object[] { new { type = "text", text = texto } } } });
        }
        finally { envio.Release(); }
    }

    // Limites da assinatura (5 horas e semana), os mesmos do /usage do Claude Code
    static readonly ConcurrentDictionary<string, TaskCompletionSource<JsonElement>> respostas = new();
    public static async Task<object> Uso()
    {
        if (!Rodando() && !await Comecar()) return null;
        string id = "uso-" + DateTime.Now.Ticks;
        var t = new TaskCompletionSource<JsonElement>(); respostas[id] = t;
        Escrever(new { type = "control_request", request_id = id, request = new { subtype = "get_usage", skip_behaviors = true } });
        var pronto = await Task.WhenAny(t.Task, Task.Delay(15000));
        respostas.TryRemove(id, out _);
        if (pronto != t.Task) { Dados.Log("assistente: limites não responderam"); return null; }
        var r = t.Task.Result; if (r.ValueKind != JsonValueKind.Object) return null;
        object Janela(string nome)
        {
            if (!r.TryGetProperty("rate_limits", out var rl) || rl.ValueKind != JsonValueKind.Object || !rl.TryGetProperty(nome, out var w) || w.ValueKind != JsonValueKind.Object) return null;
            double? u = w.TryGetProperty("utilization", out var uv) && uv.ValueKind == JsonValueKind.Number ? uv.GetDouble() : null;
            return new { usado = u, volta = Str(w, "resets_at") };
        }
        return new { cinco = Janela("five_hour"), semana = Janela("seven_day"), plano = Str(r, "subscription_type") };
    }

    public static void Parar() { ciclo.Cancel(); Interacoes.Cancelar("claude"); if (Rodando()) Escrever(new { type = "control_request", request_id = "parar-" + DateTime.Now.Ticks, request = new { subtype = "interrupt" } }); }

    public static void Nova()
    {
        lock (trava) { try { if (proc != null && !proc.HasExited) proc.Kill(true); } catch { } proc = null; entrada = null; }
        trabalhando = false; ciclo.Cancel(); Interacoes.Cancelar("claude"); ParaPagina(new { tipo = "nova" });
        Dados.Log("assistente: conversa nova");
    }

    static bool Rodando() { lock (trava) return proc != null && !proc.HasExited && entrada != null; }

    static void Escrever(object o)
    {
        string linha = JsonSerializer.Serialize(o);
        lock (trava) { try { entrada?.WriteLine(linha); entrada?.Flush(); } catch (Exception e) { Dados.Log("assistente (escrever): " + e.Message); } }
    }

    static async Task<bool> Comecar()
    {
        await ligacao.WaitAsync();
        try { return Rodando() || LigarProcesso(); }
        finally { ligacao.Release(); }
    }

    static bool LigarProcesso()
    {
        string exe = AcharClaude();
        if (exe == null) { ParaPagina(new { tipo = "estado", instalado = false, logado = false }); return false; }
        Servidor.Ligar();
        pastaTrabalho ??= Path.Combine(Dados.Pasta, "assistente");
        Directory.CreateDirectory(pastaTrabalho);
        string cfg = Path.Combine(pastaTrabalho, "mcp.json"), prompt = Path.Combine(pastaTrabalho, "instrucoes.md");
        File.WriteAllText(cfg, JsonSerializer.Serialize(new { mcpServers = new { ilhota = new { type = "http", url = Servidor.Url, headers = new Dictionary<string, string> { ["Authorization"] = "Bearer " + Servidor.Senha } } } }));
        File.WriteAllText(prompt, Instrucoes(), new UTF8Encoding(false));
        var drive = Prateleira.Drive();
        string extra = drive != null ? " --add-dir \"" + drive + "\"" : "";
        string livres = string.Join(",", new[] { "Read", "Glob", "Grep", "WebSearch", "WebFetch" }.Concat(Ferramentas.Lista.Select(n => JsonSerializer.SerializeToElement(n).GetProperty("name").GetString()).Select(n => "mcp__ilhota__" + n)));
        string args = "-p --input-format stream-json --output-format stream-json --verbose --include-partial-messages " +
            "--permission-mode default --permission-prompt-tool stdio --mcp-config \"" + cfg + "\" --strict-mcp-config " +
            "--append-system-prompt-file \"" + prompt + "\" --tools \"Read,Glob,Grep,WebSearch,WebFetch,Write,Edit,AskUserQuestion\" " +
            "--allowedTools \"" + livres + "\"" + extra;
        try
        {
            var psi = Inicio(exe, args);
            psi.RedirectStandardInput = true;
            psi.Environment["ILHOTA_ASSISTENTE_INTERNO"] = "1";
            psi.StandardInputEncoding = new UTF8Encoding(false);
            var p = Process.Start(psi);
            lock (trava) { proc = p; entrada = p.StandardInput; entrada.AutoFlush = true; }
            _ = Task.Run(() => Ler(p));
            _ = Task.Run(async () => { string e; while ((e = await p.StandardError.ReadLineAsync()) != null) if (e.Trim() != "") Dados.Log("assistente (stderr): " + (e.Length > 200 ? e[..200] : e)); });
            Dados.Log("assistente: Claude Code ligado (" + Path.GetFileName(exe) + ")");
            return true;
        }
        catch (Exception x) { Dados.Log("assistente (ligar): " + x.Message); ParaPagina(new { tipo = "erro", texto = "Não consegui abrir o Claude Code." }); return false; }
    }

    internal static string Instrucoes()
    {
        string perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string mesa = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        string imgs = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), down = Path.Combine(perfil, "Downloads");
        string prat = Prateleira.Pasta();
        return $@"# Você é o assistente da Ilhota

A Ilhota é a ilha preta com dois olhinhos que substitui a barra de tarefas do Windows. Você mora numa aba dela e conversa numa janelinha pequena.

- Responda sempre em português do Brasil, curto e direto, como um amigo prestativo. Sem títulos nem tabelas; no máximo uma lista curta.
- Hoje é {DateTime.Now:dddd, dd/MM/yyyy}, {DateTime.Now:HH:mm}. Para música, agenda, clima, janelas abertas, copiados, notificações e Prateleira, use mcp__ilhota__ilhota_agora.
- Para achar arquivos use mcp__ilhota__procurar_arquivos; para ver uma pasta, mcp__ilhota__listar_pasta; para abrir app, arquivo, pasta ou site, mcp__ilhota__abrir.
- Para mover, renomear ou apagar arquivos use SÓ as ferramentas da Ilhota (mover, renomear, apagar). Nunca use Write/Edit para isso. O usuário aprova cada uma num cartão; se ele negar, não tente de outro jeito: pergunte o que ele prefere. Ao precisar de uma decisão ou esclarecimento, use o recurso de perguntas interativas.
- Organizar uma pasta: primeiro olhe o que tem, monte o plano e chame mover UMA vez com todos os itens (ele vê o plano inteiro e pode desfazer depois). Atalhos (.lnk, .url) ficam onde estão, a não ser que ele peça.
- Apagar sempre vai para a Lixeira (ferramenta apagar).
- Guardar algo na Prateleira: mcp__ilhota__guardar_na_prateleira (copia para a pasta Ilhota do Google Drive).
- Mensagem no WhatsApp: mcp__ilhota__whatsapp_rascunho. Você escreve; quem escolhe o contato e envia é o usuário.
{(Jogos.Instalado ? $"- Jogos: o usuário tem o {Jogos.Nome}, o app que junta os jogos dele (Steam, Epic e outras lojas). Você conversa com ele por mcp__ilhota__jogos_ver (o que está jogando, últimos jogados, horas, downloads, quantos grátis e desejos no preço), mcp__ilhota__jogos_procurar (acha um jogo na biblioteca) e mcp__ilhota__jogos_fazer (jogar, instalar, fechar, pausar download, abrir uma tela). Não procure os arquivos do {Jogos.Nome} no PC. A biblioteca inteira, os preços e quais são os jogos grátis só aparecem no próprio {Jogos.Nome}: ofereça abrir a tela certa." : "")}
- Nunca peça, digite ou guarde senhas. Não compre nada. Não mexa em configurações do Windows nem em arquivos de programas.

Pastas do usuário:
- Área de trabalho: {mesa}
- Documentos: {docs}
- Downloads: {down}
- Imagens: {imgs}
{(prat != null ? "- Prateleira (Google Drive): " + prat : "")}
";
    }

    // ---------------------------------------------------------------- o que o Claude Code manda
    static async Task Ler(Process p)
    {
        try
        {
            string linha;
            while ((linha = await p.StandardOutput.ReadLineAsync()) != null)
            {
                if (!linha.StartsWith("{")) continue;
                try { using var d = JsonDocument.Parse(linha); Tratar(p, d.RootElement); }
                catch (Exception e) { Dados.Log("assistente (ler): " + e.Message); }
            }
        }
        catch { }
        bool eraEsse; lock (trava) eraEsse = proc == p;
        if (eraEsse)
        {
            lock (trava) { proc = null; entrada = null; }
            ciclo.Cancel(); Interacoes.Cancelar("claude");
            if (trabalhando) ParaPagina(new { tipo = "erro", texto = "O Claude Code fechou no meio. Tente de novo." });
            trabalhando = false;
            Dados.Log("assistente: Claude Code fechou (" + SafeExit(p) + ")");
        }
    }
    static string SafeExit(Process p) { try { return p.ExitCode.ToString(); } catch { return "?"; } }

    static void Tratar(Process origem, JsonElement m)
    {
        lock (trava) if (proc != origem) return;
        string tipo = Str(m, "type");
        switch (tipo)
        {
            case "stream_event":
                {
                    if (!m.TryGetProperty("event", out var ev)) break;
                    if (Str(ev, "type") == "content_block_delta" && ev.TryGetProperty("delta", out var dl) && Str(dl, "type") == "text_delta")
                    { recebeuTexto = true; ParaPagina(new { tipo = "delta", texto = Str(dl, "text") }); }
                    else if (Str(ev, "type") == "message_start") ParaPagina(new { tipo = "pensando" });
                    break;
                }
            case "assistant":
                {
                    if (!m.TryGetProperty("message", out var msg) || !msg.TryGetProperty("content", out var cont) || cont.ValueKind != JsonValueKind.Array) break;
                    foreach (var b in cont.EnumerateArray())
                    {
                        string bt = Str(b, "type");
                        if (bt == "text" && !recebeuTexto) ParaPagina(new { tipo = "texto", texto = Str(b, "text") });
                        if (bt == "tool_use") ParaPagina(new { tipo = "passo", id = Str(b, "id"), texto = Passo(Str(b, "name"), b.TryGetProperty("input", out var inp) ? inp : default) });
                    }
                    recebeuTexto = false;
                    break;
                }
            case "user":
                {
                    if (!m.TryGetProperty("message", out var msg) || !msg.TryGetProperty("content", out var cont) || cont.ValueKind != JsonValueKind.Array) break;
                    foreach (var b in cont.EnumerateArray())
                        if (Str(b, "type") == "tool_result") ParaPagina(new { tipo = "passoFeito", id = Str(b, "tool_use_id"), erro = b.TryGetProperty("is_error", out var ie) && ie.ValueKind == JsonValueKind.True });
                    break;
                }
            case "result":
                {
                    trabalhando = false; ciclo.Cancel(); Interacoes.Cancelar("claude");
                    bool erro = m.TryGetProperty("is_error", out var ie) && ie.ValueKind == JsonValueKind.True;
                    string res = Str(m, "result");
                    if (erro && (res.Contains("login", StringComparison.OrdinalIgnoreCase) || res.Contains("auth", StringComparison.OrdinalIgnoreCase) || res.Contains("API key", StringComparison.OrdinalIgnoreCase)))
                    { ParaPagina(new { tipo = "estado", instalado = true, logado = false }); Nova(); }
                    else if (erro) ParaPagina(new { tipo = "erro", texto = res == "" ? "Deu um erro no Claude." : res });
                    if (erro) Dados.Log("assistente: erro: " + (res.Length > 200 ? res[..200] : res));
                    ParaPagina(new { tipo = "fim" });
                    break;
                }
            case "control_response":
                {
                    if (m.TryGetProperty("response", out var rs) && respostas.TryGetValue(Str(rs, "request_id"), out var t))
                    {
                        if (Str(rs, "subtype") == "success" && rs.TryGetProperty("response", out var corpo)) t.TrySetResult(corpo.Clone());
                        else { Dados.Log("assistente: limites deram erro: " + Str(rs, "error")); t.TrySetResult(default); }
                    }
                    break;
                }
            case "control_request":
                {
                    if (!m.TryGetProperty("request", out var rq) || Str(rq, "subtype") != "can_use_tool") break;
                    string reqId = Str(m, "request_id"), ferr = Str(rq, "tool_name");
                    var input = rq.TryGetProperty("input", out var inp) ? inp.Clone() : default;
                    _ = ResponderClaude(origem, reqId, ferr, input, ciclo.Token);
                    break;
                }
        }
    }

    static async Task ResponderClaude(Process origem, string reqId, string ferr, JsonElement input, CancellationToken token)
    {
        object resp;
        try
        {
            Interacoes.Decisao d;
            object atualizado = input.ValueKind == JsonValueKind.Undefined ? (object)new { } : input;
            if (ferr == "AskUserQuestion")
            {
                var qs = Perguntas(input, false);
                d = qs.Length == 0 ? new(false, new()) : await Interacoes.Pedir("claude", "Claude tem uma pergunta", "", perguntas: qs, cancelamento: token);
                if (d.sim) atualizado = new { questions = input.GetProperty("questions"), answers = qs.ToDictionary(q => q.texto, q => string.Join(", ", d.respostas[q.id])) };
            }
            else d = await PedirFerramenta("claude", ferr, input, token);
            resp = d.sim && !token.IsCancellationRequested ? new { behavior = "allow", updatedInput = atualizado }
                : new { behavior = "deny", message = "O usuário não autorizou. Não tente de outro jeito." };
        }
        catch { resp = new { behavior = "deny", message = "Não consegui confirmar a solicitação." }; }
        lock (trava)
        {
            if (proc != origem || origem.HasExited) return;
            Escrever(new { type = "control_response", response = new { subtype = "success", request_id = reqId, response = resp } });
        }
    }

    internal static Interacoes.Pergunta[] Perguntas(JsonElement input, bool codex)
    {
        if (!input.TryGetProperty("questions", out var arr) || arr.ValueKind != JsonValueKind.Array) return Array.Empty<Interacoes.Pergunta>();
        return arr.EnumerateArray().Select((q, i) =>
        {
            var op = q.TryGetProperty("options", out var opts) && opts.ValueKind == JsonValueKind.Array
                ? opts.EnumerateArray().Select(o => new Interacoes.Opcao(Str(o, "label"), Str(o, "description"))).ToArray() : Array.Empty<Interacoes.Opcao>();
            bool multi = !codex && q.TryGetProperty("multiSelect", out var mv) && mv.ValueKind == JsonValueKind.True;
            bool livre = !codex || op.Length == 0 || (q.TryGetProperty("isOther", out var ov) && ov.ValueKind == JsonValueKind.True);
            return new Interacoes.Pergunta(codex ? Str(q, "id") : i.ToString(), Str(q, "question"), op, multi, livre);
        }).Where(q => q.id != "" && q.texto != "").ToArray();
    }

    internal static Task<Interacoes.Decisao> PedirFerramenta(string ia, string ferr, JsonElement input, CancellationToken token)
    {
        var c = Cartao(ferr, input);
        return Interacoes.Pedir(ia, c.titulo, c.detalhe, c.itens.ToArray(), perigo: c.perigo, cancelamento: token);
    }

    public static string Desfazer(string id)
    {
        if (!desfazer.TryRemove(id, out var l)) return "Nada para desfazer.";
        int ok = 0;
        foreach (var (de, para) in Enumerable.Reverse(l))
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(de));
                if (Directory.Exists(para)) Directory.Move(para, de); else File.Move(para, de);
                ok++;
                var pasta = Path.GetDirectoryName(para);
                if (Directory.Exists(pasta) && !Directory.EnumerateFileSystemEntries(pasta).Any()) Directory.Delete(pasta);
            }
            catch (Exception e) { Dados.Log("assistente (desfazer): " + e.Message); }
        }
        Dados.Log($"assistente: desfez {ok} de {l.Count}");
        return ok == l.Count ? "Tudo voltou para onde estava." : $"Voltei {ok} de {l.Count}. Alguns não deu (foram mexidos depois?).";
    }

    // ---------------------------------------------------------------- textos para a tela
    static string Str(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
    static string Nome(string c) { try { return Path.GetFileName(c.TrimEnd('\\', '/')); } catch { return c; } }

    static string Passo(string ferr, JsonElement inp)
    {
        string n = ferr.Replace("mcp__ilhota__", "");
        return n switch
        {
            "ilhota_agora" => "Olhando a ilha (música, agenda, janelas…)",
            "procurar_arquivos" => "Procurando “" + Str(inp, "consulta") + "”",
            "listar_pasta" => "Olhando " + Nome(Str(inp, "pasta")),
            "abrir" => "Abrindo " + Nome(Str(inp, "alvo")),
            "guardar_na_prateleira" => "Guardando na Prateleira",
            "midia" => "Mexendo na música",
            "whatsapp_rascunho" => "Escrevendo a mensagem",
            "criar_pasta" => "Criando a pasta " + Nome(Str(inp, "caminho")),
            "mover" => "Movendo arquivos",
            "renomear" => "Renomeando " + Nome(Str(inp, "caminho")),
            "apagar" => "Mandando para a Lixeira",
            "jogos_ver" => "Olhando os seus jogos",
            "jogos_procurar" => "Procurando o jogo “" + Str(inp, "nome") + "”",
            "jogos_fazer" => Str(inp, "acao") switch { "jogar" => "Abrindo o jogo", "instalar" => "Abrindo a instalação", "fechar" => "Fechando o jogo", "voltar" => "Voltando ao jogo", "pausar" => "Pausando o download", "continuar" => "Continuando o download", _ => "Abrindo o " + Jogos.Nome },
            "Read" => "Lendo " + Nome(Str(inp, "file_path")),
            "Glob" or "Grep" => "Procurando nos arquivos",
            "WebSearch" => "Pesquisando na internet",
            "WebFetch" => "Lendo uma página",
            "Write" => "Escrevendo " + Nome(Str(inp, "file_path")),
            "Edit" => "Alterando " + Nome(Str(inp, "file_path")),
            _ => "Usando " + n,
        };
    }

    record Card(string titulo, string detalhe, List<object> itens, bool perigo);
    static Card Cartao(string ferr, JsonElement inp)
    {
        string n = ferr.Replace("mcp__ilhota__", "");
        var itens = new List<object>();
        switch (n)
        {
            case "mover":
                {
                    var l = inp.TryGetProperty("itens", out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().Select(x => (de: Str(x, "de"), para: Str(x, "para"))).ToList() : new();
                    foreach (var item in l) itens.Add(new { texto = item.de, sub = "→ " + item.para });
                    return new Card("Mover " + l.Count + (l.Count == 1 ? " item" : " itens"), Str(inp, "motivo") is var mo && mo != "" ? mo : "Você pode desfazer depois.", itens, false);
                }
            case "apagar":
                {
                    var l = inp.TryGetProperty("caminhos", out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().Select(x => x.GetString() ?? "").ToList() : new();
                    foreach (var c in l) itens.Add(new { texto = c, sub = "" });
                    return new Card("Apagar " + l.Count + (l.Count == 1 ? " item" : " itens"), "Vão para a Lixeira: dá para recuperar por lá.", itens, true);
                }
            case "jogos_fazer":
                {
                    string ac = Str(inp, "acao"), qual = Str(inp, "jogo") is var jid && jid != "" ? Jogos.NomeDe(jid) : "";
                    return ac == "fechar" ? new Card("Fechar o jogo", qual + ". O que não foi salvo pode se perder.", itens, true)
                        : new Card(ac switch { "jogar" => "Abrir o jogo", "instalar" => "Instalar o jogo", "voltar" => "Voltar ao jogo", "pausar" => "Pausar o download", "continuar" => "Continuar o download", _ => "Abrir o " + Jogos.Nome }, qual, itens, false);
                }
            case "renomear":
                return new Card("Renomear", Str(inp, "caminho") + " → " + Str(inp, "novo_nome"), itens, false);
            case "Write":
                return new Card(File.Exists(Str(inp, "file_path")) ? "Substituir um arquivo" : "Criar um arquivo", Str(inp, "file_path"), itens, File.Exists(Str(inp, "file_path")));
            case "Edit":
                return new Card("Alterar um arquivo", Str(inp, "file_path"), itens, false);
            case "Read": case "Glob": case "Grep":
                return new Card("Ler fora das pastas de sempre", Str(inp, "file_path") + Str(inp, "path"), itens, false);
            default:
                {
                    string resumo = inp.ValueKind == JsonValueKind.Undefined ? "" : inp.GetRawText();
                    return new Card("Usar " + n, resumo, itens, false);
                }
        }
    }

    // ---------------------------------------------------------------- as ferramentas da ilha (servidor MCP)
    public static class Servidor
    {
        public static readonly string[] Livres = { "ilhota_agora", "procurar_arquivos", "listar_pasta", "abrir", "guardar_na_prateleira", "midia", "whatsapp_rascunho", "criar_pasta" };
        static HttpListener ouvinte; public static string Url, Senha;

        public static void Ligar()
        {
            if (ouvinte != null) return;
            Senha = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
            for (int i = 0; i < 20 && ouvinte == null; i++)
            {
                int porta = Random.Shared.Next(47100, 47900);
                var h = new HttpListener(); h.Prefixes.Add($"http://127.0.0.1:{porta}/");
                try { h.Start(); ouvinte = h; Url = $"http://127.0.0.1:{porta}/mcp"; } catch { try { h.Close(); } catch { } }
            }
            if (ouvinte == null) { Dados.Log("assistente: não consegui abrir o servidor das ferramentas"); return; }
            _ = Task.Run(Atender);
        }

        static async Task Atender()
        {
            while (ouvinte?.IsListening == true)
            {
                HttpListenerContext c;
                try { c = await ouvinte.GetContextAsync(); } catch { break; }
                _ = Task.Run(() => Um(c));
            }
        }

        static async Task Um(HttpListenerContext c)
        {
            try
            {
                if (c.Request.Headers["Authorization"] != "Bearer " + Senha) { c.Response.StatusCode = 401; c.Response.Close(); return; }
                if (c.Request.HttpMethod != "POST") { c.Response.StatusCode = 405; c.Response.Close(); return; }
                string corpo; using (var r = new StreamReader(c.Request.InputStream, Encoding.UTF8)) corpo = await r.ReadToEndAsync();
                using var d = JsonDocument.Parse(corpo);
                var m = d.RootElement;
                if (!m.TryGetProperty("id", out var id)) { c.Response.StatusCode = 202; c.Response.Close(); return; }
                string metodo = Str(m, "method");
                object result = null, erro = null;
                switch (metodo)
                {
                    case "initialize":
                        string versao = m.TryGetProperty("params", out var pa) ? Str(pa, "protocolVersion") : "";
                        result = new { protocolVersion = versao == "" ? "2025-06-18" : versao, capabilities = new { tools = new { } }, serverInfo = new { name = "ilhota", version = Dados.Versao } };
                        break;
                    case "ping": result = new { }; break;
                    case "tools/list": result = new { tools = Ferramentas.Lista }; break;
                    case "tools/call":
                        {
                            var pr = m.GetProperty("params");
                            string nome = Str(pr, "name");
                            var args = pr.TryGetProperty("arguments", out var a) ? a.Clone() : default;
                            string texto; bool falhou = false;
                            try { if (!trabalhando) throw new InvalidOperationException("Sem conversa ativa."); texto = await Ferramentas.Chamar("claude", nome, args, ciclo.Token); }
                            catch (Exception e) { texto = "Erro: " + e.Message; falhou = true; Dados.Log("assistente (" + nome + "): " + e.Message); }
                            result = new { content = new[] { new { type = "text", text = texto } }, isError = falhou };
                            break;
                        }
                    default: erro = new { code = -32601, message = "Método desconhecido" }; break;
                }
                var resp = erro != null ? JsonSerializer.Serialize(new { jsonrpc = "2.0", id, error = erro }) : JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result });
                var bytes = Encoding.UTF8.GetBytes(resp);
                c.Response.ContentType = "application/json"; c.Response.ContentLength64 = bytes.Length;
                await c.Response.OutputStream.WriteAsync(bytes); c.Response.Close();
            }
            catch (Exception e) { Dados.Log("assistente (servidor): " + e.Message); try { c.Response.StatusCode = 500; c.Response.Close(); } catch { } }
        }
    }

    internal static class Ferramentas
    {
        static object Obj(params (string nome, string tipo, string desc, bool obrig)[] campos) => new
        {
            type = "object",
            properties = campos.ToDictionary(c => c.nome, c => (object)(c.tipo == "lista" ? new { type = "array", items = new { type = "string" }, description = c.desc } : new { type = c.tipo, description = c.desc })),
            required = campos.Where(c => c.obrig).Select(c => c.nome).ToArray(),
        };

        // As de jogos só existem para quem tem o Covil instalado
        public static object[] Lista => Jogos.Instalado ? Sempre.Concat(DeJogos).ToArray() : Sempre;
        static readonly object[] DeJogos =
        {
            new { name = "jogos_ver", description = "Os jogos do usuário agora: o que está jogando e desde quando, os 8 jogados por último (com horas e se está instalado), downloads em andamento, quantos jogos grátis novos e quantos desejos chegaram no preço.", inputSchema = Obj() },
            new { name = "jogos_procurar", description = "Procura um jogo pelo nome na biblioteca do usuário, em todas as lojas. Devolve até 8, com id, horas e se está instalado.", inputSchema = Obj(("nome", "string", "nome ou parte do nome", true)) },
            new { name = "jogos_fazer", description = "Faz algo no app de jogos. Só quando o usuário pedir. Fechar um jogo pede a aprovação dele.", inputSchema = Obj(("acao", "string", "jogar | instalar | fechar | voltar (traz o jogo aberto para a frente) | pausar | continuar (download) | abrir_tela", true), ("jogo", "string", "id que veio de jogos_ver ou jogos_procurar", false), ("tela", "string", "para abrir_tela: inicio | biblioteca | jogo | loja | gratis | downloads | ajustes", false)) },
        };
        static readonly object[] Sempre =
        {
            new { name = "ilhota_agora", description = "O que está acontecendo agora: data e hora, música tocando, compromissos de hoje, clima, janelas abertas, últimos textos copiados, notificações recentes e arquivos da Prateleira.", inputSchema = Obj() },
            new { name = "procurar_arquivos", description = "Procura arquivos e pastas pelo nome (sem diferenciar maiúsculas e acentos) na Área de trabalho, Documentos, Downloads, Imagens, Vídeos, Músicas e no Google Drive. Devolve até 40 resultados, os mais novos primeiro.", inputSchema = Obj(("consulta", "string", "parte do nome", true), ("pasta", "string", "procurar só dentro desta pasta (opcional)", false)) },
            new { name = "listar_pasta", description = "Lista o que tem numa pasta (nome, tipo, tamanho, data).", inputSchema = Obj(("pasta", "string", "caminho completo da pasta", true)) },
            new { name = "abrir", description = "Abre um arquivo, pasta, site (https://…) ou app pelo nome (como no Iniciar).", inputSchema = Obj(("alvo", "string", "caminho, endereço ou nome do app", true)) },
            new { name = "guardar_na_prateleira", description = "Copia arquivos para a Prateleira da ilha (pasta Ilhota do Google Drive). O original fica onde está.", inputSchema = Obj(("caminhos", "lista", "caminhos completos", true)) },
            new { name = "midia", description = "Controla a música/vídeo tocando: tocar (alterna tocar/pausar), proxima, anterior.", inputSchema = Obj(("comando", "string", "tocar | proxima | anterior", true)) },
            new { name = "whatsapp_rascunho", description = "Abre o WhatsApp com a mensagem já escrita para o usuário escolher o contato e enviar. Com telefone (com DDI e DDD, só números), abre direto na conversa.", inputSchema = Obj(("texto", "string", "a mensagem", true), ("telefone", "string", "opcional, ex.: 5511999999999", false)) },
            new { name = "criar_pasta", description = "Cria uma pasta (e as de cima, se faltarem).", inputSchema = Obj(("caminho", "string", "caminho completo", true)) },
            new
            {
                name = "mover", description = "Move (ou organiza) vários arquivos/pastas de uma vez. O usuário aprova o plano inteiro num cartão e pode desfazer depois. 'para' pode ser a pasta de destino (termina com \\) ou o caminho final. Pastas de destino são criadas se faltarem.",
                inputSchema = new { type = "object", properties = new Dictionary<string, object> { ["itens"] = new { type = "array", items = new { type = "object", properties = new { de = new { type = "string" }, para = new { type = "string" } }, required = new[] { "de", "para" } } }, ["motivo"] = new { type = "string", description = "uma frase explicando o plano" } }, required = new[] { "itens" } },
            },
            new { name = "renomear", description = "Renomeia um arquivo ou pasta (o usuário aprova).", inputSchema = Obj(("caminho", "string", "caminho completo", true), ("novo_nome", "string", "só o nome novo, com extensão", true)) },
            new { name = "ler_arquivo", description = "Lê um arquivo de texto pequeno (até 128 KiB) nas pastas pessoais.", inputSchema = Obj(("caminho", "string", "caminho completo", true)) },
            new { name = "escrever_arquivo", description = "Cria ou substitui arquivo de texto nas pastas pessoais, após confirmação explícita.", inputSchema = Obj(("caminho", "string", "caminho completo", true), ("texto", "string", "conteúdo completo", true)) },
            new { name = "perguntar", description = "Faz uma pergunta ao usuário em uma notificação persistente e aguarda a resposta ou cancelamento.", inputSchema = Obj(("pergunta", "string", "pergunta clara", true), ("opcoes", "lista", "alternativas opcionais", false)) },
            new { name = "apagar", description = "Manda arquivos/pastas para a Lixeira (o usuário aprova; dá para recuperar).", inputSchema = Obj(("caminhos", "lista", "caminhos completos", true)) },
        };

        static string Json(object o) => JsonSerializer.Serialize(o, new JsonSerializerOptions { WriteIndented = false, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        static string Arg(JsonElement a, string k) => Str(a, k);
        static List<string> ArgLista(JsonElement a, string k) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x != "").ToList() : new();
        static string SemAcento(string s) => new string(s.Normalize(NormalizationForm.FormD).Where(ch => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();

        public static async Task<string> Chamar(string ia, string nome, JsonElement a, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            // A aprovação é exigida aqui, onde a mutação realmente acontece, não só no cliente do modelo.
            if (nome is "mover" or "renomear" or "apagar" or "escrever_arquivo" || (nome == "jogos_fazer" && Arg(a, "acao") == "fechar") || (ia == "chatgpt" && nome is not ("ilhota_agora" or "jogos_ver" or "jogos_procurar" or "procurar_arquivos" or "listar_pasta" or "ler_arquivo" or "perguntar")))
            {
                var d = await PedirFerramenta(ia, nome, a, token);
                if (!d.sim || token.IsCancellationRequested) return "O usuário não autorizou. Não tente de outro jeito.";
            }
            token.ThrowIfCancellationRequested();
            switch (nome)
            {
                case "perguntar":
                    {
                        string q = Arg(a, "pergunta");
                        if (string.IsNullOrWhiteSpace(q)) return "Escreva uma pergunta.";
                        var op = ArgLista(a, "opcoes").Take(10).Select(x => new Interacoes.Opcao(x, "")).ToArray();
                        var d = await Interacoes.Pedir(ia, "Uma pergunta", "", perguntas: new[] { new Interacoes.Pergunta("0", q, op, false, true) }, cancelamento: token);
                        return d.sim ? string.Join(", ", d.respostas["0"]) : "O usuário cancelou a pergunta.";
                    }
                case "ler_arquivo":
                    {
                        string c = ArquivoTexto(Arg(a, "caminho"));
                        if (!File.Exists(c) || new FileInfo(c).Length > 131072) return "Arquivo ausente ou maior que 128 KiB.";
                        return await File.ReadAllTextAsync(c, token);
                    }
                case "escrever_arquivo":
                    {
                        string c = ArquivoTexto(Arg(a, "caminho")), txt = Arg(a, "texto");
                        if (Encoding.UTF8.GetByteCount(txt) > 131072) return "O texto passa de 128 KiB.";
                        await File.WriteAllTextAsync(c, txt, new UTF8Encoding(false), token);
                        return "Texto gravado em " + c;
                    }
                case "ilhota_agora": return await Agora();
                case "jogos_ver": return await Jogos.Ver();
                case "jogos_procurar": return await Jogos.Achar(Arg(a, "nome"));
                case "jogos_fazer": return await Jogos.Fazer(Arg(a, "acao"), Arg(a, "jogo"), Arg(a, "tela"));
                case "procurar_arquivos": return Procurar(Arg(a, "consulta"), Arg(a, "pasta"));
                case "listar_pasta":
                    {
                        var p = Arg(a, "pasta"); if (!Directory.Exists(p)) return "Essa pasta não existe: " + p;
                        var l = new DirectoryInfo(p).EnumerateFileSystemInfos().Take(300).Select(x => new { nome = x.Name, tipo = x is DirectoryInfo ? "pasta" : "arquivo", tamanho = x is FileInfo f ? f.Length : 0, mudado = x.LastWriteTime.ToString("dd/MM/yyyy HH:mm") }).ToList();
                        return Json(new { pasta = p, total = l.Count, itens = l });
                    }
                case "abrir": return Abrir(Arg(a, "alvo"));
                case "guardar_na_prateleira":
                    {
                        if (Prateleira.Pasta() == null) return "A Prateleira não está no Google Drive (Ajustes > Prateleira). Não guardei.";
                        var l = ArgLista(a, "caminhos"); int n = await Prateleira.Guardar(l);
                        return $"Guardei {n} de {l.Count} na Prateleira.";
                    }
                case "midia": { string c = Arg(a, "comando"); if (c != "tocar" && c != "proxima" && c != "anterior") return "Comando inválido."; await Midia.Comando(c); return "Feito."; }
                case "whatsapp_rascunho":
                    {
                        string t = Arg(a, "texto"), tel = new string(Arg(a, "telefone").Where(char.IsDigit).ToArray());
                        string url = "whatsapp://send?" + (tel != "" ? "phone=" + tel + "&" : "") + "text=" + Uri.EscapeDataString(t);
                        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                        return "Abri o WhatsApp com a mensagem escrita. Quem envia é o usuário.";
                    }
                case "criar_pasta": { var p = Arg(a, "caminho"); Directory.CreateDirectory(p); return "Pasta pronta: " + p; }
                case "mover": return Mover(ia, a);
                case "renomear":
                    {
                        string c = Arg(a, "caminho"), novo = Arg(a, "novo_nome");
                        if (novo.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return "Nome inválido.";
                        string dest = Path.Combine(Path.GetDirectoryName(c), novo);
                        if (Directory.Exists(c)) Directory.Move(c, dest); else File.Move(c, dest);
                        string id = "d" + Guid.NewGuid().ToString("N"); desfazer[id] = new() { (c, dest) };
                        Emitir(ia, new { tipo = "desfazer", id, texto = "Renomeado" });
                        return "Renomeado para " + novo;
                    }
                case "apagar": return Lixeira(ArgLista(a, "caminhos"));
            }
            return "Ferramenta desconhecida.";
        }

        // Ferramentas de texto não dão acesso aos perfis de aplicativos, ao cofre,
        // a diretórios do sistema, a caminhos relativos nem a reparse points.
        static string ArquivoTexto(string caminho)
        {
            if (string.IsNullOrWhiteSpace(caminho) || !Path.IsPathFullyQualified(caminho)) throw new IOException("Use um caminho completo.");
            var c = Path.GetFullPath(caminho);
            var roots = new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
                Prateleira.Pasta() };
            var raiz = roots.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => Path.GetFullPath(x).TrimEnd('\\') + "\\")
                .FirstOrDefault(x => c.StartsWith(x, StringComparison.OrdinalIgnoreCase));
            if (raiz == null || Path.GetFileName(c).StartsWith(".") ||
                !new[] { ".txt", ".md", ".csv", ".json", ".xml", ".html", ".log", ".yaml", ".yml" }.Contains(Path.GetExtension(c).ToLowerInvariant()))
                throw new IOException("Arquivo fora das pastas pessoais ou de formato não aceito.");
            for (string x = c; x != null && x.StartsWith(raiz.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); x = Path.GetDirectoryName(x))
                if ((File.Exists(x) || Directory.Exists(x)) && File.GetAttributes(x).HasFlag(FileAttributes.ReparsePoint)) throw new IOException("Não acesso atalhos nem links de arquivos.");
            return c;
        }

        static async Task<string> Agora()
        {
            var r = new Dictionary<string, object> { ["agora"] = DateTime.Now.ToString("dddd, dd/MM/yyyy HH:mm") };
            try { var m = await Midia.Agora(); r["musica"] = m.TryGetValue("tem", out var t) && t is bool b && b ? new { titulo = m["titulo"], artista = m["artista"], fonte = m["fonte"], tocando = m["tocando"] } : null; } catch { }
            try { r["janelas_abertas"] = Janelas.Listar(new HashSet<IntPtr>()).Select(j => j.App + " — " + j.Titulo).Take(25).ToList(); } catch { }
            try { r["copiados_recentes"] = Copiados.Lista().Where(c => c.tipo != "imagem").Take(5).Select(c => c.texto.Length > 200 ? c.texto[..200] + "…" : c.texto).ToList(); } catch { }
            try { r["notificacoes_recentes"] = Avisos.Historico().TakeLast(6).Select(n => $"{n.GetValueOrDefault("app")}: {n.GetValueOrDefault("titulo")} — {n.GetValueOrDefault("texto")}").ToList(); } catch { }
            try { var e = Prateleira.Estado(); r["prateleira"] = e.TryGetValue("itens", out var it) ? ((List<object>)it).Select(x => ((Dictionary<string, object>)x)["caminho"]).Take(20).ToList() : new List<object>(); } catch { }
            try { if (PerguntarPagina != null) { var s = await PerguntarPagina("window.ilhota && ilhota.resumoParaAssistente ? JSON.stringify(ilhota.resumoParaAssistente()) : '{}'"); if (!string.IsNullOrEmpty(s)) { var txt = JsonSerializer.Deserialize<string>(s); using var d = JsonDocument.Parse(txt ?? "{}"); r["agenda_e_clima"] = d.RootElement.Clone(); } } } catch { }
            return Json(r);
        }

        static string Procurar(string consulta, string pasta)
        {
            string q = SemAcento(consulta.Trim()); if (q == "") return "Diga o que procurar.";
            string perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var raizes = new List<string>();
            if (!string.IsNullOrEmpty(pasta)) raizes.Add(pasta);
            else
            {
                raizes.AddRange(new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Path.Combine(perfil, "Downloads"), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) });
                var dr = Prateleira.Drive(); if (dr != null) raizes.Add(dr);
            }
            var achados = new List<FileSystemInfo>(); var fim = DateTime.Now.AddSeconds(8); var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var fila = new Queue<(string p, int nivel)>(raizes.Where(Directory.Exists).Select(x => (x, 0)));
            while (fila.Count > 0 && DateTime.Now < fim && achados.Count < 400)
            {
                var (p, nivel) = fila.Dequeue();
                if (!vistos.Add(p)) continue;
                IEnumerable<FileSystemInfo> itens;
                try { itens = new DirectoryInfo(p).EnumerateFileSystemInfos().ToList(); } catch { continue; }
                foreach (var x in itens)
                {
                    if ((x.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    if (SemAcento(x.Name).Contains(q)) achados.Add(x);
                    if (x is DirectoryInfo && nivel < 6 && !x.Name.StartsWith(".") && x.Name != "node_modules") fila.Enqueue((x.FullName, nivel + 1));
                }
            }
            var l = achados.OrderByDescending(x => x.LastWriteTime).Take(40).Select(x => new { caminho = x.FullName, tipo = x is DirectoryInfo ? "pasta" : "arquivo", tamanho = x is FileInfo f ? f.Length : 0, mudado = x.LastWriteTime.ToString("dd/MM/yyyy") }).ToList();
            return l.Count == 0 ? "Não achei nada com “" + consulta + "”." + (DateTime.Now >= fim ? " (A busca parou no tempo limite.)" : "") : Json(l);
        }

        static string Abrir(string alvo)
        {
            if (string.IsNullOrWhiteSpace(alvo)) return "Diga o que abrir.";
            if (alvo.StartsWith("http://") || alvo.StartsWith("https://") || File.Exists(alvo) || Directory.Exists(alvo))
            { Process.Start(new ProcessStartInfo(alvo) { UseShellExecute = true }); return "Abri."; }
            string q = SemAcento(alvo);
            var app = Indice.Apps.OrderBy(x => SemAcento(x.Nome) == q ? 0 : SemAcento(x.Nome).StartsWith(q) ? 1 : 2).FirstOrDefault(x => SemAcento(x.Nome).Contains(q));
            if (app == null) return "Não achei um app com esse nome.";
            Process.Start(new ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + app.Id) { UseShellExecute = true });
            return "Abri o " + app.Nome + ".";
        }

        static string Mover(string ia, JsonElement a)
        {
            var l = a.TryGetProperty("itens", out var arr) && arr.ValueKind == JsonValueKind.Array ? arr.EnumerateArray().Select(x => (de: Str(x, "de"), para: Str(x, "para"))).ToList() : new();
            var feitos = new List<(string, string)>(); var falhas = new List<string>();
            foreach (var (de, paraBruto) in l)
            {
                try
                {
                    if (!File.Exists(de) && !Directory.Exists(de)) { falhas.Add(Nome(de) + " (não existe)"); continue; }
                    string para = paraBruto.EndsWith("\\") || paraBruto.EndsWith("/") || Directory.Exists(paraBruto) ? Path.Combine(paraBruto, Path.GetFileName(de.TrimEnd('\\'))) : paraBruto;
                    Directory.CreateDirectory(Path.GetDirectoryName(para));
                    para = Livre(para);
                    if (Directory.Exists(de)) Directory.Move(de, para); else File.Move(de, para);
                    feitos.Add((de, para));
                }
                catch (Exception e) { falhas.Add(Nome(de) + " (" + e.Message + ")"); }
            }
            if (feitos.Count > 0) { string id = "d" + Guid.NewGuid().ToString("N"); desfazer[id] = feitos; Emitir(ia, new { tipo = "desfazer", id, texto = feitos.Count + (feitos.Count == 1 ? " item movido" : " itens movidos") }); }
            Dados.Log($"assistente: moveu {feitos.Count} de {l.Count}");
            return $"Movi {feitos.Count} de {l.Count}." + (falhas.Count > 0 ? " Não deu: " + string.Join("; ", falhas.Take(10)) : "");
        }

        static string Livre(string c)
        {
            if (!File.Exists(c) && !Directory.Exists(c)) return c;
            string dir = Path.GetDirectoryName(c), n = Path.GetFileNameWithoutExtension(c), e = Path.GetExtension(c);
            for (int i = 2; ; i++) { var x = Path.Combine(dir, $"{n} ({i}){e}"); if (!File.Exists(x) && !Directory.Exists(x)) return x; }
        }

        // Lixeira sem nenhuma janela do Windows
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SHFILEOPSTRUCT { public IntPtr hwnd; public uint wFunc; public string pFrom; public string pTo; public ushort fFlags; public bool fAnyOperationsAborted; public IntPtr hNameMappings; public string lpszProgressTitle; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
        static string Lixeira(List<string> l)
        {
            var existem = l.Where(c => File.Exists(c) || Directory.Exists(c)).ToList();
            if (existem.Count == 0) return "Nenhum desses existe.";
            var op = new SHFILEOPSTRUCT { wFunc = 3 /* apagar */, pFrom = string.Join("\0", existem) + "\0\0", fFlags = 0x40 | 0x10 | 0x4 | 0x400 /* desfazer, sem perguntar, silencioso, sem erro */ };
            int r = SHFileOperation(ref op);
            int sobrou = existem.Count(c => File.Exists(c) || Directory.Exists(c));
            Dados.Log($"assistente: lixeira {existem.Count - sobrou} de {existem.Count} ({r})");
            return sobrou == 0 ? $"Mandei {existem.Count} para a Lixeira." : $"Mandei {existem.Count - sobrou} de {existem.Count} para a Lixeira; os outros não deu.";
        }
    }
}
