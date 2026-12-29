// O recorte da captura, separado para ser testado sem abrir a Ilhota.
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json;

namespace Ilhota.Sistema;

static partial class Captura
{
    // recorte + borrados + desenho. As medidas vêm em pixels da área de trabalho inteira; o recorte pode pegar mais de uma tela.
    public static Bitmap Recortar(IReadOnlyList<(Rectangle ret, Bitmap foto)> telas, JsonElement m)
    {
        int I(JsonElement e, string k) => (int)Math.Round(e.GetProperty(k).GetDouble());
        var tudo = telas.Select(t => t.ret).Aggregate(Rectangle.Union);
        var r = Rectangle.Intersect(new Rectangle(I(m, "x"), I(m, "y"), I(m, "w"), I(m, "h")), tudo);
        if (r.Width < 1 || r.Height < 1) r = telas[0].ret;
        var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(b);
        g.Clear(Color.Black); // telas de tamanhos diferentes: o canto sem tela fica preto
        foreach (var (ret, foto) in telas)
        {
            var c = Rectangle.Intersect(ret, r); if (c.Width < 1 || c.Height < 1) continue;
            g.DrawImage(foto, new Rectangle(c.X - r.X, c.Y - r.Y, c.Width, c.Height), new Rectangle(c.X - ret.X, c.Y - ret.Y, c.Width, c.Height), GraphicsUnit.Pixel);
        }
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
}
