using System.Text.RegularExpressions;

namespace Ilhota.Sistema;

// A pasta onde o executável será usado é criada desde o início. Não renomear
// pastas que contêm binários recém-executados: Windows/antivírus podem estar
// mantendo handles abertos. Só um marcador pequeno e completo publica o slot.
static class RuntimeAssistente
{
    const string Marcador = ".ilhota-pronto";
    internal static string NovaPasta(string home, string versao)
    {
        string raiz = Path.Combine(home, "runtime");
        Directory.CreateDirectory(raiz);
        string pasta = Path.Combine(raiz, versao + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        return pasta;
    }

    internal static bool Pronta(string pasta, string versao)
    {
        try { return File.ReadAllText(Path.Combine(pasta, Marcador)) == versao; }
        catch { return false; }
    }

    internal static string Buscar(string home, string versao, Func<string, string> resolver)
    {
        try
        {
            string raiz = Path.Combine(home, "runtime");
            if (!Directory.Exists(raiz)) return null;
            foreach (var pasta in Directory.EnumerateDirectories(raiz, versao + "-*")
                .Where(p => Regex.IsMatch(Path.GetFileName(p), "^" + Regex.Escape(versao) + "-[0-9a-f]{32}$"))
                .OrderByDescending(p => File.GetLastWriteTimeUtc(Path.Combine(p, Marcador))))
            {
                if (!Pronta(pasta, versao)) continue;
                string encontrada = resolver(pasta);
                if (encontrada != null) return encontrada;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return null;
    }

    internal static void Concluir(string pasta, string versao)
    {
        // O leitor ignora inclusive um marcador truncado por desligamento.
        using var f = new FileStream(Path.Combine(pasta, Marcador), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        f.Write(System.Text.Encoding.UTF8.GetBytes(versao));
        f.Flush(true);
    }

    internal static void LimparIncompleta(string pasta, string versao)
    {
        if (pasta == null || Pronta(pasta, versao)) return;
        try { Directory.Delete(pasta, true); } catch { }
    }
}
