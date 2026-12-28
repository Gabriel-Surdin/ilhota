// Tira do Alt+Tab qualquer janela visível da Ilhota ou do navegador interno dela (WebView2) que tenha escapado.
// O navegador interno roda em outro processo (msedgewebview2) e às vezes cria uma janela sem título que
// aparecia no Alt+Tab como um quadro vazio. Cada janela corrigida vai para o registro uma vez.
using System.Runtime.InteropServices;
using System.Text;

namespace Ilhota;

static class AltTab
{
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);

    static readonly HashSet<IntPtr> avisadas = new(), vazadas = new();
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct PROCESSENTRY32 { public uint dwSize, cntUsage, th32ProcessID; public IntPtr th32DefaultHeapID; public uint th32ModuleID, cntThreads, th32ParentProcessID; public int pcPriClassBase; public uint dwFlags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile; }
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr snap, ref PROCESSENTRY32 e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr snap, ref PROCESSENTRY32 e);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    // Os processos do navegador interno (o principal e os filhos dele, como o de vídeo)
    public static HashSet<uint> ComFilhos(ICollection<uint> raiz)
    {
        var todos = new HashSet<uint>(raiz);
        var pais = Pais();
        bool cresceu = true;
        while (cresceu) { cresceu = false; foreach (var (pid, pai) in pais) if (todos.Contains(pai) && todos.Add(pid)) cresceu = true; }
        return todos;
    }

    // cada processo e quem o abriu
    public static List<(uint pid, uint pai)> Pais()
    {
        var pais = new List<(uint pid, uint pai)>();
        IntPtr snap = CreateToolhelp32Snapshot(2 /* TH32CS_SNAPPROCESS */, 0);
        if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return pais;
        try
        {
            var e = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32>() };
            if (Process32FirstW(snap, ref e)) do pais.Add((e.th32ProcessID, e.th32ParentProcessID)); while (Process32NextW(snap, ref e));
        }
        finally { CloseHandle(snap); }
        return pais;
    }

    // proprio: o processo da Ilhota (só ele, não os apps que ela abriu); navegadores: o navegador interno e os filhos dele
    public static void Conferir(uint proprio, ICollection<uint> navegadores)
    {
        try
        {
            var nossos = navegadores.Count > 0 ? ComFilhos(navegadores) : new HashSet<uint>();
            nossos.Add(proprio);
            var cls = new StringBuilder(128); var tit = new StringBuilder(128);
            EnumWindows((h, _) =>
            {
                if (!IsWindowVisible(h)) return true;
                GetWindowThreadProcessId(h, out uint pid);
                if (!nossos.Contains(pid) || Sistema.Janelas.Arquivos.Contains(h)) return true; // o explorador é uma janela de verdade: tem que aparecer em todas as listas
                long ex = Nativo.GetWindowLongPtr(h, -20).ToInt64();
                // 0.14.8: o navegador interno cria uma janela auxiliar invisível do tamanho do monitor (título "Ilhota").
                // Ela fica atrás dos apps mas na frente da área de trabalho e "comia" os cliques nela (Win+D resolvia).
                // O clique agora atravessa essa janela (WS_EX_TRANSPARENT); quem recebe o mouse da ilha é a janela da ilha.
                if (pid != proprio && (ex & 0x20) == 0 && GetWindowRect(h, out var r))
                {
                    var tela = Screen.FromRectangle(new Rectangle(r.L, r.T, Math.Max(1, r.R - r.L), Math.Max(1, r.B - r.T))).Bounds;
                    if (r.R - r.L >= tela.Width * 0.8 && r.B - r.T >= tela.Height * 0.8)
                    {
                        cls.Clear(); GetClassName(h, cls, cls.Capacity);
                        if (cls.ToString().StartsWith("Chrome_WidgetWin"))
                        {
                            Nativo.SetWindowLongPtr(h, -20, new IntPtr(ex | 0x20 | 0x80000)); // + WS_EX_TRANSPARENT, + WS_EX_LAYERED
                            ex |= 0x20 | 0x80000;
                            if (vazadas.Add(h)) { tit.Clear(); GetWindowText(h, tit, tit.Capacity); Dados.Log($"área de trabalho: a janela auxiliar {cls} \"{tit}\" [{r.L},{r.T},{r.R},{r.B}] agora deixa o clique passar"); }
                        }
                    }
                }
                bool apareceria = (ex & 0x40000) != 0 || ((ex & 0x80) == 0 && GetWindow(h, 4 /* GW_OWNER */) == IntPtr.Zero);
                if (!apareceria) return true;
                tit.Clear(); GetWindowText(h, tit, tit.Capacity);
                if (tit.ToString() == "Entrar") return true; // janelinha de login: essa pode aparecer
                Nativo.SoFerramenta(h);
                if (avisadas.Add(h))
                {
                    cls.Clear(); GetClassName(h, cls, cls.Capacity);
                    Dados.Log("alt+tab: tirei a janela " + cls + " \"" + tit + "\" (processo " + pid + ")");
                }
                return true;
            }, IntPtr.Zero);
            if (avisadas.Count > 200) avisadas.Clear();
            if (vazadas.Count > 200) vazadas.Clear();
        }
        catch (Exception e) { Dados.Log("alt+tab: " + e.Message); }
    }
}
