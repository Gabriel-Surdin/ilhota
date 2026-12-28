// A faixa do papel de parede borrada na intensidade escolhida. O desfoque pronto do Windows já vem num ponto fixo,
// então aqui a Ilhota pega a própria imagem do papel de parede, borra só o pedaço que aparece e põe atrás dos programas.
// Papel de parede animado (ou qualquer um que não bata com o que está na tela): quem chama volta para o do Windows.
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Ilhota;

[ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDesktopWallpaper
{
    void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string arquivo);
    [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] out string arquivo);
    [PreserveSig] int GetMonitorDevicePathAt(uint i, [MarshalAs(UnmanagedType.LPWStr)] out string id);
    [PreserveSig] int GetMonitorDevicePathCount(out uint n);
    [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string id, out Nativo.RECT r);
    void SetBackgroundColor(uint cor);
    [PreserveSig] int GetBackgroundColor(out uint cor);
    void SetPosition(int p);
    [PreserveSig] int GetPosition(out int p);
}

sealed class PapelBorrado : NativeWindow, IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Formato; }
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref PT p, ref PT tam, IntPtr src, ref PT ps, int chave, ref BLEND b, int f);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);

    // ---------- qual é o papel de parede de cada monitor (perguntado de vez em quando, fora da linha da interface)
    sealed record Papel(string Arquivo, int Posicao, uint Cor, string Chave);
    static readonly Dictionary<Rectangle, Papel> papeis = new(); static long lidoEm; static int lendo;
    static void Ler()
    {
        if (Environment.TickCount64 - lidoEm < 2500 && lidoEm != 0 || Interlocked.Exchange(ref lendo, 1) == 1) return;
        Task.Run(() =>
        {
            object o = null;
            try
            {
                o = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD"))!); var w = (IDesktopWallpaper)o; var novos = new Dictionary<Rectangle, Papel>();
                w.GetPosition(out int pos); w.GetBackgroundColor(out uint cor); w.GetMonitorDevicePathCount(out uint n);
                for (uint i = 0; i < n; i++)
                {
                    if (w.GetMonitorDevicePathAt(i, out var id) != 0 || w.GetMonitorRECT(id, out var r) != 0) continue;
                    w.GetWallpaper(id, out var a); a ??= ""; if (a != "" && !File.Exists(a)) { a = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes\TranscodedWallpaper"); if (!File.Exists(a)) a = ""; }
                    novos[Rectangle.FromLTRB(r.L, r.T, r.R, r.B)] = new Papel(a, pos, cor, a + "|" + pos + "|" + cor + "|" + (a == "" ? 0 : File.GetLastWriteTimeUtc(a).Ticks));
                }
                lock (papeis) { papeis.Clear(); foreach (var (k, v) in novos) papeis[k] = v; }
            }
            catch (Exception e) { if (lidoEm == 0) Dados.Log("papel de parede: " + e.Message); }
            finally { if (o != null) Marshal.ReleaseComObject(o); lidoEm = Environment.TickCount64; Interlocked.Exchange(ref lendo, 0); }
        });
    }

    // ---------- a faixa
    Bitmap nitida; int sobra; string chave = ""; Rectangle feita; Rectangle posta; int forca = -1; bool visivel, preparando, fora; long esperaAte; int errou;
    // falso = este papel de parede não dá para copiar (animado): use o desfoque do Windows
    public bool Serve => !fora;

    public PapelBorrado()
    {
        CreateHandle(new CreateParams { Caption = "", Style = unchecked((int)0x80000000), ExStyle = 0x80 | 0x08000000 | 0x20 | 0x80000, Width = 1, Height = 1 });
        int um = 1; try { Nativo.DwmSetWindowAttribute(Handle, 33, ref um, 4); } catch { }
    }

    public void Mostrar(Rectangle r, Rectangle monitor, int v)
    {
        Ler(); Papel p; lock (papeis) if (!papeis.TryGetValue(monitor, out p)) return;
        if (p.Chave != chave || r.Size != feita.Size || r.Y != feita.Y)
        {
            if (preparando) return;
            // trocou de papel de parede: o Windows faz uma transição; espera ela acabar para comparar com a tela
            if (chave != "" && p.Chave != chave) { Esconder(); if (esperaAte == 0) esperaAte = Environment.TickCount64 + 2500; if (Environment.TickCount64 < esperaAte) return; }
            esperaAte = 0; errou = 0; preparando = true; bool conferir = p.Chave != chave && !visivel; Preparar(p, r, monitor, conferir); return;
        }
        // não bateu com a tela: pode ser só um programa passando por cima (a Ilhota abrindo com tudo maximizado). Olha de novo antes de desistir
        if (errou > 0 && !preparando && nitida != null && Environment.TickCount64 > esperaAte) { Reconferir(r); return; }
        if (fora || nitida == null || errou > 0) return;
        if (v != forca) { forca = v; Pintar(r, v); visivel = false; }
        if (visivel && r == posta) return;
        Nativo.SetWindowPos(Handle, new IntPtr(1), r.X, r.Y, r.Width, r.Height, 0x10 | 0x40 | 0x200); posta = r; visivel = true;
    }
    public void Esconder() { if (visivel) Nativo.ShowWindow(Handle, 0); visivel = false; }

    async void Preparar(Papel p, Rectangle r, Rectangle m, bool conferir)
    {
        try
        {
            int s = 150; var (b, igual) = await Task.Run(() => { var x = Recortar(p, r, m, s); return (x, !conferir || Bate(x, r, s)); });
            if (Handle == IntPtr.Zero) { b?.Dispose(); return; }
            nitida?.Dispose(); nitida = b; sobra = s; chave = p.Chave; feita = r; forca = -1; if (conferir) Conta(igual && b != null);
        }
        catch (Exception e) { chave = p.Chave; feita = r; fora = true; Dados.Log("faixa borrada: " + e.Message); }
        finally { preparando = false; }
    }
    void Conta(bool bateu)
    {
        bool antes = fora; if (bateu) { errou = 0; fora = false; } else { errou++; fora = errou >= 5; }
        esperaAte = errou == 0 ? 0 : Environment.TickCount64 + (fora ? 60000 : 1500);
        if (bateu || fora && !antes) Dados.Log("faixa borrada: " + (fora ? "papel de parede animado ou diferente do arquivo; uso o desfoque do Windows" : "borrando o papel de parede"));
    }
    async void Reconferir(Rectangle r)
    {
        // com o desfoque do Windows à mostra não dá para comparar: vale a decisão até o papel de parede mudar
        if (fora) { esperaAte = long.MaxValue; return; }
        preparando = true; try { var n = nitida; int s = sobra; Conta(await Task.Run(() => Bate(n, r, s))); } catch { Conta(false); } finally { preparando = false; }
    }
    // o pedaço do papel de parede, com uma sobra em cima e embaixo para o borrado não escurecer na beira
    static Bitmap Recortar(Papel p, Rectangle r, Rectangle m, int s)
    {
        var b = new Bitmap(r.Width, r.Height + 2 * s, PixelFormat.Format32bppRgb); using var g = Graphics.FromImage(b);
        g.Clear(Color.FromArgb((int)(p.Cor & 255), (int)(p.Cor >> 8 & 255), (int)(p.Cor >> 16 & 255))); if (p.Arquivo == "") return b;
        using var f = File.OpenRead(p.Arquivo); using var i = Image.FromStream(f, false, false); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half;
        // 0 no centro, 1 lado a lado, 2 esticar, 3 caber, 4 preencher, 5 uma imagem só para todas as telas
        var area = p.Posicao == 5 ? SystemInformation.VirtualScreen : m; double ex = (double)area.Width / i.Width, ey = (double)area.Height / i.Height, e = p.Posicao is 0 or 1 ? 1 : p.Posicao == 3 ? Math.Min(ex, ey) : Math.Max(ex, ey);
        double w = p.Posicao == 2 ? area.Width : i.Width * e, h = p.Posicao == 2 ? area.Height : i.Height * e, x = area.X + (area.Width - w) / 2, y = area.Y + (area.Height - h) / 2;
        float dx = (float)(x - r.X), dy = (float)(y - r.Y + s); using var borda = new ImageAttributes(); borda.SetWrapMode(WrapMode.TileFlipXY);
        if (p.Posicao == 1) { for (int ty = 0; ty < m.Height + i.Height; ty += i.Height) for (int tx = 0; tx < m.Width + i.Width; tx += i.Width) g.DrawImage(i, new Rectangle(m.X + tx - r.X, m.Y + ty - r.Y + s, i.Width, i.Height), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel, borda); }
        else g.DrawImage(i, new[] { new PointF(dx, dy), new PointF(dx + (float)w, dy), new PointF(dx, dy + (float)h) }, new RectangleF(0, 0, i.Width, i.Height), GraphicsUnit.Pixel, borda);
        return b;
    }
    // compara com o que está na tela, nas duas pontas (a ilha e a dock ficam no meio)
    static bool Bate(Bitmap b, Rectangle r, int s)
    {
        if (b == null) return false; int w = Math.Min(170, r.Width / 5); using var t = new Bitmap(w, r.Height); using var g = Graphics.FromImage(t); long dif = 0; int n = 0;
        foreach (int x in new[] { 2, r.Width - w - 2 })
        {
            g.CopyFromScreen(r.X + x, r.Y, 0, 0, t.Size);
            for (int j = 2; j < r.Height; j += 6) for (int i = 0; i < w; i += 6) { var a = t.GetPixel(i, j); var c = b.GetPixel(x + i, s + j); dif += Math.Abs(a.R - c.R) + Math.Abs(a.G - c.G) + Math.Abs(a.B - c.B); n += 3; }
        }
        return n > 0 && dif / n < 26;
    }

    // três médias seguidas dão quase o mesmo que o borrado de verdade e custam pouco; imagem menor quando o borrado é grande
    void Pintar(Rectangle r, int v)
    {
        double sigma = 1 + 45 * Math.Pow(v / 100.0, 1.4); int f = Math.Clamp((int)(sigma / 3), 1, 8), margem = Math.Min(sobra, (int)(sigma * 3) + f);
        int w = Math.Max(8, nitida.Width / f), h = Math.Max(4, (r.Height + 2 * margem) / f);
        using var pq = new Bitmap(w, h, PixelFormat.Format32bppRgb); using (var g = Graphics.FromImage(pq)) { g.InterpolationMode = f > 1 ? InterpolationMode.HighQualityBilinear : InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; using var ia = new ImageAttributes(); ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(nitida, new Rectangle(0, 0, w, h), 0, sobra - margem, nitida.Width, r.Height + 2 * margem, GraphicsUnit.Pixel, ia); }
        var d = pq.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb); var a = new byte[w * h * 4]; var c = new byte[a.Length]; Marshal.Copy(d.Scan0, a, 0, a.Length);
        int raio = Math.Max(1, (int)Math.Round(sigma / f)); for (int i = 0; i < 3; i++) { Media(a, c, w, h, raio, 4, w * 4); Media(c, a, h, w, raio, w * 4, 4); }
        Marshal.Copy(a, 0, d.Scan0, a.Length); pq.UnlockBits(d);
        using var fim = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(fim)) { g.Clear(Color.Black); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half; using var ia = new ImageAttributes(); ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(pq, new Rectangle(0, -margem, r.Width, r.Height + 2 * margem), 0, 0, w, h, GraphicsUnit.Pixel, ia); }
        IntPtr tela = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(tela), bmp = fim.GetHbitmap(Color.FromArgb(0)), antes = SelectObject(dc, bmp);
        try { var p0 = new PT { X = r.X, Y = r.Y }; var t = new PT { X = r.Width, Y = r.Height }; var z = new PT(); var bl = new BLEND { Alpha = 255 }; UpdateLayeredWindow(Handle, tela, ref p0, ref t, dc, ref z, 0, ref bl, 2); }
        finally { SelectObject(dc, antes); DeleteObject(bmp); DeleteDC(dc); ReleaseDC(IntPtr.Zero, tela); }
    }
    static void Media(byte[] de, byte[] para, int n, int linhas, int raio, int passo, int pulo)
    {
        int div = 2 * raio + 1;
        for (int l = 0; l < linhas; l++) for (int c = 0; c < 3; c++)
        {
            int o = l * pulo + c, soma = 0; int P(int i) => de[o + Math.Clamp(i, 0, n - 1) * passo];
            for (int i = -raio; i <= raio; i++) soma += P(i);
            for (int i = 0; i < n; i++) { para[o + i * passo] = (byte)(soma / div); soma += P(i + raio + 1) - P(i - raio); }
        }
    }

    protected override void WndProc(ref Message m) { if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; } base.WndProc(ref m); }
    public void Dispose() { Esconder(); nitida?.Dispose(); nitida = null; if (Handle != IntPtr.Zero) DestroyHandle(); }
}
