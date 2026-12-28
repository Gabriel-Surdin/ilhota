using System.Text.Json;

namespace Ilhota.Sistema;

// O "Google Drive para computador" cria a pasta "Meu Drive" e sincroniza sozinho. A Ilhota guarda ali, na pasta
// Ilhota, a cópia dos ajustes e os copiados fixados. Sem senha nem chave; sem o Drive instalado, fica só no PC.
static class DriveLocal
{
    static string guardado; static DateTime quando;
    public static string Achar()
    {
        if ((DateTime.Now - quando).TotalSeconds < 60) return guardado;
        quando = DateTime.Now;
        return guardado = Procurar();
    }

    // "Meu Drive"/"My Drive" na raiz das unidades (padrão: G:) e na pasta do usuário (modo espelho)
    static string Procurar()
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

    // Meu Drive\Ilhota; quem tinha escolhido "Só neste PC" (config.pratSoLocal) continua assim
    public static string Pasta()
    {
        try
        {
            using var cf = JsonDocument.Parse(Dados.LerConfig());
            if (cf.RootElement.TryGetProperty("pratSoLocal", out var v) && v.ValueKind == JsonValueKind.True) return null;
        }
        catch { }
        var d = Achar(); if (d == null) return null;
        string p = Path.Combine(d, "Ilhota");
        try { Directory.CreateDirectory(p); return p; } catch (Exception e) { Dados.Log("drive (criar pasta): " + e.Message); return null; }
    }
}
