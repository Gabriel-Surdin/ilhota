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

    // ---------- 0.28: Alt+Tab. O gancho só decide se a tecla é nossa (na hora) e avisa; quem escolhe a janela é o Gerente.
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    public static volatile bool PodeTrocar; // desligado nos ajustes ou com algo em tela cheia: fica o Alt+Tab do Windows
    public static Action<string> Troca = _ => { };
    static volatile bool trocando;
    public static void PararTroca() => trocando = false;
    public static bool AltApertado => (GetAsyncKeyState(0x12) & 0x8000) != 0;
    static void Avisar(string o) => ThreadPool.QueueUserWorkItem(_ => Troca(o));
    // true = a tecla é da troca e não chega em mais ninguém
    static bool GanchoTroca(KBD k, bool desce, bool sobe)
    {
        const uint TAB = 0x09, ESC = 0x1B;
        if (k.vk == TAB && desce && (k.flags & 0x20) != 0 && (trocando || PodeTrocar) && (GetAsyncKeyState(0x11) & 0x8000) == 0)
        {
            trocando = true; Avisar((GetAsyncKeyState(0x10) & 0x8000) != 0 ? "anterior" : "proxima"); return true;
        }
        if (!trocando) return false;
        if (sobe && k.vk is 0x12 or 0xA4 or 0xA5)
        {
            // sem isto o programa da frente recebia um Alt sozinho e abria o menu dele
            trocando = false; keybd_event(0xE8, 0, 0, IntPtr.Zero); keybd_event(0xE8, 0, 2, IntPtr.Zero); Avisar("ok"); return false;
        }
        string o = k.vk switch { TAB => "", ESC => "cancela", 0x25 => "anterior", 0x27 => "proxima", 0x26 => "cima", 0x28 => "baixo", _ => null };
        if (o == null) return false;
        if (desce && o != "") { if (k.vk == ESC) { trocando = false; keybd_event(0xE8, 0, 0, IntPtr.Zero); keybd_event(0xE8, 0, 2, IntPtr.Zero); } Avisar(o); }
        return true;
    }

    // ---------- 0.28: teclas que a Ilhota atende no lugar do Windows (ver GerenteTrocas). A mesma regra: decide na hora e avisa.
    public static volatile bool PodeVolume, PodePrint, PodePrintTecla, PodeColar, PodeEncaixe, PodeExplorador;
    public static Action<string> Atalho = _ => { };
    static uint engolida; // a tecla que desceu com a gente também sobe com a gente
    static bool Apertada(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;
    static bool GanchoAtalho(KBD k, bool desce, bool sobe)
    {
        if (sobe && k.vk == engolida) { engolida = 0; return true; }
        if (!desce) return false;
        bool shift = Apertada(0x10), ctrl = Apertada(0x11), alt = Apertada(0x12), win = Apertada(0x5B) || Apertada(0x5C);
        string o = null;
        if (k.vk is 0xAD or 0xAE or 0xAF)
        {
            if (PodeVolume && !ctrl && !alt && !win) o = k.vk == 0xAD ? "mudo" : (shift ? "brilho" : "volume") + (k.vk == 0xAF ? "+" : "-");
        }
        else if (k.vk == 0x2C) { if (PodePrintTecla && !ctrl && !alt && !win && !shift) o = "print"; }
        else if (win && !ctrl && !alt)
        {
            if (k.vk == 0x53 && shift && PodePrint) o = "print";
            else if (!shift) o = k.vk switch { 0x56 when PodeColar => "colar", 0x5A when PodeEncaixe => "encaixe", 0x45 when PodeExplorador => "explorador", _ => null };
        }
        if (o == null) return false;
        // segurando: só o volume e o brilho repetem
        bool repete = engolida == k.vk; engolida = k.vk;
        if (!repete || o[^1] is '+' or '-') { var oo = o; ThreadPool.QueueUserWorkItem(_ => Atalho(oo)); }
        // o Windows não viu a letra: sem isto, soltar o Win abriria o menu Iniciar
        if (win && !repete) { outraTecla = true; keybd_event(0xE8, 0, 0, IntPtr.Zero); keybd_event(0xE8, 0, 2, IntPtr.Zero); }
        return true;
    }
    public static void CtrlV() { keybd_event(0x11, 0, 0, IntPtr.Zero); keybd_event(0x56, 0, 0, IntPtr.Zero); keybd_event(0x56, 0, 2, IntPtr.Zero); keybd_event(0x11, 0, 2, IntPtr.Zero); }

    public static void Parar() { if (linha != 0) PostThreadMessage(linha, 0x0012, IntPtr.Zero, IntPtr.Zero); } // WM_QUIT

    static IntPtr Gancho(int codigo, IntPtr w, IntPtr l)
    {
        if (codigo < 0) return CallNextHookEx(gancho, codigo, w, l);
        var k = Marshal.PtrToStructure<KBD>(l);
        bool desce = w == (IntPtr)0x100 || w == (IntPtr)0x104, sobe = w == (IntPtr)0x101 || w == (IntPtr)0x105;
        if (k.vk != 0xE8 && GanchoTroca(k, desce, sobe)) return (IntPtr)1;
        if (k.vk != 0xE8 && GanchoAtalho(k, desce, sobe)) return (IntPtr)1;
        if (Ligada)
        {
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
