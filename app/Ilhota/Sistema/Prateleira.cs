using System.Text.Json;

namespace Ilhota.Sistema;

// 0.11: Prateleira > Arquivos no Google Drive. Usa o "Google Drive para computador" (ele cria a pasta "Meu Drive"
// e sincroniza sozinho): a Prateleira é a pasta Meu Drive\Ilhota. Soltar um arquivo COPIA para lá (o original fica).
// Sem senha nem chave na ilha. Sem o Drive instalado, volta ao jeito antigo (só guarda o caminho do arquivo).
static class Prateleira
{
    public static event Action Mudou;
    static FileSystemWatcher vigia;
    static readonly System.Threading.Timer avisar = new(_ => Mudou?.Invoke());
    static string pastaVigiada;

    // Onde o Drive está: procura "Meu Drive"/"My Drive" na raiz das unidades (padrão: G:) e na pasta do usuário (modo espelho)
    static string driveGuardado; static DateTime driveQuando;
    public static string Drive()
    {
        if ((DateTime.Now - driveQuando).TotalSeconds < 60) return driveGuardado;
        driveQuando = DateTime.Now;
        return driveGuardado = AcharDrive();
    }
    static string AcharDrive()
    {
        var lugares = new List<string>();
        try { foreach (var d in DriveInfo.GetDrives()) { try { if (d.DriveType != DriveType.CDRom && d.IsReady) lugares.Add(d.RootDirectory.FullName); } catch { } } } catch { }
        lugares.Add(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        foreach (var raiz in lugares)
            foreach (var nome in new[] { "Meu Drive", "My Drive", "Mi unidad" })
            {
                string p = Path.Combine(raiz, nome);
                try { if (Directory.Exists(p)) return p; } catch { }
            }
        return null;
    }

    // Ligado em Ajustes (config.pratSoLocal desliga) e com o Drive instalado → Meu Drive\Ilhota
    public static string Pasta()
    {
        try
        {
            using var cf = JsonDocument.Parse(Dados.LerConfig());
            if (cf.RootElement.TryGetProperty("pratSoLocal", out var v) && v.ValueKind == JsonValueKind.True) return null;
        }
        catch { }
        var d = Drive(); if (d == null) return null;
        string p = Path.Combine(d, "Ilhota");
        try { Directory.CreateDirectory(p); } catch (Exception e) { Dados.Log("prateleira (criar pasta no Drive): " + e.Message); return null; }
        Vigiar(p);
        return p;
    }

    static void Vigiar(string p)
    {
        if (pastaVigiada == p) return;
        pastaVigiada = p;
        try
        {
            vigia?.Dispose();
            vigia = new FileSystemWatcher(p) { IncludeSubdirectories = false, EnableRaisingEvents = true };
            FileSystemEventHandler mexeu = (s, e) => avisar.Change(600, Timeout.Infinite);
            vigia.Created += mexeu; vigia.Deleted += mexeu; vigia.Changed += mexeu; vigia.Renamed += (s, e) => avisar.Change(600, Timeout.Infinite);
        }
        catch (Exception e) { Dados.Log("prateleira (vigiar): " + e.Message); }
    }

    public static Dictionary<string, object> Estado()
    {
        string p = Pasta(), d = Drive();
        var r = new Dictionary<string, object> { ["modo"] = p != null ? "drive" : "local", ["temDrive"] = d != null, ["pasta"] = p ?? "" };
        if (p == null) return r;
        var itens = new List<object>();
        try
        {
            var di = new DirectoryInfo(p);
            foreach (var x in di.EnumerateFileSystemInfos())
            {
                if (x.Name.StartsWith("_") || x.Name.StartsWith(".") || x.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue; // _copiados e arquivos do sistema
                bool pasta = x is DirectoryInfo;
                long tam = 0; try { if (!pasta) tam = ((FileInfo)x).Length; } catch { }
                itens.Add(new Dictionary<string, object> { ["caminho"] = x.FullName, ["nome"] = x.Name, ["tam"] = tam, ["pasta"] = pasta, ["em"] = new DateTimeOffset(x.LastWriteTime).ToUnixTimeMilliseconds() });
            }
        }
        catch (Exception e) { Dados.Log("prateleira (listar): " + e.Message); }
        r["itens"] = itens.OrderByDescending(i => (long)((Dictionary<string, object>)i)["em"]).ToList();
        return r;
    }

    // Copia para a pasta do Drive (nome repetido vira "nome (2).ext"). Pastas vão inteiras.
    public static async Task<int> Guardar(IEnumerable<string> caminhos)
    {
        string p = Pasta(); if (p == null) return 0;
        int n = 0;
        await Task.Run(() =>
        {
            foreach (var c in caminhos)
            {
                try
                {
                    string origem = c.TrimEnd('\\');
                    if (Path.GetDirectoryName(origem)?.TrimEnd('\\').Equals(p.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) == true) continue; // já está lá
                    string destino = Livre(Path.Combine(p, Path.GetFileName(origem)));
                    if (Directory.Exists(origem)) CopiarPasta(origem, destino);
                    else File.Copy(origem, destino);
                    n++;
                }
                catch (Exception e) { Dados.Log("prateleira (copiar " + Path.GetFileName(c) + "): " + e.Message); }
            }
        });
        Dados.Log($"prateleira: {n} copiado(s) para o Drive");
        Mudou?.Invoke();
        return n;
    }

    static string Livre(string caminho)
    {
        if (!File.Exists(caminho) && !Directory.Exists(caminho)) return caminho;
        string dir = Path.GetDirectoryName(caminho), nome = Path.GetFileNameWithoutExtension(caminho), ext = Path.GetExtension(caminho);
        if (Directory.Exists(caminho)) { nome = Path.GetFileName(caminho); ext = ""; }
        for (int i = 2; ; i++) { string c = Path.Combine(dir, $"{nome} ({i}){ext}"); if (!File.Exists(c) && !Directory.Exists(c)) return c; }
    }

    static void CopiarPasta(string de, string para)
    {
        Directory.CreateDirectory(para);
        foreach (var f in Directory.GetFiles(de)) File.Copy(f, Path.Combine(para, Path.GetFileName(f)));
        foreach (var d in Directory.GetDirectories(de)) CopiarPasta(d, Path.Combine(para, Path.GetFileName(d)));
    }

    // Tirar = apagar a cópia da pasta do Drive (o Google Drive guarda na lixeira dele por 30 dias). Só dentro da pasta Ilhota.
    public static bool Tirar(string caminho)
    {
        string p = Pasta(); if (p == null) return false;
        try
        {
            string cheio = Path.GetFullPath(caminho);
            if (!cheio.StartsWith(Path.GetFullPath(p).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return false;
            // o Google Drive guarda o que sai da pasta na lixeira dele (30 dias)
            if (Directory.Exists(cheio)) Directory.Delete(cheio, true); else File.Delete(cheio);
            Dados.Log("prateleira: tirei " + Path.GetFileName(cheio));
            Mudou?.Invoke();
            return true;
        }
        catch (Exception e) { Dados.Log("prateleira (tirar): " + e.Message); return false; }
    }
}
