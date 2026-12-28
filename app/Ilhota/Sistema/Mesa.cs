// Área de trabalho: esconder e mostrar os ícones do Windows (o mesmo comando do menu "Exibir" dele).
namespace Ilhota.Sistema;

static class Mesa
{
    public static IntPtr Vista()
    {
        IntPtr p = Nativo.FindWindow("Progman", null), v = Nativo.FindWindowEx(p, IntPtr.Zero, "SHELLDLL_DefView", null), w = IntPtr.Zero;
        while (v == IntPtr.Zero && (w = Nativo.FindWindowEx(IntPtr.Zero, w, "WorkerW", null)) != IntPtr.Zero) v = Nativo.FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null);
        return v;
    }
    static bool nosEscondemos, pedido; static long pedidoEm;
    static string Marca => Path.Combine(Dados.Pasta, "icones-escondidos.txt");
    public static void Icones(bool mostrar)
    {
        try
        {
            nosEscondemos |= File.Exists(Marca); if (mostrar && !nosEscondemos) return; // a pessoa pode já ter escondido pelo Windows: isso não é nosso
            var v = Vista(); if (v == IntPtr.Zero) return; var l = Nativo.FindWindowEx(v, IntPtr.Zero, "SysListView32", null); bool vendo = l != IntPtr.Zero && Nativo.IsWindowVisible(l);
            // o comando é de alternar e demora um instante: repetido logo em seguida, desfaria o primeiro
            bool jaPedi = pedido == mostrar && Environment.TickCount64 - pedidoEm < 1500;
            if (vendo != mostrar && !jaPedi) { Nativo.PostMessage(v, 0x111, (IntPtr)0x7402, IntPtr.Zero); pedido = mostrar; pedidoEm = Environment.TickCount64; }
            if (mostrar) { nosEscondemos = false; File.Delete(Marca); } else { nosEscondemos = true; File.WriteAllText(Marca, "1"); }
        }
        catch (Exception e) { Dados.Log("área de trabalho: " + e.Message); }
    }
}
