// Tecla Windows sozinha abre a busca da Ilhota (no lugar do menu Iniciar).
// Win + outra tecla (Win+E, Win+D, Win+Shift+S...) continua funcionando normal.
// O gancho de teclado roda numa linha só dele: se a interface engasgar, o teclado do PC não sente.
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Ilhota.Sistema;

static class Tecla
{
    delegate IntPtr HookProc(int codigo, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int tipo, HookProc f, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint min, uint max);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string nome);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint msg; public IntPtr w, l; public uint t; public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct KBD { public uint vk, scan, flags, time; public IntPtr extra; }

    const int WH_KEYBOARD_LL = 13;
    const uint LLKHF_INJECTED = 0x10;
    static HookProc proc;
    static IntPtr gancho;
    static uint linha;
    static bool winApertada, outraTecla;
    static Action abrir = () => { };
    public static bool Ligada = true;

    public static void Comecar(Action aoApertar)
    {
        abrir = aoApertar;
        var t = new Thread(Rodar) { IsBackground = true, Name = "Tecla Windows" };
        t.Start();
    }

    static void Rodar()
    {
        linha = GetCurrentThreadId();
        proc = Gancho;
        using (var p = Process.GetCurrentProcess())
            gancho = SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(p.MainModule!.ModuleName), 0);
        if (gancho == IntPtr.Zero) { Dados.Log("tecla Windows: não consegui ligar o gancho"); return; }
        while (GetMessage(out var m, IntPtr.Zero, 0, 0) > 0) { }
        UnhookWindowsHookEx(gancho);
    }

    public static void Parar() { if (linha != 0) PostThreadMessage(linha, 0x0012, IntPtr.Zero, IntPtr.Zero); } // WM_QUIT

    static IntPtr Gancho(int codigo, IntPtr w, IntPtr l)
    {
        if (codigo >= 0 && Ligada)
        {
            var k = Marshal.PtrToStructure<KBD>(l);
            bool desce = w == (IntPtr)0x100 || w == (IntPtr)0x104, sobe = w == (IntPtr)0x101 || w == (IntPtr)0x105;
            bool win = k.vk == 0x5B || k.vk == 0x5C;
            if ((k.flags & LLKHF_INJECTED) == 0)
            {
                if (win && desce) { if (!winApertada) { winApertada = true; outraTecla = false; } }
                else if (!win && desce && winApertada) outraTecla = true;
                else if (win && sobe && winApertada)
                {
                    winApertada = false;
                    if (!outraTecla)
                    {
                        // Uma tecla "vazia" antes de soltar o Win: o Windows entende como combinação e não abre o Iniciar
                        keybd_event(0xE8, 0, 0, IntPtr.Zero); keybd_event(0xE8, 0, 2, IntPtr.Zero);
                        ThreadPool.QueueUserWorkItem(_ => abrir());
                    }
                }
            }
        }
        return CallNextHookEx(gancho, codigo, w, l);
    }
}
