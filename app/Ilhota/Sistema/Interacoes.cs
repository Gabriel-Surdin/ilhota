using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Ilhota.Sistema;

// Fila única para todas as WebViews. Um cartão não equivale a uma autorização:
// só uma resposta explícita, para o ID vivo, libera a continuação correspondente.
static class Interacoes
{
    public record Opcao(string label, string description);
    public record Pergunta(string id, string texto, Opcao[] opcoes, bool multipla, bool livre);
    public record Cartao(string id, string ia, string titulo, string detalhe, object[] itens,
        Pergunta[] perguntas, bool perigo, string origem, string aumid, string estado, DateTime criado, string app = "");
    public record Decisao(bool sim, Dictionary<string, string[]> respostas, bool respondido = true);
    record Pendente(Cartao Cartao, TaskCompletionSource<Decisao> Espera);

    static readonly object trava = new();
    static readonly Dictionary<string, Pendente> ativos = new();
    static readonly Dictionary<string, Cartao> registros = new();
    static bool carregado;
    static long revisao;
    static string Arquivo => Path.Combine(Dados.PastaLocal, "interacoes.dat");
    public static Action Mudou = () => { };

    static void Carregar()
    {
        if (carregado) return;
        carregado = true;
        try
        {
            if (!File.Exists(Arquivo)) return;
            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(Arquivo), null, DataProtectionScope.CurrentUser);
            using var doc = JsonDocument.Parse(bytes);
            foreach (var c in doc.RootElement.GetProperty("cartoes").Deserialize<Cartao[]>() ?? Array.Empty<Cartao>())
            {
                // 0.16.29: aviso comum dos apps não é mais cartão; os antigos e os já expirados saem do arquivo.
                if (c.origem == "externa" || c.estado == "expirada") continue;
                // Não há como recuperar a chamada RPC pendente de um processo que já acabou.
                registros[c.id] = c with { estado = "expirada" };
            }
        }
        catch { Dados.Log("interações: histórico local não pôde ser lido"); }
    }

    static void Salvar()
    {
        revisao++;
        try
        {
            Directory.CreateDirectory(Dados.PastaLocal);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(new { cartoes = registros.Values.ToArray(), encerrados = Array.Empty<string>() });
            string temporario = Arquivo + ".tmp";
            File.WriteAllBytes(temporario, ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser));
            File.Move(temporario, Arquivo, true);
        }
        catch { Dados.Log("interações: não consegui gravar o histórico local"); }
    }

    public static object Estado()
    {
        lock (trava)
        {
            Carregar();
            return new { revisao, cartoes = registros.Values.OrderBy(c => c.criado).ToArray() };
        }
    }

    public static Task<Decisao> Pedir(string ia, string titulo, string detalhe, object[] itens = null,
        Pergunta[] perguntas = null, bool perigo = false, CancellationToken cancelamento = default, string origem = "ilhota")
    {
        var c = new Cartao(Guid.NewGuid().ToString("N"), ia, titulo, detalhe, itens ?? Array.Empty<object>(),
            perguntas ?? Array.Empty<Pergunta>(), perigo, origem, "", "pendente", DateTime.Now);
        var espera = new TaskCompletionSource<Decisao>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (trava)
        {
            Carregar();
            if (cancelamento.IsCancellationRequested) return Task.FromResult(new Decisao(false, new(), false));
            registros[c.id] = c;
            ativos[c.id] = new(c, espera);
            Salvar();
        }
        var reg = cancelamento.Register(() => Expirar(c.id));
        _ = espera.Task.ContinueWith(_ => reg.Dispose(), TaskScheduler.Default);
        Mudou();
        return espera.Task;
    }

    public static bool Responder(string id, bool sim, Dictionary<string, string[]> respostas)
    {
        Pendente p;
        lock (trava)
        {
            Carregar();
            if (!ativos.TryGetValue(id, out p)) return false;
            respostas ??= new();
            if (sim)
            {
                if (respostas.Count != p.Cartao.perguntas.Length) return false;
                foreach (var q in p.Cartao.perguntas)
                {
                    if (!respostas.TryGetValue(q.id, out var r) || r == null || r.Length == 0 ||
                        (!q.multipla && r.Length != 1) || r.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 4000) ||
                        (!q.livre && r.Any(x => !q.opcoes.Any(o => o.label == x)))) return false;
                }
            }
            ativos.Remove(id);
            registros.Remove(id);
            Salvar();
        }
        p.Espera.TrySetResult(new(sim, sim ? respostas : new()));
        Mudou();
        return true;
    }

    static void Expirar(string id)
    {
        Pendente p;
        lock (trava)
        {
            if (!ativos.Remove(id, out p)) return;
            registros[id] = p.Cartao with { estado = "expirada" };
            Salvar();
        }
        p.Espera.TrySetResult(new(false, new(), false));
        Mudou();
    }

    public static void Cancelar(string ia) => CancelarOrigem(ia, "ilhota");

    public static void CancelarOrigem(string ia, string origem)
    {
        string[] ids;
        lock (trava) { ids = ativos.Values.Where(p => p.Cartao.ia == ia && p.Cartao.origem == origem).Select(p => p.Cartao.id).ToArray(); }
        foreach (var id in ids) Expirar(id);
    }
}
