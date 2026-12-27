// Descobre em quais monitores tem algo em tela cheia (jogo, vídeo, apresentação), um por um.
// Olha as janelas de cima para baixo: a primeira janela de app visível em cada monitor decide.
// Se ela cobre o monitor inteiro, a ilha daquele monitor some; a do outro monitor continua.
using System.Runtime.InteropServices;
using System.Text;

namespace Ilhota;

static class TelaCheia
{
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Nativo.RECT r);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int size);

    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    // Ferramenta de print: cobre a tela por um instante, mas não é tela cheia de verdade (a ilha não precisa sumir)
    // Também as partes do próprio Windows que desenham por cima de tudo (aviso de notificação, Iniciar, pesquisa):
    // algumas são uma janela transparente do tamanho da tela e faziam a ilha sumir à toa.
    static readonly string[] PROCESSOS_IGNORAR = { "ScreenClippingHost", "SnippingTool", "ScreenSketch", "ShellExperienceHost", "ShellHost",
        "StartMenuExperienceHost", "SearchHost", "SearchApp", "TextInputHost", "LockApp",
        // 0.14.9: programas de print com tela escura por cima de tudo (o Lightshot fazia a ilha sumir e voltar tapando a área de trabalho)
        "Lightshot", "ShareX", "Greenshot", "Snagit32", "SnagitCapture", "Flameshot", "PicPick" };
    static readonly Dictionary<uint, string> nomePid = new();
    public static string Ultima = ""; // o que decidiu a última tela cheia (vai para o registro)
    static readonly Dictionary<uint, bool> ignorarPid = new();
    static bool Ignorar(IntPtr h)
    {
        GetWindowThreadProcessId(h, out uint pid);
        if (ignorarPid.TryGetValue(pid, out bool r)) return r;
        string nome = "";
        try { using var p = System.Diagnostics.Process.GetProcessById((int)pid); nome = p.ProcessName; r = PROCESSOS_IGNORAR.Contains(nome, StringComparer.OrdinalIgnoreCase); } catch { r = false; }
        if (ignorarPid.Count > 500) { ignorarPid.Clear(); nomePid.Clear(); }
        nomePid[pid] = nome;
        ignorarPid[pid] = r;
        return r;
    }

    static readonly string[] IGNORAR = { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow" };

    // Devolve o nome (DeviceName) de cada monitor com algo em tela cheia
    public static readonly Dictionary<string, string> NaFrente = new();
    public static HashSet<string> Monitores(ICollection<IntPtr> nossas)
    {
        var telas = Screen.AllScreens;
        var decidido = new HashSet<string>();
        var cheios = new HashSet<string>();
        var cls = new StringBuilder(128);
        EnumWindows((h, _) =>
        {
            if (decidido.Count == telas.Length) return false;
            if (nossas.Contains(h) || !IsWindowVisible(h) || IsIconic(h)) return true;
            long ex = GetWindowLongPtr(h, -20).ToInt64();
            if ((ex & 0x80) != 0) return true; // janela de ferramenta (não é app)
            if ((ex & 0x20) != 0 || (ex & 0x08000000) != 0) return true; // transparente ao clique ou que nunca ativa: camada por cima, não é jogo nem vídeo
            if (DwmGetWindowAttribute(h, 14, out int escondida, 4) == 0 && escondida != 0) return true; // "cloaked": app UWP invisível
            cls.Clear(); GetClassName(h, cls, cls.Capacity);
            if (IGNORAR.Contains(cls.ToString())) return true;
            if (!GetWindowRect(h, out var r) || r.R - r.L < 200 || r.B - r.T < 200) return true;
            if (Ignorar(h)) return true;
            bool maximizada = Nativo.IsZoomed(h);
            var tela = Screen.FromHandle(h);
            if (!decidido.Add(tela.DeviceName)) return true; // já tem uma janela acima dessa neste monitor
            var b = tela.Bounds;
            // diagnóstico: quem está na frente em cada monitor (o Gerente anota quando muda)
            { GetWindowThreadProcessId(h, out uint pq); NaFrente[tela.DeviceName] = cls + " / " + (nomePid.TryGetValue(pq, out var nq) ? nq : "?") + $" [{r.L},{r.T},{r.R},{r.B}]" + (maximizada ? " max" : ""); }
            // Janela MAXIMIZADA nunca é tela cheia (apps sem borda, como o ChatGPT, ficam exatamente do tamanho da tela
            // quando a ilha não reserva o topo). Vídeo em tela cheia no navegador e jogos não ficam "maximizados":
            // o Chrome/Edge tira a janela do maximizado antes de entrar em tela cheia.
            // Exceção: maximizada mas SEM borda de redimensionar = tela cheia de verdade (o Edge em tela cheia continua
            // "maximizado" e cobre a tela exata; o ChatGPT maximizado tem borda, então continua não contando).
            long estilo = GetWindowLongPtr(h, -16).ToInt64();
            bool semBorda = (estilo & 0x00040000 /* WS_THICKFRAME */) == 0 && (estilo & 0x00C00000 /* WS_CAPTION */) != 0x00C00000;
            if (r.L <= b.Left && r.T <= b.Top && r.R >= b.Right && r.B >= b.Bottom && (!maximizada || semBorda))
            {
                cheios.Add(tela.DeviceName);
                GetWindowThreadProcessId(h, out uint pid);
                Ultima = cls + " / " + (nomePid.TryGetValue(pid, out var n) ? n : "?");
            }
            return true;
        }, IntPtr.Zero);
        return cheios;
    }

    // monitores com algum app maximizado (mesmo atrás de outra janela): a faixa reservada fica borrada
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    public static HashSet<string> Maximizados(ICollection<IntPtr> nossas)
    {
        var l = new HashSet<string>(); var cls = new StringBuilder(128);
        EnumWindows((h, _) =>
        {
            if (!IsZoomed(h) || nossas.Contains(h) || !IsWindowVisible(h) || IsIconic(h)) return true;
            if (DwmGetWindowAttribute(h, 14, out int escondida, 4) == 0 && escondida != 0) return true;
            cls.Clear(); GetClassName(h, cls, cls.Capacity); if (!IGNORAR.Contains(cls.ToString())) l.Add(Screen.FromHandle(h).DeviceName);
            return true;
        }, IntPtr.Zero);
        return l;
    }

    // "Esconder sozinha": monitores onde algum app chega no topo, no meio (onde a ilha fica). Sem nada ali, a ilha
    // continua visível; com um app maximizado (ou encostado no topo), ela se esconde.
    public static HashSet<string> Cobertos(ICollection<IntPtr> nossas) => Cobertos(nossas, out _);

    // embaixo: monitores onde algum app chega na borda de baixo, no meio (para a ilha que mora embaixo)
    public static HashSet<string> Cobertos(ICollection<IntPtr> nossas, out HashSet<string> embaixo)
    {
        var cobertos = new HashSet<string>();
        var baixo = new HashSet<string>(); embaixo = baixo;
        var cls = new StringBuilder(128);
        EnumWindows((h, _) =>
        {
            if (nossas.Contains(h) || !IsWindowVisible(h) || IsIconic(h)) return true;
            long ex = GetWindowLongPtr(h, -20).ToInt64();
            if ((ex & 0x80) != 0 || (ex & 0x20) != 0 || (ex & 0x08000000) != 0) return true;
            if (DwmGetWindowAttribute(h, 14, out int escondida, 4) == 0 && escondida != 0) return true;
            cls.Clear(); GetClassName(h, cls, cls.Capacity);
            if (IGNORAR.Contains(cls.ToString())) return true;
            if (!GetWindowRect(h, out var r) || r.R - r.L < 200 || r.B - r.T < 120) return true;
            if (Ignorar(h)) return true;
            var tela = Screen.FromHandle(h); var b = tela.Bounds;
            int meio = b.Left + b.Width / 2;
            if (r.T < b.Top + 80 && r.L < meio + 300 && r.R > meio - 300) cobertos.Add(tela.DeviceName);
            if (r.B > b.Bottom - 80 && r.L < meio + 300 && r.R > meio - 300) baixo.Add(tela.DeviceName);
            return true;
        }, IntPtr.Zero);
        return cobertos;
    }
}
