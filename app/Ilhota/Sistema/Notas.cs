// 0.32: as Notas da pessoa. Ficam só neste PC, em %APPDATA%\Ilhota\notas.json (com a versão anterior em notas.json.bak).
// Cada tela manda só a nota que mudou; o arquivo é trocado inteiro, com o disco forçado a gravar, para uma queda de
// energia nunca deixar as notas pela metade.
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Ilhota.Sistema;

static class Notas
{
    static readonly object trava = new();
    static List<JsonObject> lista;
    static string Arquivo => Path.Combine(Dados.Pasta, "notas.json");
    public const int DIAS_LIXEIRA = 30;

    static List<JsonObject> Lista { get { lock (trava) return lista ??= Abrir(); } }
    public static void Esquecer() { lock (trava) lista = null; } // para os testes

    static List<JsonObject> Abrir()
    {
        foreach (var arq in new[] { Arquivo, Arquivo + ".bak" })
            try
            {
                if (!File.Exists(arq)) continue;
                if (JsonNode.Parse(File.ReadAllText(arq))?["notas"] is not JsonArray a) throw new JsonException("sem a lista");
                var l = a.OfType<JsonObject>().Where(n => Id(n) != "").Select(n => (JsonObject)n.DeepClone()).ToList();
                if (arq != Arquivo) { Dados.Log("notas: usei a cópia anterior"); try { if (File.Exists(Arquivo)) File.Copy(Arquivo, Arquivo + ".estragado", true); } catch { } }
                long limite = DateTimeOffset.UtcNow.AddDays(-DIAS_LIXEIRA).ToUnixTimeMilliseconds();
                l.RemoveAll(n => Numero(n["lx"]) is > 0 and var lx && lx < limite);
                return l;
            }
            catch (Exception e) { Dados.Log("notas (ler " + Path.GetFileName(arq) + "): " + e.Message); }
        return new();
    }
    static string Id(JsonObject n) { try { return n["id"]?.GetValue<string>() ?? ""; } catch { return ""; } }
    static double Numero(JsonNode n) { try { return n?.GetValue<double>() ?? 0; } catch { return 0; } }

    public static string Json() { lock (trava) return new JsonArray(Lista.Select(n => n.DeepClone()).ToArray()).ToJsonString(); }

    // Devolve o que as outras telas precisam receber. op vivo: a nota está sendo arrastada; mostra sem gravar.
    public static string Mudar(JsonElement m)
    {
        lock (trava)
        {
            var l = Lista; string op = m.GetProperty("op").GetString();
            if (op is "salvar" or "vivo")
            {
                if (JsonNode.Parse(m.GetProperty("nota").GetRawText()) is not JsonObject n || Id(n) == "") return null;
                int i = l.FindIndex(x => Id(x) == Id(n));
                if (op == "vivo") { var c = l.Select(x => (JsonNode)x.DeepClone()).ToList(); if (i >= 0) c[i] = n; return new JsonArray(c.ToArray()).ToJsonString(); }
                if (i >= 0) l[i] = n; else l.Add(n);
            }
            else if (op == "apagar") { var ids = m.GetProperty("ids").EnumerateArray().Select(x => x.GetString()).ToHashSet(); l.RemoveAll(x => ids.Contains(Id(x)) && Numero(x["lx"]) > 0); } // só o que está na lixeira
            else return null;
            Gravar(l); return Json();
        }
    }

    static void Gravar(List<JsonObject> l)
    {
        try
        {
            string tmp = Arquivo + ".tmp";
            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            { var b = Encoding.UTF8.GetBytes(new JsonObject { ["notas"] = new JsonArray(l.Select(n => n.DeepClone()).ToArray()) }.ToJsonString()); f.Write(b); f.Flush(true); }
            if (File.Exists(Arquivo)) File.Replace(tmp, Arquivo, Arquivo + ".bak", true); else File.Move(tmp, Arquivo);
        }
        catch (Exception e) { Dados.Log("notas (gravar): " + e.Message); }
    }

    // há nota fora da ilha? mesa: presa na área de trabalho; frente: por cima das janelas (adesiva sempre visível ou janela separada)
    public static (bool mesa, bool frente) Fora()
    {
        lock (trava)
        {
            bool m = false, f = false;
            foreach (var n in Lista)
            {
                if (Numero(n["lx"]) > 0) continue;
                if (n["ad"] is JsonObject a) { string p = ""; try { p = a["p"]?.GetValue<string>(); } catch { } if (p == "frente") f = true; else m = true; }
                if (n["solta"] is JsonObject) f = true;
            }
            return (m, f);
        }
    }
}
