// Janelas abertas (o que a barra de tarefas mostrava): lista os apps abertos, traz um para a frente,
// minimiza, fecha e mostra a área de trabalho. A lista é refeita quando o Windows avisa que algo mudou
// (janela abriu, fechou, mudou de nome, minimizou, trocou a da frente) — nada de ficar perguntando.
using System.Runtime.InteropServices;
using System.Text;

namespace Ilhota.Sistema;

static class Janelas
{
    delegate bool EnumProc(IntPtr h, IntPtr l);
    delegate void WinEventProc(IntPtr gancho, uint evento, IntPtr h, int obj, int filho, uint thread, uint tempo);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr pai, EnumProc p, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint de, uint para, bool ligar);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int size);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc f, uint pid, uint tid, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h);

    static readonly string[] IGNORAR = { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow" };

    // A última janela de app que esteve na frente (quando você clica na ilha, a ilha vira a "da frente")
    public static IntPtr UltimaFrente;
    // ordem em que as janelas estiveram na frente (a mais recente primeiro): é a do Alt+Tab. Só na linha da interface.
    public static readonly List<IntPtr> Recentes = new(); public static Action MudouFrente;

    public record Info(long Id, string Titulo, string App, string Caminho, bool Minimizada, bool Frente, string Monitor, string Aumid = "");

    // Apps da Microsoft Store (ChatGPT, Bloco de Notas…): o "nome de app" deles é o mesmo id da lista do Iniciar
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint acesso, bool herdar, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr processo, ref uint tamanho, StringBuilder id);
    static readonly Dictionary<uint, string> aumids = new();
    static string AumidDe(uint pid)
    {
        lock (aumids) if (aumids.TryGetValue(pid, out var ja)) return ja;
        string r = "";
        var h = OpenProcess(0x1000 /* consulta limitada */, false, pid);
        if (h != IntPtr.Zero)
        {
            try { uint n = 256; var sb = new StringBuilder((int)n); if (GetApplicationUserModelId(h, ref n, sb) == 0) r = sb.ToString(); }
            catch { }
            finally { CloseHandle(h); }
        }
        lock (aumids) { if (aumids.Count > 300) aumids.Clear(); aumids[pid] = r; }
        return r;
    }

    // as janelas do nosso explorador: nome, ícone e lugar na fila próprios, separados da Ilhota
    public static readonly HashSet<IntPtr> Arquivos = new(); public const string ARQUIVOS = "Ilhota.Arquivos";

    // ---------------------------------------------------------------- lista
    public static List<Info> Listar(ICollection<IntPtr> nossas)
    {
        var l = new List<Info>();
        var frente = GetForegroundWindow();
        if (nossas.Contains(frente) || frente == IntPtr.Zero) frente = UltimaFrente; else UltimaFrente = frente;
        var cls = new StringBuilder(128);
        EnumWindows((h, _) =>
        {
            if (nossas.Contains(h) || !IsWindowVisible(h)) return true;
            long ex = GetWindowLongPtr(h, -20).ToInt64();
            bool appWindow = (ex & 0x40000) != 0;                          // WS_EX_APPWINDOW: sempre aparece
            if (!appWindow && (ex & 0x80) != 0) return true;              // WS_EX_TOOLWINDOW
            if (!appWindow && GetWindow(h, 4) != IntPtr.Zero) return true; // tem dona (caixa de diálogo, etc.)
            if ((ex & 0x08000000) != 0 && !appWindow) return true;         // WS_EX_NOACTIVATE
            if (DwmGetWindowAttribute(h, 14, out int escondida, 4) == 0 && escondida != 0) return true; // "cloaked"
            cls.Clear(); GetClassName(h, cls, cls.Capacity);
            string classe = cls.ToString();
            if (IGNORAR.Contains(classe)) return true;
            int n = GetWindowTextLength(h); if (n == 0) return true;
            var sb = new StringBuilder(n + 1); GetWindowText(h, sb, sb.Capacity);
            string caminho = CaminhoDe(h, classe, out uint pidReal);
            string aumid = AumidDe(pidReal); if (aumid == "" && classe == "ApplicationFrameWindow") aumid = Saltos.AumidJanela(h);
            string app = caminho != "" ? Processos.Descricao(caminho) : "";
            if (app == "") app = caminho != "" ? Path.GetFileNameWithoutExtension(caminho) : sb.ToString();
            if (Arquivos.Contains(h)) { app = "Arquivos"; aumid = ARQUIVOS; caminho = ""; }
            var tela = Screen.FromHandle(h);
            l.Add(new Info(h.ToInt64(), sb.ToString(), app, caminho, IsIconic(h), h == frente, tela.DeviceName, aumid));
            return true;
        }, IntPtr.Zero);
        return l;
    }

    // Apps da Microsoft Store moram dentro de "ApplicationFrameHost": o processo de verdade é a janela-filha
    static readonly Dictionary<IntPtr, uint> filhos = new();
    static string CaminhoDe(IntPtr h, string classe, out uint pidReal)
    {
        GetWindowThreadProcessId(h, out uint pid);
        if (classe == "ApplicationFrameWindow")
        {
            uint filho = 0;
            EnumChildWindows(h, (c, _) =>
            {
                GetWindowThreadProcessId(c, out uint p);
                if (p != pid) { filho = p; return false; }
                return true;
            }, IntPtr.Zero);
            // minimizado, o app sai de dentro da moldura (e some o nome e o ícone dele): vale o que estava lá antes
            lock (filhos)
            {
                if (filho != 0) { if (filhos.Count > 200) filhos.Clear(); filhos[h] = filho; }
                else if (filhos.TryGetValue(h, out var antes)) filho = antes;
            }
            string dele = filho != 0 ? Processos.Caminho((int)filho) : "";
            pidReal = dele != "" ? filho : 0; return dele; // nunca o da moldura, que é o mesmo para todos
        }
        pidReal = pid;
        return Processos.Caminho((int)pid);
    }

    // ---------------------------------------------------------------- ações
    // Clique no ícone: traz para a frente; se já está na frente, minimiza (como a barra do Windows fazia)
    public static void Alternar(long id)
    {
        var h = (IntPtr)id;
        if (UltimaFrente == h && !IsIconic(h)) { Retratos.AntesDeMinimizar(h); ShowWindow(h, 6); UltimaFrente = IntPtr.Zero; return; } // SW_MINIMIZE
        Focar(h);
    }

    public static void Focar(IntPtr h)
    {
        if (IsIconic(h)) ShowWindow(h, 9); // SW_RESTORE
        if (GetForegroundWindow() == h) return;
        // O Windows só deixa trazer para a frente quem recebeu a última tecla/clique; um "Alt" de mentira resolve.
        // A tecla sem função no meio impede que esse Alt abra o menu da janela da frente (que ficaria parada esperando).
        keybd_event(0x12, 0, 0, IntPtr.Zero); keybd_event(0xE8, 0, 0, IntPtr.Zero); keybd_event(0xE8, 0, 2, IntPtr.Zero); keybd_event(0x12, 0, 2, IntPtr.Zero);
        if (!SetForegroundWindow(h))
        {
            uint alvo = GetWindowThreadProcessId(GetForegroundWindow(), out _), eu = GetCurrentThreadId();
            AttachThreadInput(eu, alvo, true); SetForegroundWindow(h); AttachThreadInput(eu, alvo, false);
        }
    }

    public static void Fechar(long id) => PostMessage((IntPtr)id, 0x0010, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE

    public static void AreaDeTrabalho()
    {
        try
        {
            var t = Type.GetTypeFromProgID("Shell.Application");
            var shell = Activator.CreateInstance(t!);
            t!.InvokeMember("ToggleDesktop", System.Reflection.BindingFlags.InvokeMethod, null, shell, null);
            Marshal.ReleaseComObject(shell!);
        }
        catch (Exception e) { Dados.Log("área de trabalho: " + e.Message); }
    }

    // ---------------------------------------------------------------- avisos do Windows (só na linha da interface)
    static readonly List<IntPtr> ganchos = new();
    static WinEventProc proc; // guardado para o coletor de lixo não apagar
    static System.Windows.Forms.Timer espera;

    public static void Vigiar(Action mudou)
    {
        espera = new System.Windows.Forms.Timer { Interval = 150 };
        espera.Tick += (s, e) => { espera.Stop(); mudou(); };
        proc = (g, ev, h, obj, filho, th, t) => { if (ev == 3 && obj == 0) { Recentes.Remove(h); Recentes.Insert(0, h); if (Recentes.Count > 200) Recentes.RemoveAt(200); Retratos.MudouFrente(h); MudouFrente?.Invoke(); } if (obj == 0 && filho == 0) { espera.Stop(); espera.Start(); } };
        foreach (var (a, b) in new (uint, uint)[] { (0x0003, 0x0003), (0x0016, 0x0017), (0x8000, 0x8003), (0x800C, 0x800C) })
            ganchos.Add(SetWinEventHook(a, b, IntPtr.Zero, proc, 0, 0, 0x0002)); // fora do processo, sem os nossos
    }

    public static void Parar() { foreach (var g in ganchos) UnhookWinEvent(g); ganchos.Clear(); }
}
