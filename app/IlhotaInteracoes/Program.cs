using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

// Executável console, chamado pelos hooks/MCP oficiais. Não inicia outra
// Ilhota e não executa nenhuma ferramenta do agente. Só transmite a decisão.
static class Program
{
    static string Pipe => "Ilhota.Interacoes." + WindowsIdentity.GetCurrent().User.Value;
    static readonly object saida = new();
    static readonly ConcurrentDictionary<string, CancellationTokenSource> chamadas = new();
    static JsonElement Prop(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? v : default;
    static string Str(JsonElement e, string k) => Prop(e, k).ValueKind == JsonValueKind.String ? Prop(e, k).GetString() : "";
    static void Escrever(object obj) { lock (saida) { Console.WriteLine(JsonSerializer.Serialize(obj)); Console.Out.Flush(); } }

    static async Task<JsonElement> Consultar(string ia, string tipo, JsonElement dados, CancellationToken ct)
    {
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limite.CancelAfter(TimeSpan.FromMinutes(9));
        using var pipe = new NamedPipeClientStream(".", Pipe, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await pipe.ConnectAsync(1800, limite.Token);
        using var w = new StreamWriter(pipe, new UTF8Encoding(false), 4096, true) { AutoFlush = true };
        using var r = new StreamReader(pipe, Encoding.UTF8, false, 4096, true);
        await w.WriteLineAsync(JsonSerializer.Serialize(new { ia, tipo, dados }).AsMemory(), limite.Token);
        var resposta = await r.ReadLineAsync(limite.Token);
        if (resposta == null || resposta.Length > 256000) return default;
        using var d = JsonDocument.Parse(resposta);
        return d.RootElement.Clone();
    }

    static async Task Hook(string ia)
    {
        // Saída vazia de decisão mantém a aprovação normal na origem (nunca allow).
        object resposta = new { };
        try
        {
            if (Environment.GetEnvironmentVariable("ILHOTA_ASSISTENTE_INTERNO") == "1") { Escrever(resposta); return; }
            string entrada = await Console.In.ReadToEndAsync();
            if (entrada.Length > 128000) { Escrever(resposta); return; }
            using var d = JsonDocument.Parse(entrada);
            if (Str(d.RootElement, "hook_event_name") == "PermissionRequest")
            {
                var r = await Consultar(ia, "permissao", d.RootElement, CancellationToken.None);
                if (Prop(r, "respondido").ValueKind == JsonValueKind.True)
                {
                    var sim = Prop(r, "sim").ValueKind == JsonValueKind.True;
                    object decisao = sim ? new { behavior = "allow" } : new { behavior = "deny", message = "O usuário negou na Ilhota." };
                    if (sim && ia == "claude" && Str(d.RootElement, "tool_name") == "AskUserQuestion")
                    {
                        var perguntas = Prop(Prop(d.RootElement, "tool_input"), "questions");
                        var respostas = Prop(r, "respostas");
                        var mapa = perguntas.EnumerateArray().Select((q,i) => (q: Str(q,"question"), i))
                            .ToDictionary(x => x.q, x => string.Join(", ", respostas.GetProperty(x.i.ToString()).EnumerateArray().Select(y => y.GetString())));
                        decisao = new { behavior = "allow", updatedInput = new { questions = perguntas, answers = mapa } };
                    }
                    resposta = new { hookSpecificOutput = new { hookEventName = "PermissionRequest", decision = decisao } };
                }
            }
        }
        catch { }
        Escrever(resposta);
    }

    static async Task Mcp(string ia)
    {
        string linha;
        while ((linha = await Console.In.ReadLineAsync()) != null)
        {
            if (linha.Length > 128000) continue;
            try
            {
                using var doc = JsonDocument.Parse(linha);
                var m = doc.RootElement; var id = Prop(m, "id"); var pars = Prop(m, "params");
                string metodo = Str(m, "method");
                if (metodo == "notifications/cancelled")
                {
                    var req = Prop(pars, "requestId");
                    if (req.ValueKind != JsonValueKind.Undefined && chamadas.TryGetValue(req.GetRawText(), out var c)) c.Cancel();
                    continue;
                }
                if (id.ValueKind == JsonValueKind.Undefined) continue;
                switch (metodo)
                {
                    case "initialize":
                        Escrever(new { jsonrpc = "2.0", id, result = new { protocolVersion = Str(pars,"protocolVersion"), capabilities = new { tools = new { } }, serverInfo = new { name = "ilhota-interacoes", version = "1" } } }); break;
                    case "ping": Escrever(new { jsonrpc = "2.0", id, result = new { } }); break;
                    case "tools/list":
                        Escrever(new { jsonrpc = "2.0", id, result = new { tools = new[] { new { name = "perguntar", description = "Peça esclarecimento ao usuário por uma notificação interativa persistente da Ilhota. Aguarde a resposta.",
                            inputSchema = new { type = "object", properties = new { pergunta = new { type = "string" }, opcoes = new { type = "array", items = new { type = "string" } } }, required = new[] {"pergunta"} } } } } }); break;
                    case "tools/call":
                        if (Str(pars, "name") != "perguntar") { Escrever(new { jsonrpc = "2.0", id, error = new { code = -32601, message = "Ferramenta desconhecida." } }); break; }
                        var reqId = id.Clone(); var args = Prop(pars, "arguments").Clone();
                        var ct = new CancellationTokenSource(); string chave = reqId.GetRawText();
                        if (!chamadas.TryAdd(chave, ct)) { ct.Dispose(); break; }
                        _ = Task.Run(async () =>
                        {
                            string texto = "A pergunta foi cancelada ou a Ilhota não está disponível.";
                            bool ok = false;
                            try
                            {
                                var r = await Consultar(ia, "pergunta", args, ct.Token);
                                if (Prop(r, "respondido").ValueKind == JsonValueKind.True && Prop(r, "sim").ValueKind == JsonValueKind.True)
                                { texto = string.Join(", ", Prop(Prop(r, "respostas"), "0").EnumerateArray().Select(x => x.GetString())); ok = true; }
                            }
                            catch { }
                            finally { chamadas.TryRemove(chave, out _); ct.Dispose(); }
                            Escrever(new { jsonrpc = "2.0", id = reqId, result = new { content = new[] { new { type = "text", text = texto } }, isError = !ok } });
                        });
                        break;
                    default: Escrever(new { jsonrpc = "2.0", id, error = new { code = -32601, message = "Método desconhecido." } }); break;
                }
            }
            catch { }
        }
        foreach (var c in chamadas.Values) c.Cancel();
    }

    static async Task Main(string[] args)
    {
        Console.InputEncoding = Encoding.UTF8; Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length != 2 || args[1] is not ("claude" or "chatgpt")) return;
        if (args[0] == "--hook") await Hook(args[1]);
        if (args[0] == "--mcp") await Mcp(args[1]);
    }
}
