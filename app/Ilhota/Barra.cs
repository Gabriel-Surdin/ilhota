// Esconde e devolve a barra de tarefas do Windows (a principal e as dos outros monitores).
//
// Regra de ouro: o PC nunca pode ficar sem barra. Quem devolve:
//  - a própria Ilhota ao fechar (normal, erro, logoff);
//  - o Guardião (processo separado) se a Ilhota fechar ou travar, e pelo atalho Ctrl + Alt + Shift + B;
//  - "Ilhota.exe --devolver" (usado pelo instalador e pelo desinstalador).
// O jeito como a barra estava antes (auto-ocultar ou não) fica guardado em barra-original.txt.
using System.Runtime.InteropServices;

namespace Ilhota;

static class Barra
{
    const uint ABM_GETSTATE = 4, ABM_SETSTATE = 10;
    const int ABS_AUTOHIDE = 1, ABS_ALWAYSONTOP = 2;
    const int SW_HIDE = 0, SW_SHOWNA = 8;

    static string ArquivoEstado => Path.Combine(Dados.Pasta, "barra-original.txt");
    // Desligando/reiniciando com a Ilhota marcada para abrir com o Windows: a barra fica em "ocultar
    // automaticamente" de propósito, para não aparecer no próximo início enquanto a Ilhota não abre.
    // (Ela continua lá: encostar o mouse embaixo mostra. Ctrl+Alt+Shift+B ou fechar a Ilhota devolvem como era.)
    static string ArquivoDesligando => Path.Combine(Dados.Pasta, "desligando.txt");
    public static bool Escondida { get; private set; }
    // 0.15.1: "Manter a barra do Windows" (Ajustes > Na tela): a Ilhota convive com a barra e não esconde nada
    public static bool Manter;
    static Barra() { try { using var cf = System.Text.Json.JsonDocument.Parse(Dados.LerConfig()); Manter = cf.RootElement.TryGetProperty("barraWin", out var b) && b.GetString() == "manter"; } catch { } }
    public static void TrocarManter(bool manter)
    {
        if (manter == Manter) return;
        Manter = manter;
        if (manter) Mostrar(); else Esconder();
        Dados.Log("barra do Windows: " + (manter ? "mantida junto com a Ilhota" : "escondida (a Ilhota faz o papel dela)"));
    }
    // devolve a barra como era, sem mexer nos balões de notificação (isso é outro ajuste)
    static void Mostrar()
    {
        try
        {
            int original = ABS_ALWAYSONTOP;
            if (File.Exists(ArquivoEstado) && int.TryParse(File.ReadAllText(ArquivoEstado).Trim(), out int lido)) original = lido;
            foreach (var h in Barras()) Nativo.ShowWindow(h, SW_SHOWNA);
            DefinirEstado(original);
            try { File.Delete(ArquivoEstado); } catch { }
        }
        catch (Exception e) { Dados.Log("barra (mostrar): " + e.Message); }
        Escondida = false;
    }
    // Espessura da barra do Windows que fica à vista neste monitor (em cima e embaixo), em pixels; 0 se escondida/auto-ocultar
    public static (int cima, int baixo) Espessura(Rectangle tela)
    {
        int cima = 0, baixo = 0;
        if (!Manter) return (0, 0);
        try
        {
            foreach (var h in Barras())
            {
                if (!Nativo.IsWindowVisible(h) || !GetWindowRect(h, out var r)) continue;
                var ret = Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
                if (!ret.IntersectsWith(tela) || ret.Width < tela.Width * 0.6) continue;
                if (Math.Abs(ret.Bottom - tela.Bottom) <= 2 && ret.Top > tela.Top + tela.Height / 2) baixo = Math.Max(baixo, tela.Bottom - ret.Top);
                else if (Math.Abs(ret.Top - tela.Top) <= 2 && ret.Bottom < tela.Top + tela.Height / 2) cima = Math.Max(cima, ret.Bottom - tela.Top);
            }
        }
        catch { }
        // auto-ocultar: a barra fica quase toda para fora da tela (só 2 px); não conta
        if (baixo <= 4) baixo = 0; if (cima <= 4) cima = 0;
        return (cima, baixo);
    }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Nativo.RECT r);

    static List<IntPtr> Barras()
    {
        var l = new List<IntPtr>();
        var p = Nativo.BarraDoExplorer();
        if (p != IntPtr.Zero) l.Add(p);
        IntPtr s = IntPtr.Zero;
        while ((s = Nativo.FindWindowEx(IntPtr.Zero, s, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) l.Add(s);
        return l;
    }

    static Nativo.APPBARDATA Dados0()
    {
        var d = new Nativo.APPBARDATA();
        d.cbSize = Marshal.SizeOf(d);
        d.hWnd = Nativo.BarraDoExplorer();
        return d;
    }

    static int Estado() { var d = Dados0(); return (int)Nativo.SHAppBarMessage(ABM_GETSTATE, ref d).ToInt64(); }
    static void DefinirEstado(int e) { var d = Dados0(); d.lParam = (IntPtr)e; Nativo.SHAppBarMessage(ABM_SETSTATE, ref d); }

    public static void Esconder()
    {
        if (Manter) return;
        try
        {
            // Guarda como estava só na primeira vez: se a Ilhota caiu antes, o arquivo antigo é o certo.
            if (!File.Exists(ArquivoEstado)) File.WriteAllText(ArquivoEstado, Estado().ToString());
            try { File.Delete(ArquivoDesligando); } catch { }
            DefinirEstado(ABS_AUTOHIDE | ABS_ALWAYSONTOP); // janelas maximizadas usam a tela toda
            foreach (var h in Barras()) Nativo.ShowWindow(h, SW_HIDE);
            Escondida = true;
        }
        catch (Exception e) { Dados.Log("barra (esconder): " + e.Message); }
    }

    public static void ParaDesligar()
    {
        bool comWindows = false;
        try { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"); comWindows = k?.GetValue("Ilhota") != null; } catch { }
        if (!comWindows) { Devolver(); return; }
        try { File.WriteAllText(ArquivoDesligando, DateTime.Now.ToString("s")); } catch { }
        Dados.Log("barra: o PC vai desligar/reiniciar; a barra do Windows fica escondida até a Ilhota abrir");
        Sistema.Avisos.DevolverBaloes();
        Dados.CopiaFinal();
    }

    static bool Desligando()
    {
        try { return File.Exists(ArquivoDesligando) && (DateTime.Now - File.GetLastWriteTime(ArquivoDesligando)).TotalMinutes < 3; } catch { return false; }
    }

    public static void Devolver()
    {
        if (Desligando()) { Escondida = false; return; }
        try
        {
            int original = ABS_ALWAYSONTOP;
            if (File.Exists(ArquivoEstado) && int.TryParse(File.ReadAllText(ArquivoEstado).Trim(), out int lido)) original = lido;
            foreach (var h in Barras()) Nativo.ShowWindow(h, SW_SHOWNA);
            DefinirEstado(original);
            try { File.Delete(ArquivoEstado); } catch { }
        }
        catch (Exception e) { Dados.Log("barra (devolver): " + e.Message); }
        Escondida = false;
        Sistema.Avisos.DevolverBaloes(); // os balões de notificação do Windows também voltam
    }

    // Chamado de tempos em tempos: se o Windows mostrou a barra de novo (Explorer reiniciou, outro monitor ligado), esconde.
    public static void Conferir()
    {
        if (!Escondida || Manter) return;
        foreach (var h in Barras()) if (Nativo.IsWindowVisible(h)) Nativo.ShowWindow(h, SW_HIDE);
    }
}
