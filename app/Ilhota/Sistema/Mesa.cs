// Área de trabalho: esconder e mostrar os ícones do Windows (o mesmo comando do menu "Exibir" dele).
namespace Ilhota.Sistema;

static class Mesa
{
    static IntPtr Vista()
    {
        IntPtr p = Nativo.FindWindow("Progman", null), v = Nativo.FindWindowEx(p, IntPtr.Zero, "SHELLDLL_DefView", null), w = IntPtr.Zero;
        while (v == IntPtr.Zero && (w = Nativo.FindWindowEx(IntPtr.Zero, w, "WorkerW", null)) != IntPtr.Zero) v = Nativo.FindWindowEx(w, IntPtr.Zero, "SHELLDLL_DefView", null);
        return v;
    }
    static bool nosEscondemos;
    static string Marca => Path.Combine(Dados.Pasta, "icones-escondidos.txt");
    public static void Icones(bool mostrar)
    {
        try
        {
            nosEscondemos |= File.Exists(Marca); if (mostrar && !nosEscondemos) return; // a pessoa pode já ter escondido pelo Windows: isso não é nosso
            var v = Vista(); if (v == IntPtr.Zero) return; var l = Nativo.FindWindowEx(v, IntPtr.Zero, "SysListView32", null); bool vendo = l != IntPtr.Zero && Nativo.IsWindowVisible(l);
            if (vendo != mostrar) Nativo.PostMessage(v, 0x111, (IntPtr)0x7402, IntPtr.Zero);
            if (mostrar) { nosEscondemos = false; File.Delete(Marca); } else { nosEscondemos = true; File.WriteAllText(Marca, "1"); }
        }
        catch (Exception e) { Dados.Log("área de trabalho: " + e.Message); }
    }
}
