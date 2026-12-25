using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Ilhota.Sistema;

// Só aceita conexões locais do próprio usuário do Windows. Cada conexão
// transporta uma única solicitação real; fechar a conexão invalida o cartão.
static class PonteExterna
{
    static string Pipe => "Ilhota.Interacoes." + WindowsIdentity.GetCurrent().User.Value;
    static CancellationTokenSource servidor;
    static readonly SemaphoreSlim lugares = new(16, 16);
    static readonly SemaphoreSlim configLock = new(1, 1);
    static string Marcador(string ia) => Path.Combine(Dados.PastaLocal, "interacoes-" + ia + ".ativo");
    static string Helper => Path.Combine(Dados.Programa, "IlhotaInteracoes.exe");
    static string Home(string ia)
    {
        string env = Environment.GetEnvironmentVariable(ia == "chatgpt" ? "CODEX_HOME" : "CLAUDE_CONFIG_DIR");
        return string.IsNullOrWhiteSpace(env) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ia == "chatgpt" ? ".codex" : ".claude") : Path.GetFullPath(env);
    }
    static string Config(string ia) => Path.Combine(Home(ia), ia == "chatgpt" ? "hooks.json" : "settings.json");
    public static bool Habilitada(string ia) => File.Exists(Marcador(ia));
    static JsonElement Prop(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? v : default;
    static string Str(JsonElement e, string k) => Prop(e,k).ValueKind == JsonValueKind.String ? Prop(e,k).GetString() : "";

    public static void Ligar()
    {
        if (servidor != null) return;
        servidor = new(); var token = servidor.Token;
        _ = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await lugares.WaitAsync(token);
                    NamedPipeServerStream p = null;
                    try
                    {
                        p = new NamedPipeServerStream(Pipe, PipeDirection.InOut, 17, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                        await p.WaitForConnectionAsync(token);
                    }
                    catch { p?.Dispose(); lugares.Release(); throw; }
                    _ = Task.Run(async () => { try { await Atender(p, token); } finally { p.Dispose(); lugares.Release(); } });
                }
                catch (OperationCanceledException) { break; }
                catch { try { await Task.Delay(1000, token); } catch { break; } }
            }
        });
    }

    public static void Parar() { servidor?.Cancel(); }

    static async Task Atender(NamedPipeServerStream p, CancellationToken serverToken)
    {
        using var ct = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
        ct.CancelAfter(TimeSpan.FromMinutes(9));
        try
        {
            using var r = new StreamReader(p, Encoding.UTF8, false, 4096, true);
            using var w = new StreamWriter(p, new UTF8Encoding(false), 4096, true) { AutoFlush = true };
            string linha = await r.ReadLineAsync(ct.Token);
            if (linha == null || linha.Length > 180000) return;
            using var doc = JsonDocument.Parse(linha);
            var m = doc.RootElement; var ia = Str(m,"ia"); var tipo = Str(m,"tipo"); var dados = Prop(m,"dados");
            if (ia is not ("claude" or "chatgpt") || !Habilitada(ia) || dados.ValueKind != JsonValueKind.Object) return;
            // A origem pode encerrar o hook/MCP antes de haver resposta.
            var encerramento = r.ReadLineAsync(ct.Token).AsTask();
            _ = encerramento.ContinueWith(_ => { try { ct.Cancel(); } catch { } }, TaskScheduler.Default);
            string titulo, detalhe; bool perigo = false;
            Interacoes.Pergunta[] qs = Array.Empty<Interacoes.Pergunta>();
            if (tipo == "permissao")
            {
                string ferramenta = Str(dados,"tool_name"), sessao = Str(dados,"session_id"), pasta = Str(dados,"cwd");
                var input = Prop(dados,"tool_input");
                if (Str(dados,"hook_event_name") != "PermissionRequest" || ferramenta == "" || sessao == "" || input.ValueKind == JsonValueKind.Undefined) return;
                titulo = "Permissão em " + (ia == "chatgpt" ? "ChatGPT" : "Claude") + " · " + ferramenta;
                detalhe = "Sessão: " + sessao + "\nProjeto: " + pasta + "\n" + input.GetRawText();
                if (ia == "claude" && ferramenta == "AskUserQuestion")
                {
                    qs = Assistente.Perguntas(input, false);
                    if (qs.Length == 0) return;
                    titulo = "Pergunta do Claude (sessão externa)";
                    detalhe = "Projeto: " + pasta + "\nSessão: " + sessao;
                }
                else perigo = true;
            }
            else if (tipo == "pergunta")
            {
                string txt = Str(dados,"pergunta"); if (string.IsNullOrWhiteSpace(txt) || txt.Length > 16000) return;
                var os = Prop(dados,"opcoes"); var op = os.ValueKind == JsonValueKind.Array
                    ? os.EnumerateArray().Where(x=>x.ValueKind==JsonValueKind.String).Take(10).Select(x=>new Interacoes.Opcao(x.GetString(),"")).ToArray()
                    : Array.Empty<Interacoes.Opcao>();
                qs = new[] { new Interacoes.Pergunta("0",txt,op,false,true) };
                titulo = "Pergunta da sessão externa"; detalhe = "";
            }
            else return;
            var d = await Interacoes.Pedir(ia, titulo, detalhe, perguntas: qs, perigo: perigo, cancelamento: ct.Token, origem: "integracao");
            if (ct.IsCancellationRequested || !d.respondido) return;
            await w.WriteLineAsync(JsonSerializer.Serialize(new { respondido = true, d.sim, d.respostas }).AsMemory(), serverToken);
        }
        catch { }
    }

    // Só a ação explícita da tela configura os aplicativos. Nunca alteramos
    // o modo de aprovação, regras de segurança ou a lista de hooks de terceiros.
    public static async Task<string> Configurar(string ia, bool ligar)
    {
        if (ia is not ("claude" or "chatgpt")) return "Assistente desconhecido.";
        await configLock.WaitAsync();
        try
        {
            if (!ligar)
            {
                File.Delete(Marcador(ia));
                Interacoes.CancelarOrigem(ia, "integracao");
                return "Conexão desativada. Os aplicativos voltam a pedir aprovação normalmente.";
            }
            if (!File.Exists(Helper)) return "O componente IlhotaInteracoes não está instalado.";
            string exe = ia == "chatgpt" ? CodexAssistente.Achar() : Assistente.AcharClaude();
            if (exe == null) return "Instale o programa oficial primeiro.";
            string arq = Config(ia);
            Directory.CreateDirectory(Path.GetDirectoryName(arq));
            string anterior = File.Exists(arq) ? File.ReadAllText(arq) : null;
            var raiz = anterior == null ? new JsonObject() : JsonNode.Parse(anterior) as JsonObject;
            if (raiz == null) return "Configuração existente inválida. Não alterei o arquivo.";
            var hooks = raiz["hooks"] as JsonObject;
            if (hooks == null) { if (raiz["hooks"] != null) return "Configuração de hooks incompatível."; hooks = new(); raiz["hooks"] = hooks; }
            var lista = hooks["PermissionRequest"] as JsonArray;
            if (lista == null) { if (hooks["PermissionRequest"] != null) return "PermissionRequest incompatível."; lista = new(); hooks["PermissionRequest"] = lista; }
            // Em Claude a forma exec evita problemas com aspas e shell. No Codex
            // o shell nativo do Windows executa a forma PowerShell documentada.
            string comando = ia == "claude" ? Helper : "& '" + Helper.Replace("'","''") + "' --hook chatgpt";
            var handler = new JsonObject { ["type"] = "command", ["command"] = comando, ["timeout"] = 600 };
            if (ia == "claude") handler["args"] = new JsonArray(JsonValue.Create("--hook"), JsonValue.Create(ia));
            else handler["commandWindows"] = comando;
            bool existe = lista.OfType<JsonObject>().Any(g => g["hooks"] is JsonArray h && h.OfType<JsonObject>().Any(x => x["command"]?.ToString() == comando));
            if (!existe)
            {
                lista.Add(new JsonObject { ["matcher"] = "", ["hooks"] = new JsonArray(handler) });
                if (anterior != null) File.WriteAllText(arq + ".ilhota-" + Guid.NewGuid().ToString("N") + ".bak", anterior);
                if (File.Exists(arq) != (anterior != null) || (anterior != null && File.ReadAllText(arq) != anterior))
                    return "O arquivo mudou durante a configuração; tente novamente.";
                string tmp = arq + ".ilhota.tmp";
                File.WriteAllText(tmp, raiz.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
                File.Move(tmp, arq, true);
            }
            // Um MCP limitado só a perguntas, sem acesso aos arquivos nem execução.
            // Se o nome já existe, não substituímos a configuração de terceiros.
            var (get, getSaida) = await Assistente.Rodar(exe, ia == "chatgpt" ? "mcp get ilhota_interacoes --json" : "mcp get ilhota_interacoes", 15000);
            bool mcp = get == 0 && getSaida.Replace("\\\\","\\").Contains(Helper, StringComparison.OrdinalIgnoreCase);
            bool ausente = get != 0 && (getSaida.Contains("not found", StringComparison.OrdinalIgnoreCase) ||
                getSaida.Contains("no mcp server", StringComparison.OrdinalIgnoreCase) || getSaida.Contains("does not exist", StringComparison.OrdinalIgnoreCase));
            if (ausente)
            {
                var arg = ia == "chatgpt" ? "mcp add ilhota_interacoes -- " : "mcp add --scope user --transport stdio ilhota_interacoes -- ";
                var (res, _) = await Assistente.Rodar(exe, arg + "\"" + Helper + "\" --mcp " + ia, 30000);
                mcp = res == 0;
            }
            Directory.CreateDirectory(Dados.PastaLocal);
            File.WriteAllText(Marcador(ia),"1");
            return (mcp ? "Ligado. " : "Ligado para permissões; não consegui confirmar as perguntas. ") +
                (ia == "chatgpt" ? "Falta um passo: abra o Codex, confirme a Ilhota quando ele perguntar (ou digite /hooks) e comece uma conversa nova." : "Feche e abra de novo a conversa do Claude Code para valer.");
        }
        catch { return "Não consegui configurar os aplicativos externos sem risco de alterar as regras existentes."; }
        finally { configLock.Release(); }
    }
}
