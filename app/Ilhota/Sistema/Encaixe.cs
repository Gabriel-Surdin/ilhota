// Encaixe: arrastando uma janela para perto da ilha (ou com Win+Z), aparecem os desenhos de tela; soltar num pedaço
// põe a janela ali. A página desenha e diz onde ficou cada pedaço; quem confere o mouse e move a janela é aqui.
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Ilhota.Sistema;

static class Encaixe
{
    delegate void Aviso(IntPtr g, uint ev, IntPtr h, int obj, int filho, uint th, uint t);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint de, uint ate, IntPtr mod, Aviso f, uint pid, uint th, uint op);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr g);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Nativo.RECT r);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint f, uint ms, out IntPtr r);

    static Gerente gerente; static IntPtr gancho; static Aviso proc;
    static readonly System.Windows.Forms.Timer relogio = new() { Interval = 25 };
    static IntPtr arrastando, daTecla; static Size tamanho; static Janela onde; static int sobre = -1;
    record Zona(Rectangle ret, double x, double y, double w, double h);
    static readonly List<Zona> zonas = new();

    public static void Comecar(Gerente g)
    {
        gerente = g; proc = Chegou; gancho = SetWinEventHook(0x000A, 0x000B, IntPtr.Zero, proc, 0, 0, 0); // começou/acabou de mover
        relogio.Tick += (_, _) => Passo();
    }
    public static void Parar() { relogio.Stop(); if (gancho != IntPtr.Zero) UnhookWinEvent(gancho); gancho = IntPtr.Zero; }

    static void Chegou(IntPtr g, uint ev, IntPtr h, int obj, int filho, uint th, uint t)
    {
        if (obj != 0) return;
        if (ev == 0x000A)
        {
            if (!Tecla.PodeEncaixe) return;
            arrastando = h; tamanho = Tam(h); eraMax = Nativo.IsZoomed(h); mudouLugar = eraMax; GetWindowRect(h, out var r0); lugar = new Point(r0.L, r0.T); relogio.Start();
        }
        else if (arrastando != IntPtr.Zero)
        {
            var alvo = arrastando; arrastando = IntPtr.Zero; relogio.Stop(); NoLugar.Soltou();
            var z = onde != null ? Acha(Cursor.Position) : null; var tela = onde?.Area ?? Rectangle.Empty;
            Esconder();
            if (z != null && (GetAsyncKeyState(0x1B) & 0x8000) == 0) Por(alvo, z, tela);
        }
    }
    public static bool Andando => arrastando != IntPtr.Zero && mudouLugar; static int passos;
    static int anotados; static bool eraMax, mudouLugar; static Point lugar;
    static Size Tam(IntPtr h) { GetWindowRect(h, out var r); return new Size(r.R - r.L, r.B - r.T); }

    static void Passo()
    {
        if (arrastando == IntPtr.Zero) { relogio.Stop(); return; }
        if (!Nativo.IsWindow(arrastando)) { arrastando = IntPtr.Zero; Esconder(); return; }
        // esticar pela borda muda o tamanho; mover, só o lugar (a maximizada volta ao tamanho dela ao ser puxada)
        if (!mudouLugar) { GetWindowRect(arrastando, out var r); if (new Size(r.R - r.L, r.B - r.T) != tamanho) { arrastando = IntPtr.Zero; relogio.Stop(); return; } if (r.L == lugar.X && r.T == lugar.Y) return; mudouLugar = true; }
        if (++passos % 3 == 0) NoLugar.Arrastando();
        var p = Cursor.Position; var j = gerente.Ilhas.FirstOrDefault(x => x.Retangulo.Contains(p)); if (j == null || !j.Pronta) return;
        double k = j.DeviceDpi / 96.0; var b = j.Retangulo;
        bool perto = p.Y - b.Top < 90 * k && Math.Abs(p.X - (b.Left + b.Width / 2)) < 340 * k;
        if (onde == null) { if (perto) Mostrar(j, false); return; }
        bool longe = j != onde || p.Y - b.Top > 260 * k || Math.Abs(p.X - (b.Left + b.Width / 2)) > 460 * k;
        if (longe) { Esconder(); return; }
        int i = zonas.FindIndex(z => z.ret.Contains(p));
        if (i != sobre) { sobre = i; onde.JsDeFora("window.trocas && trocas.encaixeSobre(" + i + ")"); }
    }

    static void Mostrar(Janela j, bool tecla) { if (anotados < 8) { anotados++; Dados.Log("encaixe: mostrando os desenhos em " + j.Monitor); } onde = j; sobre = -1; zonas.Clear(); j.JsDeFora("window.trocas && trocas.encaixe(true," + (tecla ? "true" : "false") + "," + Livre(j) + ")"); }
    static string Livre(Janela j) { var a = j.Area; var b = j.Bounds; return JsonSerializer.Serialize(new { x = a.X - b.X, y = a.Y - b.Y, w = a.Width, h = a.Height }); }
    static void Esconder() { if (onde == null) return; onde.JsDeFora("window.trocas && trocas.encaixe(false)"); onde = null; zonas.Clear(); sobre = -1; }
    static Zona Acha(Point p) => zonas.FirstOrDefault(z => z.ret.Contains(p));

    // Win+Z: para a janela da frente
    public static void PeloTeclado()
    {
        var f = gerente.DeFora(); var j = gerente.Ilhas.FirstOrDefault(x => x.Retangulo.Contains(Centro(f))) ?? gerente.Ilhas.FirstOrDefault();
        if (j == null || !j.Pronta || j.EhNosso(f) || !Serve(f)) return;
        daTecla = f; Mostrar(j, true); j.TomarFoco();
    }
    static Point Centro(IntPtr h) { GetWindowRect(h, out var r); return new Point((r.L + r.R) / 2, (r.T + r.B) / 2); }
    static bool Serve(IntPtr h) => h != IntPtr.Zero && Nativo.IsWindowVisible(h) && (Nativo.GetWindowLongPtr(h, -16).ToInt64() & 0x40000) != 0; // dá para mudar o tamanho

    public static void Mensagem(Janela j, JsonElement m)
    {
        if (m.TryGetProperty("zonas", out var l))
        {
            if (j != onde) return; zonas.Clear(); var o = j.Bounds.Location;
            foreach (var z in l.EnumerateArray()) zonas.Add(new Zona(new Rectangle(o.X + z.GetProperty("px").GetInt32(), o.Y + z.GetProperty("py").GetInt32(), z.GetProperty("pw").GetInt32(), z.GetProperty("ph").GetInt32()), z.GetProperty("x").GetDouble(), z.GetProperty("y").GetDouble(), z.GetProperty("w").GetDouble(), z.GetProperty("h").GetDouble()));
            return;
        }
        // escolhido pelo teclado ou clique (Win+Z)
        var alvo = daTecla; daTecla = IntPtr.Zero; int i = m.TryGetProperty("i", out var ie) ? ie.GetInt32() : -1;
        var zona = i >= 0 && i < zonas.Count ? zonas[i] : null; var area = j.Area; Esconder();
        if (alvo == IntPtr.Zero || !Nativo.IsWindow(alvo)) return;
        if (zona != null) Por(alvo, zona, area); Janelas.Focar(alvo);
    }

    static int Vao() { try { using var d = JsonDocument.Parse(Dados.LerConfig()); if (d.RootElement.TryGetProperty("trocas", out var t) && t.TryGetProperty("vao", out var v)) return Math.Clamp(v.GetInt32(), 0, 40); } catch { } return 8; }
    static void Por(IntPtr h, Zona z, Rectangle a)
    {
        try
        {
            if (a.IsEmpty) return;
            int v = Vao(); bool cheia = z.w > .99 && z.h > .99;
            // metade do espaço de cada lado: entre duas janelas e na beirada fica igual
            int x1 = a.Left + (int)Math.Round(a.Width * z.x) + (z.x < .01 ? v : v / 2), y1 = a.Top + (int)Math.Round(a.Height * z.y) + (z.y < .01 ? v : v / 2);
            int x2 = a.Left + (int)Math.Round(a.Width * (z.x + z.w)) - (z.x + z.w > .99 ? v : v - v / 2), y2 = a.Top + (int)Math.Round(a.Height * (z.y + z.h)) - (z.y + z.h > .99 ? v : v - v / 2);
            if (cheia) { Nativo.ShowWindow(h, 3); return; }
            if (Nativo.IsZoomed(h) || Nativo.IsIconic(h)) Nativo.ShowWindow(h, 9);
            // duas vezes: ao trocar de monitor com escala diferente, a borda invisível muda de tamanho
            for (int i = 0; i < 2; i++)
            {
                GetWindowRect(h, out var r); var vis = Captura.Visivel(h);
                int e = 0, t = 0, d = 0, b = 0; if (!vis.IsEmpty) { e = vis.Left - r.L; t = vis.Top - r.T; d = r.R - vis.Right; b = r.B - vis.Bottom; }
                if (Math.Abs(e) > 40 || Math.Abs(d) > 40 || Math.Abs(b) > 40 || Math.Abs(t) > 40) e = t = d = b = 0;
                Nativo.SetWindowPos(h, IntPtr.Zero, x1 - e, y1 - t, x2 - x1 + e + d, y2 - y1 + t + b, 0x0004 | 0x0010);
            }
        }
        catch (Exception e) { Dados.Log("encaixe: " + e.Message); }
    }

    // O Windows 11 também mostra os desenhos dele ao arrastar para cima: com o nosso ligado, o dele fica guardado (e volta depois)
    const string CHAVE = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    public static void BarraDoWindows(bool mostrar)
    {
        try
        {
            if (Environment.OSVersion.Version.Build < 22000) return;
            string guarda = Path.Combine(Dados.Pasta, "encaixe-windows.txt");
            using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(CHAVE);
            if (!mostrar)
            {
                if (!File.Exists(guarda)) File.WriteAllText(guarda, k.GetValue("EnableSnapBar") is int v ? v.ToString() : "nada");
                k.SetValue("EnableSnapBar", 0, Microsoft.Win32.RegistryValueKind.DWord);
            }
            else if (File.Exists(guarda))
            {
                if (int.TryParse(File.ReadAllText(guarda), out int v)) k.SetValue("EnableSnapBar", v, Microsoft.Win32.RegistryValueKind.DWord); else k.DeleteValue("EnableSnapBar", false);
                File.Delete(guarda);
            }
            // sem este aviso, o Windows só lê a escolha na próxima vez que a pessoa entrar
            Task.Run(() => { foreach (var s in new[] { "TraySettings", "EnableSnapBar" }) SendMessageTimeout((IntPtr)0xFFFF, 0x1A, IntPtr.Zero, s, 2, 150, out _); });
        }
        catch (Exception e) { Dados.Log("encaixe (Windows): " + e.Message); }
    }
}
