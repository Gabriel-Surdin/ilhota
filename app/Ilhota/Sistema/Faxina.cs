// 0.30: o Assistente saiu da Ilhota. Tira do PC o que ele deixou: os programas baixados (mais de 500 MB) e a ligação
// que a pessoa tinha feito com o Claude Code e o Codex; sem isso, os dois chamariam um programa que não existe mais.
// Só mexe no que aponta para a Ilhota. Roda a cada abertura, mas só trabalha enquanto sobrar alguma coisa.
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Ilhota.Sistema;

static class Faxina
{
    const string Programa = "IlhotaInteracoes", Nome = "ilhota_interacoes";

    public static void Fazer()
    {
        string casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string Perfil(string variavel) { var v = Environment.GetEnvironmentVariable(variavel); return string.IsNullOrWhiteSpace(v) ? null : v; }
        string claude = Perfil("CLAUDE_CONFIG_DIR"), codex = Perfil("CODEX_HOME") ?? Path.Combine(casa, ".codex");
        bool ok = Trocar(Path.Combine(claude ?? Path.Combine(casa, ".claude"), "settings.json"), SemGancho)
            & Trocar(Path.Combine(claude ?? casa, ".claude.json"), SemPerguntas)
            & Trocar(Path.Combine(codex, "hooks.json"), SemGancho)
            & Trocar(Path.Combine(codex, "config.toml"), SemPerguntasToml);
        if (ok) foreach (var f in new[] { "interacoes-claude.ativo", "interacoes-chatgpt.ativo", "interacoes.dat" }) try { File.Delete(Path.Combine(Dados.PastaLocal, f)); } catch { }
        foreach (var p in new[] { Path.Combine(Dados.PastaLocal, "assistente-codex"), Path.Combine(Dados.PastaLocal, "assistente-claude"), Path.Combine(Dados.Pasta, "assistente") }) Apagar(p);
    }

    // Troca o arquivo só se havia algo nosso e se ninguém mexeu nele no meio
    static bool Trocar(string arq, Func<string, string> tirar)
    {
        try
        {
            if (!File.Exists(arq)) return true;
            string antes = File.ReadAllText(arq);
            if (!antes.Contains(Programa) && !antes.Contains(Nome)) return true;
            string depois = tirar(antes); if (depois == null || depois == antes) return true;
            string tmp = arq + ".ilhota.tmp"; File.WriteAllText(tmp, depois, new UTF8Encoding(false));
            if (File.ReadAllText(arq) != antes) { File.Delete(tmp); return false; }
            File.Move(tmp, arq, true); Dados.Log("faxina: tirei a ligação com a Ilhota de " + Path.GetFileName(arq)); return true;
        }
        catch (Exception e) { Dados.Log("faxina (" + Path.GetFileName(arq) + "): " + e.Message); return false; }
    }

    static readonly JsonSerializerOptions Escrita = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // hooks.PermissionRequest: sai só o gancho que chama o nosso programa; os outros ficam como estão
    internal static string SemGancho(string json)
    {
        if (JsonNode.Parse(json) is not JsonObject raiz || raiz["hooks"] is not JsonObject hooks || hooks["PermissionRequest"] is not JsonArray grupos) return null;
        bool mudou = false;
        foreach (var g in grupos.OfType<JsonObject>().ToList())
        {
            if (g["hooks"] is not JsonArray l) continue;
            int eram = l.Count;
            foreach (var h in l.OfType<JsonObject>().Where(x => (x["command"]?.ToString() ?? "").Contains(Programa, StringComparison.OrdinalIgnoreCase)).ToList()) { l.Remove(h); mudou = true; }
            if (eram > 0 && l.Count == 0) grupos.Remove(g);
        }
        if (!mudou) return null;
        if (grupos.Count == 0) hooks.Remove("PermissionRequest");
        if (hooks.Count == 0) raiz.Remove("hooks");
        return raiz.ToJsonString(Escrita);
    }

    internal static string SemPerguntas(string json)
    {
        if (JsonNode.Parse(json) is not JsonObject raiz || raiz["mcpServers"] is not JsonObject l || l[Nome] is not JsonNode nosso || !nosso.ToJsonString().Contains(Programa, StringComparison.OrdinalIgnoreCase)) return null;
        l.Remove(Nome); return raiz.ToJsonString(Escrita);
    }

    // [mcp_servers.ilhota_interacoes] e as partes dele, até o próximo título
    internal static string SemPerguntasToml(string t) => Regex.Replace(t, @"^[ \t]*\[mcp_servers\." + Nome + @"(\.[^\]\r\n]*)?\][^\n]*(\n|\z)(?:(?![ \t]*\[)[^\n]*(\n|\z))*?(?=[ \t]*\[|\z)", "", RegexOptions.Multiline);

    // A pasta "trabalho" fica se tiver algo dentro: pode ser um arquivo que a pessoa pediu ao Assistente
    internal static void Apagar(string pasta)
    {
        try
        {
            if (!Directory.Exists(pasta)) return;
            string trabalho = Path.Combine(pasta, "trabalho"); bool guarda = Directory.Exists(trabalho) && Directory.EnumerateFileSystemEntries(trabalho).Any(), tirou = false;
            foreach (var x in new DirectoryInfo(pasta).EnumerateFileSystemInfos().ToList())
            {
                if (guarda && x.Name.Equals("trabalho", StringComparison.OrdinalIgnoreCase)) continue;
                tirou = true; Soltar(x); if (x is DirectoryInfo d) d.Delete(true); else x.Delete();
            }
            if (!guarda) Directory.Delete(pasta);
            if (tirou) Dados.Log("faxina: apaguei " + Path.GetFileName(pasta));
        }
        catch (Exception e) { Dados.Log("faxina (" + Path.GetFileName(pasta) + "): " + e.Message); }
    }
    // arquivo só de leitura não deixa a pasta ser apagada
    static void Soltar(FileSystemInfo x)
    {
        if (x.Attributes.HasFlag(FileAttributes.ReparsePoint)) return;
        if (x.Attributes.HasFlag(FileAttributes.ReadOnly)) x.Attributes &= ~FileAttributes.ReadOnly;
        if (x is DirectoryInfo d) foreach (var y in d.EnumerateFileSystemInfos()) Soltar(y);
    }
}
