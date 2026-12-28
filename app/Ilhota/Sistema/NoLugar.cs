// O que o Windows ainda mostra por conta dele e tem versão nossa: o quadrinho de volume (fones Bluetooth mudam o
// volume sem passar pelo teclado), a barra de encaixe ao arrastar e as janelas do Explorador que outros programas abrem.
// Nada é fechado à força: as duas primeiras só ficam com o desenho recortado para nada, e voltam quando a opção desliga.
using System.Runtime.InteropServices;
using System.Text;

namespace Ilhota.Sistema;

static class NoLugar
{
    delegate void Aviso(IntPtr g, uint ev, IntPtr h, int obj, int filho, uint th, uint t);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint de, uint ate, IntPtr mod, Aviso f, uint pid, uint th, uint op);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr g);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Nativo.RECT r);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redesenhar);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int t);

    const string XAML = "XamlExplorerHostIslandWindow";
    static readonly List<IntPtr> ganchos = new(); static Aviso proc; static Func<bool> volume, pastas; static Action mostrarVolume; static Action<string, string[]> abrir;
    static readonly HashSet<IntPtr> tapadas = new(), barras = new(); static IntPtr quadrinho; static int anotados; static long livreAte;
    static System.Windows.Forms.Timer relogio; static SynchronizationContext tela;

    public static void Comecar(Func<bool> podeVolume, Action mostrar, Func<bool> podePastas, Action<string, string[]> abrirPasta)
    {
        volume = podeVolume; mostrarVolume = mostrar; pastas = podePastas; abrir = abrirPasta; tela = SynchronizationContext.Current; proc = Chegou;
        foreach (uint ev in new uint[] { 0x8002 /* apareceu */, 0x8018 /* deixou de estar guardada */ }) ganchos.Add(SetWinEventHook(ev, ev, IntPtr.Zero, proc, 0, 0, 2));
        Som.MudouVolume = () => tela?.Post(_ => { if (volume() && quadrinho != IntPtr.Zero && AVista(quadrinho)) mostrarVolume(); }, null);
        relogio = new() { Interval = 2500 }; relogio.Tick += (_, _) => { if (volume()) Task.Run(Som.Acompanhar); else if (quadrinho != IntPtr.Zero) { Destapar(quadrinho); quadrinho = IntPtr.Zero; } }; relogio.Start();
    }
    public static void Parar()
    {
        relogio?.Stop(); foreach (var g in ganchos) UnhookWinEvent(g); ganchos.Clear(); foreach (var h in tapadas.ToArray()) Destapar(h); quadrinho = IntPtr.Zero;
    }
    // a própria pessoa pediu o do Windows: a próxima janela dele passa
    public static void Deixar() => livreAte = Environment.TickCount64 + 5000;

    static string Classe(IntPtr h) { var s = new StringBuilder(64); GetClassName(h, s, 64); return s.ToString(); }
    static bool AVista(IntPtr h) => Nativo.IsWindow(h) && Nativo.IsWindowVisible(h) && !(DwmGetWindowAttribute(h, 14, out int g, 4) == 0 && g != 0);
    static void Tapar(IntPtr h) { if (!tapadas.Add(h)) return; var r = CreateRectRgn(0, 0, 0, 0); if (SetWindowRgn(h, r, true) == 0) { DeleteObject(r); tapadas.Remove(h); } }
    static void Destapar(IntPtr h) { if (tapadas.Remove(h) && Nativo.IsWindow(h)) SetWindowRgn(h, IntPtr.Zero, true); }

    static void Chegou(IntPtr g, uint ev, IntPtr h, int obj, int filho, uint th, uint t)
    {
        if (obj != 0 || filho != 0 || h == IntPtr.Zero) return;
        try
        {
            string c = Classe(h);
            if (c == "CabinetWClass") { if (ev == 0x8002) Pasta(h); return; }
            if (c is XAML or "NativeHWNDHost") Quadrinho(h, c);
        }
        catch (Exception e) { Dados.Log("no lugar do Windows: " + e.Message); }
    }

    // ---------- volume: só é o quadrinho se o volume mudou no mesmo instante (o Windows usa a mesma janela para outros avisos)
    static async void Quadrinho(IntPtr h, string classe)
    {
        if (!GetWindowRect(h, out var r)) return; int w = r.R - r.L, a = r.B - r.T; double k = GetDpiForWindow(h) / 96.0; if (k <= 0) k = 1;
        if (anotados < 14) { anotados++; Dados.Log($"no lugar do Windows: {classe} [{r.L},{r.T},{r.R},{r.B}], volume há {Math.Min(99999, Environment.TickCount64 - Som.MudouEm)} ms"); }
        if (Encaixe.Andando || w < 8 || w > 620 * k || a > 340 * k) return;
        for (int i = 0; i < 6; i++)
        {
            if (Environment.TickCount64 - Som.MudouEm < 900)
            {
                if (!volume()) { Destapar(h); return; }
                Tapar(h); quadrinho = h; mostrarVolume(); return;
            }
            await Task.Delay(i < 3 ? 25 : 90);
        }
        Destapar(h); if (quadrinho == h) quadrinho = IntPtr.Zero; // outro aviso na mesma janela: esse aparece
    }

    // ---------- barra de encaixe do Windows: enquanto uma janela é arrastada, o que ele põe no alto da tela
    public static void Arrastando()
    {
        for (IntPtr h = IntPtr.Zero; (h = Nativo.FindWindowEx(IntPtr.Zero, h, XAML, null)) != IntPtr.Zero;)
        {
            if (tapadas.Contains(h) || !AVista(h) || !GetWindowRect(h, out var r)) continue;
            var b = Screen.FromHandle(h).Bounds; double k = GetDpiForWindow(h) / 96.0; if (k <= 0) k = 1; int w = r.R - r.L, a = r.B - r.T;
            if (w < 200 * k || a < 20 || a > 440 * k || r.T > b.Top + 160 * k || r.B > b.Bottom - 120 * k) continue; // a dela tem a largura da tela e uns 360 de altura; as de tela inteira (Alt+Tab, Win+Tab) não são ela
            if (anotados < 20) { anotados++; Dados.Log($"encaixe: escondi a barra do Windows [{r.L},{r.T},{r.R},{r.B}]"); }
            Tapar(h); if (tapadas.Contains(h)) barras.Add(h);
        }
    }
    public static async void Soltou() { if (barras.Count == 0) return; await Task.Delay(700); if (Encaixe.Andando) return; foreach (var h in barras.ToArray()) if (h != quadrinho) Destapar(h); barras.Clear(); }

    // ---------- Explorador aberto por outro programa: descobre a pasta, abre a nossa e fecha a dele.
    // O que a nossa não sabe mostrar (Painel de Controle, celular, rede, dentro de um ZIP) continua no do Windows.
    static readonly HashSet<IntPtr> vistas = new();
    static void Pasta(IntPtr h)
    {
        if (!pastas() || Environment.TickCount64 < livreAte || !vistas.Add(h)) return; if (vistas.Count > 200) vistas.RemoveWhere(x => !Nativo.IsWindow(x));
        Tapar(h); long ini = Environment.TickCount64;
        _ = Arquivos.Sta(() =>
        {
            string onde = null; dynamic win = null;
            try { onde = Ler(h, out win); } catch (Exception e) { Dados.Log("pastas (janela do Windows): " + e.Message); }
            if (onde == null) { tela.Post(_ => Destapar(h), null); return 0; }
            tela.Post(_ => { try { abrir(onde, null); } catch (Exception e) { Dados.Log("pastas (troca): " + e.Message); } }, null);
            if (anotados < 40) { anotados++; Dados.Log($"pastas: troquei a janela do Windows em {Environment.TickCount64 - ini} ms"); }
            // "mostrar na pasta": o Windows marca o arquivo um pouco depois de a janela abrir; a nossa já está à vista
            var marcados = new List<string>(); long fim = Environment.TickCount64 + 1800;
            try { while (marcados.Count == 0 && Environment.TickCount64 < fim && Nativo.IsWindow(h)) { dynamic itens = win.Document.SelectedItems(); int q = itens.Count; for (int i = 0; i < q && i < 200; i++) marcados.Add((string)itens.Item(i).Path); if (marcados.Count == 0) Thread.Sleep(80); } } catch (Exception e) { Dados.Log("pastas (marcados): " + e.Message); }
            if (anotados < 40) { anotados++; Dados.Log($"pastas: {marcados.Count} arquivo(s) marcado(s) em {Environment.TickCount64 - ini} ms"); }
            tela.Post(_ => { try { if (marcados.Count > 0) abrir(onde, marcados.Take(200).ToArray()); } catch { } tapadas.Remove(h); Nativo.PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); }, null);
            return 0;
        });
    }
    static string Ler(IntPtr h, out dynamic dela)
    {
        dela = null; dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!); long fim = Environment.TickCount64 + 3500;
        while (Environment.TickCount64 < fim && Nativo.IsWindow(h))
        {
            foreach (dynamic w in shell.Windows())
            {
                try
                {
                    if (w == null || (IntPtr)Convert.ToInt64(w.HWND) != h || (int)w.ReadyState != 4) continue; dynamic doc = w.Document; string p = doc.Folder.Self.Path;
                    string nosso = Nosso(p); if (nosso == null) { Dados.Log("pastas: deixei no Windows (" + (p.StartsWith("::") ? "lugar especial" : "não é pasta comum") + ")"); return null; }
                    dela = w; return nosso;
                }
                catch (Exception e) when (e is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { } // ainda abrindo
            }
            Thread.Sleep(40);
        }
        return null;
    }
    // "" = o Início do nosso
    static string Nosso(string p)
    {
        if (string.IsNullOrEmpty(p)) return null; string u = p.ToUpperInvariant();
        if (u is "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}" or "::{F874310E-B6B7-47DC-BC84-B9E6B38F5903}" or "::{679F85CB-0220-4080-B29B-5540CC05AAB6}") return "";
        if (u == "::{645FF040-5081-101B-9F08-00AA002F954E}") return "lixeira";
        return !p.StartsWith("::") && Directory.Exists(p) ? p : null;
    }
}
