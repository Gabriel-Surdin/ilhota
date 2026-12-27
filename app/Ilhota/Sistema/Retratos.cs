// Alt+Tab com janela minimizada: o Windows não entrega a imagem viva dela, então a Ilhota guarda a última.
// A foto é tirada enquanto a janela está à vista, fica pequena, só na memória, e some quando a janela fecha.
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Ilhota.Sistema;

static class Retratos
{
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Nativo.RECT r);

    const int MAX = 24, LADO = 960;
    static readonly Dictionary<IntPtr, (string foto, long em)> fotos = new();
    static int ocupado; static long medidos; static double custo;
    static System.Windows.Forms.Timer logo, sempre; static IntPtr frente;
    static Func<IntPtr, bool> pode = _ => false;

    public static void Comecar(Func<IntPtr, bool> podeTirar)
    {
        pode = podeTirar;
        logo = new() { Interval = 700 }; logo.Tick += (_, _) => { logo.Stop(); Tirar(Nativo.GetForegroundWindow()); if (logo.Interval == 700) { logo.Interval = 3000; logo.Start(); } }; // de novo aos 3 s: a primeira pode pegar a tela de abertura do app
        sempre = new() { Interval = 15000 }; sempre.Tick += (_, _) => { Limpar(); Tirar(Nativo.GetForegroundWindow()); }; sempre.Start();
    }
    public static void Parar() { logo?.Stop(); sempre?.Stop(); pode = _ => false; lock (fotos) fotos.Clear(); }

    // a janela da frente mudou: a que saiu ainda está à vista (foto fresca), a que entrou espera acabar de desenhar
    public static void MudouFrente(IntPtr h) { var antes = frente; frente = h; if (logo == null) return; if (antes != h) Tirar(antes); logo.Stop(); logo.Interval = 700; logo.Start(); }
    // a própria Ilhota vai minimizar: dá tempo de guardar como está agora
    public static void AntesDeMinimizar(IntPtr h) => Tirar(h)?.Wait(150);
    public static string De(IntPtr h) { lock (fotos) return fotos.TryGetValue(h, out var f) ? f.foto : ""; }

    static void Limpar()
    {
        lock (fotos)
        {
            foreach (var h in fotos.Keys.Where(h => !Nativo.IsWindow(h)).ToList()) fotos.Remove(h);
            foreach (var h in fotos.OrderBy(x => x.Value.em).Take(Math.Max(0, fotos.Count - MAX)).Select(x => x.Key).ToList()) fotos.Remove(h);
        }
    }
    static Task Tirar(IntPtr h)
    {
        if (h == IntPtr.Zero || !pode(h) || !Nativo.IsWindow(h) || !Nativo.IsWindowVisible(h) || Nativo.IsIconic(h) || IsHungAppWindow(h)) return null;
        if (Interlocked.CompareExchange(ref ocupado, 1, 0) != 0) return null; // uma por vez: app travado não faz fila
        return Task.Run(() =>
        {
            try
            {
                var t = System.Diagnostics.Stopwatch.StartNew(); string f = Foto(h);
                if (f != "" && !Nativo.IsIconic(h)) lock (fotos) fotos[h] = (f, Environment.TickCount64);
                custo += t.Elapsed.TotalMilliseconds; if (++medidos is 5 or 200) Dados.Log($"alt+tab: última imagem das janelas, {custo / medidos:0} ms cada");
            }
            catch (Exception e) { if (medidos++ < 3) Dados.Log("última imagem: " + e.Message); }
            finally { Volatile.Write(ref ocupado, 0); }
        });
    }
    static string Foto(IntPtr h)
    {
        if (!GetWindowRect(h, out var r)) return ""; int w = r.R - r.L, a = r.B - r.T; if (w < 120 || a < 80 || w > 8000 || a > 8000) return "";
        var v = Rectangle.Intersect(Captura.Visivel(h), Rectangle.FromLTRB(r.L, r.T, r.R, r.B)); if (v.Width < 100 || v.Height < 60) return "";
        // maximizada: a sobra que passa da borda do monitor não aparece
        if (Nativo.IsZoomed(h)) v = Rectangle.Intersect(v, Screen.FromHandle(h).Bounds);
        using var b = new Bitmap(w, a, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); bool deu; try { deu = PrintWindow(h, dc, 2); } finally { g.ReleaseHdc(dc); } if (!deu) return ""; }
        v.Offset(-r.L, -r.T);
        double k = Math.Min(1, (double)LADO / Math.Max(v.Width, v.Height));
        using var p = new Bitmap(Math.Max(1, (int)(v.Width * k)), Math.Max(1, (int)(v.Height * k)), PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(p)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(b, new Rectangle(Point.Empty, p.Size), v, GraphicsUnit.Pixel); }
        // toda de uma cor só: o app não deixa fotografar (banco, vídeo protegido) ou ainda não desenhou
        var cor = p.GetPixel(p.Width / 2, p.Height / 2); bool igual = true;
        for (int i = 1; i < 16 && igual; i++) for (int j = 1; j < 16 && igual; j++) igual = p.GetPixel(p.Width * i / 16, p.Height * j / 16) == cor;
        if (igual && p.GetPixel(p.Width / 2, 6) == cor && p.GetPixel(12, 8) == cor) return "";
        using var ms = new MemoryStream(); using var q = new EncoderParameters(1); q.Param[0] = new EncoderParameter(Encoder.Quality, 72L);
        p.Save(ms, ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid), q);
        return "data:image/jpeg;base64," + Convert.ToBase64String(ms.GetBuffer(), 0, (int)ms.Length);
    }
}
