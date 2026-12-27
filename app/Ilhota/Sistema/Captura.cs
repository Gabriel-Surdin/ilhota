// Print da Ilhota: a foto da tela, o recorte com o que foi desenhado por cima, copiar, salvar e ler o texto.
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace Ilhota.Sistema;

static class Captura
{
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Nativo.RECT r, int t);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int t);

    // O tamanho que se vê (sem a borda invisível que o Windows conta na janela)
    public static Rectangle Visivel(IntPtr h) => DwmGetWindowAttribute(h, 9, out Nativo.RECT r, Marshal.SizeOf<Nativo.RECT>()) == 0 ? Rectangle.FromLTRB(r.L, r.T, r.R, r.B) : Rectangle.Empty;

    // janelas à vista, da frente para trás: o mouse em cima de uma escolhe a janela inteira
    public static List<(Rectangle ret, string titulo)> Janelas(ICollection<IntPtr> nossas)
    {
        var l = new List<(Rectangle, string)>(); var s = new StringBuilder(200);
        EnumWindows((h, _) =>
        {
            if (nossas.Contains(h) || !Nativo.IsWindowVisible(h) || Nativo.IsIconic(h)) return true;
            long ex = Nativo.GetWindowLongPtr(h, -20).ToInt64(); if ((ex & 0x80) != 0 || (ex & 0x20) != 0) return true;
            if (DwmGetWindowAttribute(h, 14, out int oculta, 4) == 0 && oculta != 0) return true;
            s.Clear(); if (GetWindowText(h, s, 200) == 0) return true;
            var r = Visivel(h); if (r.Width > 60 && r.Height > 40) l.Add((r, s.ToString()));
            return true;
        }, IntPtr.Zero);
        return l;
    }

    public static Bitmap Tela(Rectangle r)
    {
        var b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(b); g.CopyFromScreen(r.Left, r.Top, 0, 0, r.Size); return b;
    }

    // recorte + borrados + desenho. As medidas vêm em pixels da foto.
    public static Bitmap Recortar(Bitmap tela, JsonElement m)
    {
        int I(JsonElement e, string k) => (int)Math.Round(e.GetProperty(k).GetDouble());
        var r = Rectangle.Intersect(new Rectangle(I(m, "x"), I(m, "y"), I(m, "w"), I(m, "h")), new Rectangle(Point.Empty, tela.Size));
        if (r.Width < 1 || r.Height < 1) r = new Rectangle(Point.Empty, tela.Size);
        var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(b);
        g.DrawImage(tela, new Rectangle(Point.Empty, r.Size), r, GraphicsUnit.Pixel);
        if (m.TryGetProperty("borrar", out var bs) && bs.ValueKind == JsonValueKind.Array)
            foreach (var e in bs.EnumerateArray())
            {
                var q = Rectangle.Intersect(new Rectangle(I(e, "x") - r.X, I(e, "y") - r.Y, I(e, "w"), I(e, "h")), new Rectangle(Point.Empty, r.Size));
                if (q.Width < 2 || q.Height < 2) continue;
                // quadradões de verdade: o que estava embaixo não dá para recuperar
                using var p = new Bitmap(Math.Max(1, q.Width / 14), Math.Max(1, q.Height / 14));
                using (var gp = Graphics.FromImage(p)) { gp.InterpolationMode = InterpolationMode.HighQualityBilinear; gp.DrawImage(b, new Rectangle(Point.Empty, p.Size), q, GraphicsUnit.Pixel); }
                g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(p, q); g.InterpolationMode = InterpolationMode.Default; g.PixelOffsetMode = PixelOffsetMode.Default;
            }
        if (m.TryGetProperty("marcas", out var mk) && mk.ValueKind == JsonValueKind.String && mk.GetString().Length > 30)
        {
            using var ms = new MemoryStream(Convert.FromBase64String(mk.GetString()[(mk.GetString().IndexOf(',') + 1)..]));
            using var d = Image.FromStream(ms); g.DrawImage(d, new Rectangle(Point.Empty, r.Size));
        }
        return b;
    }

    public static void Copiar(Bitmap b)
    {
        var d = new DataObject(); d.SetImage(b);
        var ms = new MemoryStream(); b.Save(ms, ImageFormat.Png); d.SetData("PNG", false, ms);
        Clipboard.SetDataObject(d, true, 5, 60);
    }
    public static string Pasta => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Capturas da Ilhota");
    public static string Salvar(Bitmap b)
    {
        Directory.CreateDirectory(Pasta);
        string arq = Path.Combine(Pasta, "Print " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".png"); b.Save(arq, ImageFormat.Png); return arq;
    }

    // o próprio Windows lê o texto da imagem, sem internet
    public static async Task<string> Texto(Bitmap b)
    {
        var motor = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages(); if (motor == null) return "";
        using var ms = new MemoryStream();
        // letra pequena lê melhor ampliada
        int z = Math.Max(b.Width, b.Height) < 1000 ? 2 : 1;
        using (var g = new Bitmap(b, b.Width * z, b.Height * z)) g.Save(ms, ImageFormat.Bmp);
        ms.Position = 0;
        var dec = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(ms.AsRandomAccessStream());
        using var sb = await dec.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied);
        var r = await motor.RecognizeAsync(sb);
        return string.Join(Environment.NewLine, r.Lines.Select(l => l.Text));
    }
}
