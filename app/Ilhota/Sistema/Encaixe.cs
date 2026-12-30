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
    record Zona(Rectangle ret, double x, double y, double w, double h, int g);
    static readonly List<Zona> zonas = new();

    public static void Comecar(Gerente g)
    {
        gerente = g; proc = Chegou; gancho = SetWinEventHook(0x000A, 0x000B, IntPtr.Zero, proc, 0, 0, 0); // começou/acabou de mover
        relogio.Tick += (_, _) => Passo(); Janelas.MudouFrente += AcertarBeiras;
    }
    public static void Parar() { relogio.Stop(); Janelas.MudouFrente -= AcertarBeiras; BeirasNossas(false); if (gancho != IntPtr.Zero) UnhookWinEvent(gancho); gancho = IntPtr.Zero; }

    static void Chegou(IntPtr g, uint ev, IntPtr h, int obj, int filho, uint th, uint t)
    {
        if (obj != 0) return;
        if (ev == 0x000A)
        {
            if (!Tecla.PodeEncaixe) return;
            arrastando = h; tamanho = Tam(h); eraMax = Nativo.IsZoomed(h); mudouLugar = eraMax; GetWindowRect(h, out var r0); lugar = new Point(r0.L, r0.T); esticando = null; ParaDeSugerir(); relogio.Start();
        }
        else if (arrastando != IntPtr.Zero)
        {
            var alvo = arrastando; arrastando = IntPtr.Zero; relogio.Stop(); NoLugar.Soltou();
            if (esticando != null) { Acertar(alvo); esticando = null; return; }
            var z = onde != null ? Acha(Cursor.Position) : null; var tela = onde?.Area ?? Rectangle.Empty; var j = onde; var grupo = z == null ? null : zonas.Where(o => o.g == z.g && o != z).ToList();
            if (onde == null && borda != null) { z = borda; j = ondeBorda; tela = j.Area; grupo = Resto(z); }
            Borda(null, null, Point.Empty); Esconder(); if (mudouLugar) presas.Remove(alvo);
            if (z != null && (GetAsyncKeyState(0x1B) & 0x8000) == 0) { Por(alvo, z, tela); Sugerir(j, grupo, tela, alvo); }
        }
    }
    public static bool Andando => arrastando != IntPtr.Zero && mudouLugar; static int passos;
    static int anotados; static bool eraMax, mudouLugar; static Point lugar;
    [DllImport("user32.dll")] static extern bool GetClipCursor(out Nativo.RECT r); [DllImport("user32.dll")] static extern bool ClipCursor(IntPtr r);
    static Size Tam(IntPtr h) { GetWindowRect(h, out var r); return new Size(r.R - r.L, r.B - r.T); }

    static void Passo()
    {
        if (arrastando == IntPtr.Zero) { relogio.Stop(); return; }
        if (!Nativo.IsWindow(arrastando)) { arrastando = IntPtr.Zero; Borda(null, null, Point.Empty); Esconder(); return; }
        // esticar pela borda muda o tamanho; mover, só o lugar (a maximizada volta ao tamanho dela ao ser puxada)
        if (!mudouLugar) { GetWindowRect(arrastando, out var r); if (new Size(r.R - r.L, r.B - r.T) != tamanho) { if (Esticou(arrastando)) return; arrastando = IntPtr.Zero; relogio.Stop(); return; } if (esticando != null) { Esticou(arrastando); return; } if (r.L == lugar.X && r.T == lugar.Y) return; mudouLugar = true; }
        if (++passos % 3 == 0) NoLugar.Arrastando();
        var p = Cursor.Position; var j = gerente.Ilhas.FirstOrDefault(x => x.Retangulo.Contains(p)); if (j == null || !j.Pronta) { Borda(null, null, p); return; }
        double k = j.DeviceDpi / 96.0; var b = j.Retangulo;
        // ao arrastar, o Windows não deixa o mouse entrar no espaço reservado da ilha: as opções de cima e o alto da tela ficavam fora do alcance
        if (j.Area.Top > b.Top && GetClipCursor(out var preso) && preso.T == j.Area.Top) ClipCursor(IntPtr.Zero);
        bool perto = p.Y - b.Top < 90 * k && Math.Abs(p.X - (b.Left + b.Width / 2)) < 340 * k;
        if (onde == null) { if (perto) { Borda(null, null, p); Mostrar(j, false); } else Borda(j, NaBorda(j, p), p); return; }
        bool longe = j != onde || p.Y - b.Top > 260 * k || Math.Abs(p.X - (b.Left + b.Width / 2)) > 460 * k;
        if (longe) { Esconder(); return; }
        int i = Perto(p);
        if (i != sobre) { sobre = i; onde.JsDeFora("window.trocas && trocas.encaixeSobre(" + i + ")"); }
    }

    // ---------- nas beiras da tela: lado = metade, canto = um quarto, alto = tela inteira
    static Zona borda; static Janela ondeBorda; static Point quieto; static long desde;
    static Zona Z(double x, double y, double w, double h) => new(Rectangle.Empty, x, y, w, h, -1);
    static Zona NaBorda(Janela j, Point p)
    {
        long e = Nativo.GetWindowLongPtr(arrastando, -16).ToInt64(); if ((e & (0x40000 | 0x10000)) == 0) return null; // janela de tamanho fixo não se encaixa
        var b = j.Retangulo; double k = j.DeviceDpi / 96.0; int perto = (int)(10 * k);
        // entre dois monitores o mouse passa direto: ali só vale se ele parar um instante na beira
        if (Math.Abs(p.X - quieto.X) + Math.Abs(p.Y - quieto.Y) > 5 * k) { quieto = p; desde = Environment.TickCount64; } bool parou = Environment.TickCount64 - desde > 180;
        bool Tem(int x, int y) => Screen.AllScreens.Any(s => s.Bounds.Contains(x, y));
        bool Toca(int d, bool vizinho) => d <= 2 && !vizinho || vizinho && d <= perto && (parou || borda != null && ondeBorda == j);
        bool esq = Toca(p.X - b.Left, Tem(b.Left - 5, p.Y)), dir = Toca(b.Right - 1 - p.X, Tem(b.Right + 5, p.Y)), alto = Toca(p.Y - b.Top, Tem(p.X, b.Top - 5));
        if (!esq && !dir) return alto ? Z(0, 0, 1, 1) : null;
        double y = (p.Y - b.Top) / (double)b.Height, x = esq ? 0 : .5; return y < .16 ? Z(x, 0, .5, .5) : y > .84 ? Z(x, .5, .5, .5) : Z(x, 0, .5, 1);
    }
    static List<Zona> Resto(Zona z)
    {
        if (z.w > .99) return new(); double o = z.x < .1 ? .5 : 0; if (z.h > .99) return new() { Z(o, 0, .5, 1) };
        double v = z.y < .1 ? .5 : 0; return new() { Z(z.x, v, .5, .5), Z(o, z.y, .5, .5), Z(o, v, .5, .5) };
    }
    static void Borda(Janela j, Zona z, Point p)
    {
        if (z == null && borda == null || z != null && borda != null && ondeBorda == j && z.x == borda.x && z.y == borda.y && z.w == borda.w && z.h == borda.h) return;
        if (ondeBorda != null && (z == null || ondeBorda != j)) ondeBorda.JsDeFora("window.trocas && trocas.encaixeBorda(null)");
        borda = z; ondeBorda = z == null ? null : j; if (z == null) return;
        j.JsDeFora("window.trocas && trocas.encaixeBorda(" + JsonSerializer.Serialize(new[] { z.x, z.y, z.w, z.h }) + "," + Livre(j) + ")");
    }

    // O encaixe do próprio Windows nas beiras fica desligado só enquanto o nosso vale, e sem gravar nada: reiniciou, voltou.
    // Janelas de programas de administrador ficam com o do Windows, porque a Ilhota não consegue mover essas.
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Param(uint a, uint n, IntPtr v, uint f); 
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool h, uint id); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr p, uint a, out IntPtr t); [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr t, int c, out int v, int n, out int r);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    static bool? dele; static bool nosso;
    static bool Elevado(IntPtr p) { if (!OpenProcessToken(p, 8, out var t)) return true; bool r = GetTokenInformation(t, 20, out int e, 4, out _) && e != 0; CloseHandle(t); return r; }
    static bool DeAdministrador(IntPtr h)
    {
        if (h == IntPtr.Zero || Elevado(GetCurrentProcess())) return false; GetWindowThreadProcessId(h, out uint id); var p = OpenProcess(0x1000, false, id); if (p == IntPtr.Zero) return false; bool r = Elevado(p); CloseHandle(p); return r;
    }
    public static void BeirasNossas(bool sim) { nosso = sim; AcertarBeiras(); }
    static void AcertarBeiras()
    {
        try
        {
            bool windows = !nosso || DeAdministrador(Nativo.GetForegroundWindow()); if (dele == windows) return;
            if (dele == null && windows) { dele = true; return; } // nunca mexi: nada a devolver
            dele = windows; DevolverBeiras(windows);
        }
        catch (Exception e) { Dados.Log("encaixe: " + e.Message); }
    }
    // também é chamado pelo Guardião, se a Ilhota cair
    public static void DevolverBeiras(bool ligar = true)
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"); bool dono = !(k?.GetValue("DockMoving") is string s && s == "0"); // o que a pessoa escolheu no Windows
        Param(0x0091 /* SPI_SETDOCKMOVING */, ligar && dono ? 1u : 0u, IntPtr.Zero, 0);
    }

    static void Mostrar(Janela j, bool tecla) { if (anotados < 8) { anotados++; Dados.Log("encaixe: mostrando os desenhos em " + j.Monitor); } onde = j; sobre = -1; zonas.Clear(); j.JsDeFora("window.trocas && trocas.encaixe(true," + (tecla ? "true" : "false") + "," + Livre(j) + ")"); }
    static string Livre(Janela j) { var a = j.Area; var b = j.Bounds; return JsonSerializer.Serialize(new { x = a.X - b.X, y = a.Y - b.Y, w = a.Width, h = a.Height }); }
    static void Esconder() { if (onde == null) return; onde.JsDeFora("window.trocas && trocas.encaixe(false)"); onde = null; zonas.Clear(); sobre = -1; }
    // dentro da barra sempre há uma escolhida, a mais próxima do mouse; nos vãos ela não pisca nem se perde
    static int Perto(Point p)
    {
        if (zonas.Count == 0) return -1;
        if (onde != null && p.Y - onde.Retangulo.Top <= 2) { int c = zonas.FindIndex(z => z.w > .99 && z.h > .99); if (c >= 0) return c; } // encostou no alto da tela: maximizar, como no Windows
        var t = zonas.Select(z => z.ret).Aggregate(Rectangle.Union); int m = (int)(22 * (onde?.DeviceDpi ?? 96) / 96.0);
        if (!Rectangle.FromLTRB(t.Left - m, t.Top - 3 * m, t.Right + m, t.Bottom + m).Contains(p)) return -1;
        int melhor = -1; double d = double.MaxValue;
        for (int i = 0; i < zonas.Count; i++) { var r = zonas[i].ret; double x = Math.Max(0, Math.Max(r.Left - p.X, p.X - r.Right)), y = Math.Max(0, Math.Max(r.Top - p.Y, p.Y - r.Bottom)), q = x * x + y * y - (i == sobre ? 4 : 0); if (q < d) { d = q; melhor = i; } }
        return melhor;
    }
    static Zona Acha(Point p) { int i = Perto(p); return i >= 0 ? zonas[i] : null; }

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
            foreach (var z in l.EnumerateArray()) zonas.Add(new Zona(new Rectangle(o.X + z.GetProperty("px").GetInt32(), o.Y + z.GetProperty("py").GetInt32(), z.GetProperty("pw").GetInt32(), z.GetProperty("ph").GetInt32()), z.GetProperty("x").GetDouble(), z.GetProperty("y").GetDouble(), z.GetProperty("w").GetDouble(), z.GetProperty("h").GetDouble(), z.TryGetProperty("g", out var ge) ? ge.GetInt32() : 0));
            return;
        }
        // escolhido pelo teclado ou clique (Win+Z)
        var alvo = daTecla; daTecla = IntPtr.Zero; int i = m.TryGetProperty("i", out var ie) ? ie.GetInt32() : -1;
        var zona = i >= 0 && i < zonas.Count ? zonas[i] : null; var area = j.Area; var grupo = zona == null ? null : zonas.Where(o => o.g == zona.g && o != zona).ToList(); Esconder();
        if (alvo == IntPtr.Zero || !Nativo.IsWindow(alvo)) return;
        if (zona != null) Por(alvo, zona, area); Janelas.Focar(alvo); if (zona != null) Sugerir(j, grupo, area, alvo);
    }

    static int Vao() { try { using var d = JsonDocument.Parse(Dados.LerConfig()); if (d.RootElement.TryGetProperty("trocas", out var t) && t.TryGetProperty("vao", out var v)) return Math.Clamp(v.GetInt32(), 0, 40); } catch { } return 8; }
    static Rectangle Alvo(Zona z, Rectangle a, int v)
    {
        int x1 = a.Left + (int)Math.Round(a.Width * z.x) + (z.x < .01 ? v : v / 2), y1 = a.Top + (int)Math.Round(a.Height * z.y) + (z.y < .01 ? v : v / 2);
        return Rectangle.FromLTRB(x1, y1, a.Left + (int)Math.Round(a.Width * (z.x + z.w)) - (z.x + z.w > .99 ? v : v - v / 2), a.Top + (int)Math.Round(a.Height * (z.y + z.h)) - (z.y + z.h > .99 ? v : v - v / 2));
    }

    // ---------- janelas encaixadas lado a lado: esticar uma leva a beirada das vizinhas junto
    static readonly Dictionary<IntPtr, Rectangle> presas = new(); // o que se vê de cada uma, onde a Ilhota pôs
    sealed class Estica { public Rectangle antes; public List<(IntPtr h, Rectangle r, bool e, bool t, bool d, bool b)> vizinhas = new(); public Rectangle ultimo; }
    static Estica esticando;
    static bool Esticou(IntPtr h)
    {
        if (!presas.TryGetValue(h, out var antes)) return false; int v = Vao(), f = v + 10;
        if (esticando == null)
        {
            esticando = new Estica { antes = antes, ultimo = antes };
            foreach (var (o, r) in presas.ToList())
            {
                if (o == h) continue; if (!Nativo.IsWindow(o) || Nativo.IsIconic(o) || Nativo.IsZoomed(o) || !Junto(Captura.Visivel(o), r, 14)) { presas.Remove(o); continue; }
                bool lado = r.Top < antes.Bottom + f && r.Bottom > antes.Top - f, pilha = r.Left < antes.Right + f && r.Right > antes.Left - f; // encosta mesmo, não só na mesma linha
                if (!lado && !pilha) continue;
                // cada beirada da vizinha que está na mesma linha de uma beirada desta
                bool e = Math.Abs(r.Left - antes.Right) <= f || Math.Abs(r.Left - antes.Left) <= 6, d = Math.Abs(r.Right - antes.Left) <= f || Math.Abs(r.Right - antes.Right) <= 6;
                bool t = Math.Abs(r.Top - antes.Bottom) <= f || Math.Abs(r.Top - antes.Top) <= 6, b = Math.Abs(r.Bottom - antes.Top) <= f || Math.Abs(r.Bottom - antes.Bottom) <= 6;
                esticando.vizinhas.Add((o, r, e, t, d, b));
            }
        }
        var agora = Captura.Visivel(h); if (agora.IsEmpty || agora == esticando.ultimo) return true; esticando.ultimo = agora; var a = esticando.antes;
        int dE = agora.Left - a.Left, dT = agora.Top - a.Top, dD = agora.Right - a.Right, dB = agora.Bottom - a.Bottom;
        foreach (var n in esticando.vizinhas)
        {
            var r = n.r; int x1 = r.Left, y1 = r.Top, x2 = r.Right, y2 = r.Bottom;
            if (n.e) x1 += Math.Abs(r.Left - a.Right) <= f ? dD : dE; if (n.d) x2 += Math.Abs(r.Right - a.Left) <= f ? dE : dD;
            if (n.t) y1 += Math.Abs(r.Top - a.Bottom) <= f ? dB : dT; if (n.b) y2 += Math.Abs(r.Bottom - a.Top) <= f ? dT : dB;
            var novo = Rectangle.FromLTRB(x1, y1, Math.Max(x1 + 160, x2), Math.Max(y1 + 120, y2)); if (novo != Captura.Visivel(n.h)) Mover(n.h, novo, 0x4000);
        }
        return true;
    }
    static bool Junto(Rectangle a, Rectangle b, int f) => Math.Abs(a.Left - b.Left) <= f && Math.Abs(a.Top - b.Top) <= f && Math.Abs(a.Right - b.Right) <= f && Math.Abs(a.Bottom - b.Bottom) <= f;
    static async void Acertar(IntPtr h) { var l = esticando.vizinhas.Select(x => x.h).Append(h).ToList(); await Task.Delay(120); foreach (var o in l) if (Nativo.IsWindow(o)) { var r = Captura.Visivel(o); if (!r.IsEmpty) presas[o] = r; } }

    // ---------- completar: escolher outra janela para cada espaço que sobrou no desenho (ou deixar vazio)
    static List<Zona> faltam; static Rectangle areaDela; static Janela ondeSugere; static IntPtr dona;
    static bool Sugere() { try { using var d = JsonDocument.Parse(Dados.LerConfig()); return !(d.RootElement.TryGetProperty("trocas", out var t) && t.TryGetProperty("completar", out var v) && v.ValueKind == JsonValueKind.False); } catch { return true; } }
    static async void Sugerir(Janela j, List<Zona> grupo, Rectangle a, IntPtr h)
    {
        if (j == null || grupo == null || grupo.Count == 0 || !Sugere()) return; await Task.Delay(180);
        if (arrastando != IntPtr.Zero || !Nativo.IsWindow(h)) return; faltam = grupo; areaDela = a; ondeSugere = j; dona = h; Proxima();
    }
    static void Proxima()
    {
        try
        {
            int v = Vao();
            while (faltam != null && faltam.Count > 0)
            {
                var z = faltam[0]; var r = Cabe(Alvo(z, areaDela, v), IntPtr.Zero, areaDela, v); if (r.Width < 160 || r.Height < 120) { faltam.RemoveAt(0); continue; }
                if (presas.Keys.ToList().Any(p => p != dona && NoLugarDela(p, areaDela) && Rectangle.Intersect(Captura.Visivel(p), r) is var c && (long)c.Width * c.Height > (long)r.Width * r.Height / 2)) { faltam.RemoveAt(0); continue; } // já tem alguém ali
                var l = gerente.JanelasParaEncaixe().Where(x => (IntPtr)x.Id != dona && (!NoLugarDela((IntPtr)x.Id, areaDela) || Tapada((IntPtr)x.Id))).Take(24).ToList();
                if (l.Count == 0) break; var o = ondeSugere.Bounds.Location;
                ondeSugere.JsDeFora("window.trocas && trocas.completar(" + JsonSerializer.Serialize(new { ret = new { x = r.X - o.X, y = r.Y - o.Y, w = r.Width, h = r.Height }, itens = l.Select(x => new { id = x.Id.ToString(), titulo = x.Titulo, min = x.Minimizada, foto = x.Minimizada ? Retratos.De((IntPtr)x.Id) : "", icone = Gerente.IconeDaJanela(x) }) }) + ")");
                return;
            }
        }
        catch (Exception e) { Dados.Log("encaixe (completar): " + e.Message); }
        ParaDeSugerir();
    }
    static void ParaDeSugerir() { if (faltam == null) return; faltam = null; ondeSugere?.JsDeFora("window.trocas && trocas.completar(null)"); ondeSugere = null; }
    public static void Completou(Janela j, IntPtr h)
    {
        if (faltam == null || faltam.Count == 0 || j != ondeSugere) return; var z = faltam[0]; faltam.RemoveAt(0);
        if (h == IntPtr.Zero || !Nativo.IsWindow(h)) { faltam = null; ondeSugere = null; if (Nativo.IsWindow(dona) && j.EhNosso(Nativo.GetForegroundWindow())) Janelas.Focar(dona); return; } // deixar vazio
        Por(h, z, areaDela); Janelas.Focar(h); dona = h; Depois(); async void Depois() { await Task.Delay(200); if (faltam != null) Proxima(); }
    }
    static void Mover(IntPtr h, Rectangle q, uint mais)
    {
        GetWindowRect(h, out var r); var vis = Captura.Visivel(h); int e = 0, t = 0, d = 0, b = 0;
        if (!vis.IsEmpty) { e = vis.Left - r.L; t = vis.Top - r.T; d = r.R - vis.Right; b = r.B - vis.Bottom; } if (Math.Abs(e) > 40 || Math.Abs(d) > 40 || Math.Abs(b) > 40 || Math.Abs(t) > 40) e = t = d = b = 0;
        Nativo.SetWindowPos(h, IntPtr.Zero, q.X - e, q.Y - t, q.Width + e + d, q.Height + t + b, 0x0004 | 0x0010 | mais);
    }

    [StructLayout(LayoutKind.Sequential)] struct LUGAR { public int tam, f, mostra; public Point min, max; public Nativo.RECT normal; }
    // largura dividida pela altura, também com a janela minimizada (0 = não deu para saber)
    public static double Forma(IntPtr h)
    {
        try
        {
            var v = Captura.Visivel(h); double a = v.Width, b = v.Height;
            if (Nativo.IsIconic(h))
            {
                var l = new LUGAR { tam = Marshal.SizeOf<LUGAR>() }; if (!GetWindowPlacement(h, ref l)) return 0;
                a = l.normal.R - l.normal.L; b = l.normal.B - l.normal.T;
                if ((l.f & 2) != 0) { var t = Screen.FromHandle(h).WorkingArea; a = t.Width; b = t.Height; } // volta maximizada
            }
            return a > 0 && b > 0 ? Math.Round(a / b, 3) : 0;
        }
        catch { return 0; }
    }
    [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref LUGAR l); [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h, ref LUGAR l);
    // há programas que guardam eles mesmos o lugar de antes: quando a janela volta, confere e desce se o título ficou atrás da ilha
    static readonly HashSet<IntPtr> voltam = new();
    static async void Vigiar(int v)
    {
        while (voltam.Count > 0)
        {
            await Task.Delay(250);
            foreach (var h in voltam.ToList())
            {
                if (!Nativo.IsWindow(h)) { voltam.Remove(h); continue; } if (Nativo.IsZoomed(h) || Nativo.IsIconic(h) || arrastando == h) continue; voltam.Remove(h);
                var q = Captura.Visivel(h); var t = System.Windows.Forms.Screen.FromHandle(h).WorkingArea; if (!q.IsEmpty && q.Top < t.Top) Mover(h, new Rectangle(q.X, t.Top + v, q.Width, q.Height), 0);
            }
        }
    }
    static void TituloAVista(IntPtr h, int v)
    {
        var l = new LUGAR { tam = Marshal.SizeOf<LUGAR>() }; if (!Nativo.IsZoomed(h) || !GetWindowPlacement(h, ref l) || l.normal.T >= 0) return; // contado a partir da área livre
        int d = v - l.normal.T; l.normal.T += d; l.normal.B += d; SetWindowPlacement(h, ref l);
    }
    // ficou atrás da que acabou de ser encaixada: pode ir para o espaço vazio
    static bool Tapada(IntPtr h) { var r = Captura.Visivel(h); var c = Rectangle.Intersect(r, Captura.Visivel(dona)); return (long)c.Width * c.Height > (long)r.Width * r.Height / 2; }
    // a janela ainda está onde a Ilhota pôs, neste monitor?
    static bool NoLugarDela(IntPtr h, Rectangle a) => presas.TryGetValue(h, out var r) && a.IntersectsWith(r) && Nativo.IsWindow(h) && !Nativo.IsIconic(h) && !Nativo.IsZoomed(h) && Junto(Captura.Visivel(h), r, 24);
    // tira do lugar pedido o que uma vizinha maior que a parte dela já ocupa
    static Rectangle Cabe(Rectangle r, IntPtr h, Rectangle a, int v)
    {
        foreach (var o in presas.Keys.ToList())
        {
            if (o == h || !NoLugarDela(o, a)) continue; var b = Captura.Visivel(o); var c = Rectangle.Intersect(b, r); if (c.IsEmpty || (long)c.Width * c.Height > (long)r.Width * r.Height / 2) continue;
            if (c.Width <= c.Height) r = b.Left <= r.Left ? Rectangle.FromLTRB(b.Right + v, r.Top, r.Right, r.Bottom) : Rectangle.FromLTRB(r.Left, r.Top, b.Left - v, r.Bottom);
            else r = b.Top <= r.Top ? Rectangle.FromLTRB(r.Left, b.Bottom + v, r.Right, r.Bottom) : Rectangle.FromLTRB(r.Left, r.Top, r.Right, b.Top - v);
        }
        return r;
    }
    // Há programas que não encolhem até a parte deles. Aí a janela cresce para dentro da tela, nunca para fora, e a vizinha cede.
    static void Ajeitar(IntPtr h, Rectangle alvo, Rectangle a, int v)
    {
        var f = Captura.Visivel(h); if (f.IsEmpty) return; bool larga = f.Width > alvo.Width + 2, alta = f.Height > alvo.Height + 2; if (!larga && !alta) { presas[h] = f; return; }
        int Beira(int de, int ate, int tam, int ini, int fim) => tam >= fim - ini - 2 * v ? ini + v : Math.Clamp(ate >= fim - v - 1 && de > ini + v + 1 ? ate - tam : de <= ini + v + 1 ? de : (de + ate - tam) / 2, ini + v, fim - v - tam);
        int x = larga ? Beira(alvo.Left, alvo.Right, f.Width, a.Left, a.Right) : alvo.Left, y = alta ? Beira(alvo.Top, alvo.Bottom, f.Height, a.Top, a.Bottom) : alvo.Top;
        if (Math.Abs(f.Left - x) > 1 || Math.Abs(f.Top - y) > 1) { Mover(h, new Rectangle(x, y, f.Width, f.Height), 0); f = Captura.Visivel(h); }
        presas[h] = f; if (avisei.Add(h)) Dados.Log($"encaixe: uma janela não encolhe até {alvo.Width}x{alvo.Height}, ficou {f.Width}x{f.Height}");
        foreach (var o in presas.Keys.ToList())
        {
            if (o == h || !NoLugarDela(o, a)) continue; var b = Captura.Visivel(o); var c = Rectangle.Intersect(b, f); if (c.IsEmpty) continue; var n = b;
            if (c.Width <= c.Height) n = b.Left < f.Left ? Rectangle.FromLTRB(b.Left, b.Top, f.Left - v, b.Bottom) : Rectangle.FromLTRB(f.Right + v, b.Top, b.Right, b.Bottom);
            else n = b.Top < f.Top ? Rectangle.FromLTRB(b.Left, b.Top, b.Right, f.Top - v) : Rectangle.FromLTRB(b.Left, f.Bottom + v, b.Right, b.Bottom);
            if (n.Width < 120 || n.Height < 80) continue; Mover(o, n, 0); var m = Captura.Visivel(o);
            // ela também não encolheu tudo: fica encostada no lado dela, dentro da tela
            if (m.Width > n.Width + 2 && n.Left > b.Left) Mover(o, new Rectangle(n.Right - m.Width, n.Top, m.Width, n.Height), 0); if (m.Height > n.Height + 2 && n.Top > b.Top) Mover(o, new Rectangle(n.Left, n.Bottom - m.Height, n.Width, m.Height), 0);
            presas[o] = Captura.Visivel(o);
        }
    }
    static readonly HashSet<IntPtr> avisei = new();

    static void Por(IntPtr h, Zona z, Rectangle a)
    {
        try
        {
            if (a.IsEmpty) return;
            int v = Vao(); bool cheia = z.w > .99 && z.h > .99;
            // ao voltar da tela cheia, a janela reaparece onde estava: sem isto, o título ficava escondido atrás da ilha
            if (cheia) { presas.Remove(h); Nativo.ShowWindow(h, 3); _ = Volta(); async Task Volta() { foreach (int ms in new[] { 60, 300 }) { await Task.Delay(ms); TituloAVista(h, v); } } if (voltam.Add(h) && voltam.Count == 1) Vigiar(v); return; }
            if (Nativo.IsZoomed(h) || Nativo.IsIconic(h)) Nativo.ShowWindow(h, 9);
            // duas vezes: ao trocar de monitor com escala diferente, a borda invisível muda de tamanho
            var alvo = Cabe(Alvo(z, a, v), h, a, v); for (int i = 0; i < 2; i++) Mover(h, alvo, 0);
            if (presas.Count > 40) foreach (var x in presas.Keys.Where(x => !Nativo.IsWindow(x)).ToList()) presas.Remove(x);
            var ficou = Captura.Visivel(h); presas[h] = ficou.IsEmpty ? alvo : ficou; Ajeitar(h, alvo, a, v);
            _ = Depois(); async Task Depois() { foreach (int ms in new[] { 150, 450 }) { await Task.Delay(ms); if (arrastando != IntPtr.Zero || !Nativo.IsWindow(h) || Nativo.IsIconic(h) || Nativo.IsZoomed(h) || !presas.ContainsKey(h)) return; Ajeitar(h, alvo, a, v); } } // há programas que só acertam o tamanho um instante depois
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
