// "Mais opções": o menu de botão direito do próprio Windows, com o que os outros programas puseram nele (7-Zip, antivírus…).
using System.Runtime.InteropServices;
using System.Text;

namespace Ilhota.Sistema;

static class MenuDoWindows
{
    [ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellFolder
    {
        [PreserveSig] int ParseDisplayName(IntPtr h, IntPtr b, [MarshalAs(UnmanagedType.LPWStr)] string n, IntPtr e, out IntPtr pidl, IntPtr a);
        [PreserveSig] int EnumObjects(IntPtr h, uint f, out IntPtr e); [PreserveSig] int BindToObject(IntPtr p, IntPtr b, ref Guid r, out IntPtr v); [PreserveSig] int BindToStorage(IntPtr p, IntPtr b, ref Guid r, out IntPtr v);
        [PreserveSig] int CompareIDs(IntPtr l, IntPtr a, IntPtr b); [PreserveSig] int CreateViewObject(IntPtr h, ref Guid r, out IntPtr v); [PreserveSig] int GetAttributesOf(uint n, IntPtr a, ref uint f);
        [PreserveSig] int GetUIObjectOf(IntPtr h, uint n, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] a, ref Guid r, IntPtr z, out IntPtr v);
    }
    [ComImport, Guid("000214e4-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IContextMenu
    {
        [PreserveSig] int QueryContextMenu(IntPtr m, uint i, uint a, uint z, uint f); [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFOEX c); [PreserveSig] int GetCommandString(UIntPtr id, uint t, IntPtr r, [Out] byte[] s, uint n);
    }
    [ComImport, Guid("bcfce0a0-ec17-11d0-8d10-00a0c90f2719"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IContextMenu3
    {
        [PreserveSig] int QueryContextMenu(IntPtr m, uint i, uint a, uint z, uint f); [PreserveSig] int InvokeCommand(ref CMINVOKECOMMANDINFOEX c); [PreserveSig] int GetCommandString(UIntPtr id, uint t, IntPtr r, [Out] byte[] s, uint n);
        [PreserveSig] int HandleMenuMsg(uint m, IntPtr w, IntPtr l); [PreserveSig] int HandleMenuMsg2(uint m, IntPtr w, IntPtr l, out IntPtr r);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct CMINVOKECOMMANDINFOEX { public int cbSize; public uint fMask; public IntPtr hwnd, lpVerb, lpParameters, lpDirectory; public int nShow; public uint dwHotKey; public IntPtr hIcon, lpTitle, lpVerbW, lpParametersW, lpDirectoryW, lpTitleW; public Nativo.POINT ptInvoke; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHELLEXECUTEINFO { public int cbSize; public uint fMask; public IntPtr hwnd; public string lpVerb, lpFile, lpParameters, lpDirectory; public int nShow; public IntPtr hInstApp, lpIDList; public string lpClass; public IntPtr hkeyClass; public uint dwHotKey; public IntPtr hIcon, hProcess; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool ShellExecuteEx(ref SHELLEXECUTEINFO i);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHParseDisplayName(string n, IntPtr b, out IntPtr pidl, uint a, out uint f);
    [DllImport("shell32.dll")] static extern int SHBindToParent(IntPtr p, ref Guid r, [MarshalAs(UnmanagedType.Interface)] out IShellFolder v, out IntPtr ultimo);
    [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu(); [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr m); [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr m);
    [DllImport("user32.dll")] static extern int TrackPopupMenuEx(IntPtr m, uint f, int x, int y, IntPtr h, IntPtr p);

    static IContextMenu3 atual;
    public static bool Mostrar(Form dono, string[] itens, Point onde, out bool renomear)
    {
        renomear = false; var pidls = new List<IntPtr>(); var filhos = new List<IntPtr>(); IShellFolder pasta = null; IntPtr menu = IntPtr.Zero;
        try
        {
            var gf = typeof(IShellFolder).GUID;
            foreach (var p in itens) { if (SHParseDisplayName(p, IntPtr.Zero, out var id, 0, out _) != 0) continue; pidls.Add(id); if (SHBindToParent(id, ref gf, out var f, out var ult) != 0) continue; pasta ??= f; filhos.Add(ult); }
            if (pasta == null || filhos.Count == 0) return false;
            var gc = typeof(IContextMenu).GUID; if (pasta.GetUIObjectOf(dono.Handle, (uint)filhos.Count, filhos.ToArray(), ref gc, IntPtr.Zero, out var pcm) != 0) return false;
            var o = Marshal.GetObjectForIUnknown(pcm); Marshal.Release(pcm); var cm = (IContextMenu)o; atual = o as IContextMenu3;
            menu = CreatePopupMenu(); if (cm.QueryContextMenu(menu, 0, 1, 0x7FFF, 0x10) < 0 || GetMenuItemCount(menu) == 0) return false; // 0x10: pode renomear
            Nativo.SetForegroundWindow(dono.Handle); int c = TrackPopupMenuEx(menu, 0x100, onde.X, onde.Y, dono.Handle, IntPtr.Zero); if (c <= 0) return true;
            var nome = new byte[260]; if (cm.GetCommandString((UIntPtr)(uint)(c - 1), 4, IntPtr.Zero, nome, 130) == 0 && Encoding.Unicode.GetString(nome).TrimEnd('\0').Split('\0')[0] == "rename") { renomear = true; return true; }
            var i = new CMINVOKECOMMANDINFOEX { cbSize = Marshal.SizeOf<CMINVOKECOMMANDINFOEX>(), fMask = 0x4000 | 0x20000000, hwnd = dono.Handle, lpVerb = (IntPtr)(c - 1), lpVerbW = (IntPtr)(c - 1), nShow = 1, ptInvoke = new Nativo.POINT { X = onde.X, Y = onde.Y } };
            cm.InvokeCommand(ref i); return true;
        }
        catch (Exception e) { Dados.Log("menu do Windows: " + e.Message); return false; }
        finally { atual = null; if (menu != IntPtr.Zero) DestroyMenu(menu); foreach (var p in pidls) Marshal.FreeCoTaskMem(p); }
    }
    // os submenus (Enviar para, Abrir com) só se enchem se a janela repassar estas mensagens
    public static bool Repassar(ref Message m)
    {
        if (atual == null || m.Msg is not (0x117 or 0x2B or 0x2C or 0x120)) return false;
        try { if (atual.HandleMenuMsg2((uint)m.Msg, m.WParam, m.LParam, out var r) == 0) { m.Result = r; return true; } } catch { } return false;
    }
    public static void Propriedades(IntPtr h, string p) { var i = new SHELLEXECUTEINFO { cbSize = Marshal.SizeOf<SHELLEXECUTEINFO>(), fMask = 0xC, hwnd = h, lpVerb = "properties", lpFile = p, nShow = 1 }; ShellExecuteEx(ref i); }
}
