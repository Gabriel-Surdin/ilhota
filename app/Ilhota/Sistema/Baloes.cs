// Balões do canto do Windows (ShowBanner, o mesmo ajuste de Configurações > Notificações): some enquanto a Ilhota
// mostra os avisos e volta como estava. O valor de antes fica no registro, ao lado do que foi mudado: até a 0.30.0 ficava
// num arquivo que podia se perder numa queda de energia, e aí o "desligado" posto pela Ilhota virava o "de antes".
using Microsoft.Win32;

namespace Ilhota.Sistema;

static class Baloes
{
    public static string CFG = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings", RAIZ = @"Software\Ilhota";
    static string Guarda => RAIZ + @"\Baloes";

    // Uma vez só, ao abrir. jaUsava: este PC já teve uma versão que podia ter perdido o valor de antes; o "desligado" que
    // sobrou não tem como ser separado de uma escolha da pessoa, então volta ao padrão do Windows (ligado).
    public static void Conferir(bool jaUsava, string arquivoAntigo)
    {
        try
        {
            using var r = Registry.CurrentUser.CreateSubKey(RAIZ);
            if (r.GetValue("BaloesConferidos") != null) return;
            int n = 0;
            if (jaUsava)
            {
                using var c = Registry.CurrentUser.OpenSubKey(CFG);
                if (c != null) foreach (var app in c.GetSubKeyNames())
                {
                    using var k = c.OpenSubKey(app, true);
                    if (k?.GetValue("ShowBanner") is int v && v == 0) { k.DeleteValue("ShowBanner", false); n++; }
                }
            }
            r.SetValue("BaloesConferidos", 1, RegistryValueKind.DWord);
            if (File.Exists(arquivoAntigo)) File.Delete(arquivoAntigo);
            if (n > 0) Dados.Log("balões: " + n + " app(s) estavam sem balão no Windows por causa de uma versão antiga; corrigido");
        }
        catch (Exception e) { Dados.Log("balões (conferir): " + e.Message); }
    }

    public static void Esconder(IEnumerable<string> apps)
    {
        try
        {
            using var g = Registry.CurrentUser.CreateSubKey(Guarda);
            foreach (var app in apps)
            {
                if (app == "" || app.Contains("Ilhota", StringComparison.OrdinalIgnoreCase)) continue;
                using var k = Registry.CurrentUser.CreateSubKey(CFG + "\\" + app);
                object v = k.GetValue("ShowBanner");
                if (g.GetValue(app) == null) g.SetValue(app, v == null ? "" : Convert.ToString(v)); // primeiro guarda, depois muda
                if (v is not int n || n != 0) k.SetValue("ShowBanner", 0, RegistryValueKind.DWord);
            }
        }
        catch (Exception e) { Dados.Log("balões: " + e.Message); }
    }

    public static void Devolver()
    {
        try
        {
            using var g = Registry.CurrentUser.OpenSubKey(Guarda, true); if (g == null) return;
            foreach (var app in g.GetValueNames())
            {
                using (var k = Registry.CurrentUser.OpenSubKey(CFG + "\\" + app, true))
                    if (k != null) { if (int.TryParse(g.GetValue(app) as string, out int n)) k.SetValue("ShowBanner", n, RegistryValueKind.DWord); else k.DeleteValue("ShowBanner", false); }
                g.DeleteValue(app, false);
            }
        }
        catch (Exception e) { Dados.Log("balões (devolver): " + e.Message); }
    }
}
