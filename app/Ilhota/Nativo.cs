// Chamadas diretas ao Windows (user32, shell32, dwmapi, dcomp) usadas pela Ilhota.
using System.Runtime.InteropServices;

namespace Ilhota;

static class Nativo
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }

    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA { public int cbSize; public IntPtr hWnd; public uint uCallbackMessage; public uint uEdge; public RECT rc; public IntPtr lParam; }

    [StructLayout(LayoutKind.Sequential)]
    public struct TRACKMOUSEEVENT { public int cbSize; public uint dwFlags; public IntPtr hwnd; public uint dwHoverTime; }

    // A barra de verdade (do Explorer). A Ilhota também tem uma janela com esse nome (a bandeja: Sistema/Bandeja.cs),
    // então procura a que é do explorer.exe.
    public static IntPtr BarraDoExplorer()
    {
        IntPtr h = IntPtr.Zero;
        while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_TrayWnd", null)) != IntPtr.Zero)
        {
            GetWindowThreadProcessId(h, out uint pid);
            try { using var p = System.Diagnostics.Process.GetProcessById((int)pid); if (p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase)) return h; } catch { }
        }
        return IntPtr.Zero;
    }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    // Fora do Alt+Tab e da barra, sem jeito de minimizar: a ilha não é uma janela de app
    public static void SoFerramenta(IntPtr h)
    {
        long ex = GetWindowLongPtr(h, -20).ToInt64();
        long novo = (ex | 0x80) & ~0x40000L; // + WS_EX_TOOLWINDOW, - WS_EX_APPWINDOW
        if (novo != ex) SetWindowLongPtr(h, -20, new IntPtr(novo));
        long st = GetWindowLongPtr(h, -16).ToInt64();
        long st2 = st & ~0x20000L & ~0x10000L; // - WS_MINIMIZEBOX, - WS_MAXIMIZEBOX
        if (st2 != st) SetWindowLongPtr(h, -16, new IntPtr(st2));
    }
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int w, int hh, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern bool LockWorkStation();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern IntPtr SetCapture(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll")] public static extern IntPtr SetCursor(IntPtr c);
    [DllImport("user32.dll")] public static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT t);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string nome);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr res);
    [DllImport("shell32.dll", EntryPoint = "SHAppBarMessage")] static extern IntPtr SHAppBarMessageWin(uint msg, ref APPBARDATA d);

    // Com a nossa bandeja ligada, a janela "Shell_TrayWnd" que o Windows acha primeiro é a NOSSA, e o pedido de reserva
    // da própria Ilhota não chegava no Explorer (a reserva só "pegava" depois de uma tela cheia). Então mandamos direto
    // para a barra do Explorer, no mesmo formato que o Windows usa (conferido no log da 0.5.14): APPBARDATA de 32 bits +
    // comando + endereço dos dados aqui dentro + número do nosso processo; o Explorer lê e escreve direto aqui.
    [StructLayout(LayoutKind.Sequential)] struct COPYDATA { public IntPtr dwData; public int cbData; public IntPtr lpData; }
    public static IntPtr SHAppBarMessage(uint msg, ref APPBARDATA d)
    {
        IntPtr explorer = BarraDoExplorer();
        IntPtr primeira = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null);
        if (explorer == IntPtr.Zero || primeira == explorer) return SHAppBarMessageWin(msg, ref d);
        IntPtr nativo = Marshal.AllocHGlobal(Marshal.SizeOf<APPBARDATA>()), buf = Marshal.AllocHGlobal(64), cds = Marshal.AllocHGlobal(Marshal.SizeOf<COPYDATA>());
        try
        {
            d.cbSize = Marshal.SizeOf<APPBARDATA>();
            Marshal.StructureToPtr(d, nativo, false);
            var b = new byte[64];
            BitConverter.GetBytes(40).CopyTo(b, 0);
            BitConverter.GetBytes((int)d.hWnd.ToInt64()).CopyTo(b, 4);
            BitConverter.GetBytes(d.uCallbackMessage).CopyTo(b, 8);
            BitConverter.GetBytes(d.uEdge).CopyTo(b, 12);
            BitConverter.GetBytes(d.rc.L).CopyTo(b, 16); BitConverter.GetBytes(d.rc.T).CopyTo(b, 20); BitConverter.GetBytes(d.rc.R).CopyTo(b, 24); BitConverter.GetBytes(d.rc.B).CopyTo(b, 28);
            BitConverter.GetBytes(d.lParam.ToInt64()).CopyTo(b, 32);
            BitConverter.GetBytes(msg).CopyTo(b, 40);
            BitConverter.GetBytes(nativo.ToInt64()).CopyTo(b, 48);
            BitConverter.GetBytes((uint)Environment.ProcessId).CopyTo(b, 56);
            Marshal.Copy(b, 0, buf, 64);
            Marshal.StructureToPtr(new COPYDATA { dwData = IntPtr.Zero, cbData = 64, lpData = buf }, cds, false);
            SendMessageTimeout(explorer, 0x004A /* WM_COPYDATA */, d.hWnd, cds, 0x2, 3000, out var res);
            d = Marshal.PtrToStructure<APPBARDATA>(nativo);
            return res;
        }
        finally { Marshal.FreeHGlobal(nativo); Marshal.FreeHGlobal(buf); Marshal.FreeHGlobal(cds); }
    }
    [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    [DllImport("PowrProf.dll")] public static extern bool SetSuspendState(bool hibernate, bool force, bool disableWake);

    public const uint WM_CLOSE = 0x0010, WM_NULL = 0x0000, WM_HOTKEY = 0x0312;
    public const uint MOD_ALT = 0x1, MOD_CONTROL = 0x2, MOD_SHIFT = 0x4, MOD_NOREPEAT = 0x4000;
}

// DirectComposition: a ilha é desenhada direto na composição do Windows, com transparência de verdade (bordas lisas).
[ComImport, Guid("C37EA93A-E7AA-450D-B16F-9746CB0407F3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDCompositionDevice
{
    void Commit();
    void WaitForCommitCompletion();
    void GetFrameStatistics(IntPtr stats);
    IDCompositionTarget CreateTargetForHwnd(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool topmost);
    IDCompositionVisual CreateVisual();
}

[ComImport, Guid("eacdd04c-117e-4e17-88f4-d1b12b0e3d89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDCompositionTarget { void SetRoot(IDCompositionVisual visual); }

[ComImport, Guid("4d93059d-097b-4651-9a60-f0f25116e2f3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDCompositionVisual { }

static class Composicao
{
    [DllImport("dcomp.dll")] static extern int DCompositionCreateDevice2(IntPtr renderingDevice, ref Guid iid, out IntPtr device);

    public static IDCompositionDevice NovoDispositivo()
    {
        var iid = typeof(IDCompositionDevice).GUID;
        int hr = DCompositionCreateDevice2(IntPtr.Zero, ref iid, out IntPtr p);
        if (hr != 0) Marshal.ThrowExceptionForHR(hr);
        var o = (IDCompositionDevice)Marshal.GetObjectForIUnknown(p);
        Marshal.Release(p);
        return o;
    }
}
