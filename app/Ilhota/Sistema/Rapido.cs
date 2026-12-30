// Brilho dos monitores (pelo cabo, DDC/CI), Wi-Fi/rede, Bluetooth, modo noturno e não perturbe.
using System.Runtime.InteropServices;
using Windows.Devices.Radios;
using Windows.Networking.Connectivity;

namespace Ilhota.Sistema;

static class Brilho
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct PHYSICAL_MONITOR { public IntPtr h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string desc; }
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr mon, out uint n);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr mon, uint n, [Out] PHYSICAL_MONITOR[] arr);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint n, PHYSICAL_MONITOR[] arr);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr h, out uint min, out uint cur, out uint max);
    [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr h, uint v);
    [StructLayout(LayoutKind.Sequential)] struct PT { public int x, y; }
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(PT p, uint flags);
    static readonly object trava = new();

    static T ComMonitor<T>(Screen tela, Func<IntPtr, T> f, T padrao)
    {
        lock (trava)
        {
            var c = new PT { x = tela.Bounds.Left + tela.Bounds.Width / 2, y = tela.Bounds.Top + tela.Bounds.Height / 2 };
            IntPtr mon = MonitorFromPoint(c, 2);
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(mon, out uint n) || n == 0) return padrao;
            var arr = new PHYSICAL_MONITOR[n];
            if (!GetPhysicalMonitorsFromHMONITOR(mon, n, arr)) return padrao;
            try { return f(arr[0].h); } finally { DestroyPhysicalMonitors(n, arr); }
        }
    }

    // Um item por monitor: v = 0-100, ou -1 se o monitor não aceita (DDC/CI desligado no menu dele)
    public static List<Dictionary<string, object>> Listar()
    {
        var l = new List<Dictionary<string, object>>();
        var telas = Screen.AllScreens.OrderBy(s => s.Bounds.Left).ToArray();
        for (int i = 0; i < telas.Length; i++)
        {
            int v = ComMonitor(telas[i], h =>
            {
                if (!GetMonitorBrightness(h, out uint min, out uint cur, out uint max) || max <= min) return -1;
                return (int)Math.Round((cur - min) * 100.0 / (max - min));
            }, -1);
            l.Add(new() { ["i"] = i, ["nome"] = telas.Length > 1 ? (telas[i].Primary ? "Monitor principal" : "Monitor " + (i + 1)) : "Monitor", ["v"] = v });
        }
        return l;
    }

    public static void Definir(int i, int v)
    {
        var telas = Screen.AllScreens.OrderBy(s => s.Bounds.Left).ToArray();
        if (i < 0 || i >= telas.Length) return;
        ComMonitor(telas[i], h =>
        {
            if (!GetMonitorBrightness(h, out uint min, out _, out uint max) || max <= min) return false;
            return SetMonitorBrightness(h, (uint)(min + (max - min) * Math.Clamp(v, 0, 100) / 100));
        }, false);
    }
}

static class Rapido
{
    // ---------- rede
    public static Dictionary<string, object> Rede()
    {
        try
        {
            var p = NetworkInformation.GetInternetConnectionProfile();
            bool placa = WifiRedes.TemPlaca();
            if (p == null) return new() { ["tipo"] = "nada", ["nome"] = "Sem conexão", ["internet"] = false, ["temWifi"] = placa };
            bool wifi = p.IsWlanConnectionProfile;
            bool internet = p.GetNetworkConnectivityLevel() == NetworkConnectivityLevel.InternetAccess;
            return new() { ["tipo"] = wifi ? "wifi" : "cabo", ["sinal"] = wifi ? p.GetSignalBars() ?? -1 : -1, ["nome"] = wifi ? p.ProfileName : "Cabo", ["internet"] = internet, ["temWifi"] = placa || wifi };
        }
        catch (Exception e) { Dados.Log("rede: " + e.Message); return new() { ["tipo"] = "nada", ["nome"] = "", ["internet"] = false }; }
    }

    // ---------- Bluetooth (o mesmo botão do Windows). 1 ligado, 0 desligado, -1 sem Bluetooth
    static async Task<Radio> RadioBt()
    {
        try { await Radio.RequestAccessAsync(); } catch { }
        foreach (var r in await Radio.GetRadiosAsync()) if (r.Kind == RadioKind.Bluetooth) return r;
        return null;
    }

    public static async Task<int> Bluetooth()
    {
        try { var r = await RadioBt(); return r == null ? -1 : r.State == RadioState.On ? 1 : 0; }
        catch (Exception e) { Dados.Log("bluetooth: " + e.Message); return -1; }
    }

    public static async Task<bool> DefinirBluetooth(bool ligar)
    {
        try { var r = await RadioBt(); return r != null && await r.SetStateAsync(ligar ? RadioState.On : RadioState.Off) == RadioAccessStatus.Allowed; }
        catch (Exception e) { Dados.Log("bluetooth: " + e.Message); return false; }
    }

    // ---------- modo noturno: registro binário que o próprio botão do Windows altera
    const string NOTURNO = @"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\default$windows.data.bluelightreduction.bluelightreductionstate\windows.data.bluelightreduction.bluelightreductionstate";
    static byte[] DadosNoturno() { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(NOTURNO); return k?.GetValue("Data") as byte[]; }

    public static int Noturno()
    {
        try
        {
            var d = DadosNoturno(); if (d == null || d.Length < 25) return -1;
            if (d[18] == 0x15) return (d[22] == 0x00 && d[23] == 0x10 && d[24] == 0x00) ? 1 : 0;
            return d[18] == 0x13 ? 0 : -1;
        }
        catch { return -1; }
    }

    public static bool DefinirNoturno(bool ligar)
    {
        try
        {
            var d = DadosNoturno(); if (d == null || d.Length < 25) return false;
            if (d[18] != 0x15 && d[18] != 0x13) return false;
            bool ligado = d[18] == 0x15;
            if (ligado == ligar) return true;
            byte[] n;
            if (ligar)
            {
                n = new byte[d.Length + 2];
                Array.Copy(d, 0, n, 0, 22);
                n[18] = 0x15; n[22] = 0x00; n[23] = 0x10; n[24] = 0x00;
                Array.Copy(d, 23, n, 25, d.Length - 23);
            }
            else
            {
                n = new byte[d.Length - 2];
                Array.Copy(d, 0, n, 0, 22);
                n[18] = 0x13; n[22] = 0x00;
                Array.Copy(d, 25, n, 23, d.Length - 25);
            }
            for (int i = 10; i < 15; i++) { if (n[i] != 0xff) { n[i]++; break; } } // carimbo: o Windows só aplica se mudar
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(NOTURNO, true);
            k!.SetValue("Data", n, Microsoft.Win32.RegistryValueKind.Binary);
            return true;
        }
        catch (Exception e) { Dados.Log("noturno: " + e.Message); return false; }
    }

    // ---------- não perturbe (aviso interno do Windows; se não pegar, a página oferece abrir o ajuste)
    [DllImport("ntdll.dll")] static extern int NtQueryWnfStateData(ref ulong nome, IntPtr tipo, IntPtr escopo, out uint carimbo, byte[] buf, ref uint tam);
    [DllImport("ntdll.dll")] static extern int NtUpdateWnfStateData(ref ulong nome, byte[] buf, uint tam, IntPtr tipo, IntPtr escopo, uint carimbo, uint conferir);
    const ulong SILENCIO = 0x0D83063EA3BF1C75; // WNF_SHEL_QUIETHOURS_ACTIVE_PROFILE_CHANGED

    public static int NaoPerturbe()
    {
        try { ulong n = SILENCIO; var b = new byte[4]; uint t = 4; if (NtQueryWnfStateData(ref n, IntPtr.Zero, IntPtr.Zero, out _, b, ref t) < 0) return -1; return BitConverter.ToInt32(b, 0) != 0 ? 1 : 0; }
        catch { return -1; }
    }

    public static bool DefinirNaoPerturbe(bool ligar)
    {
        try
        {
            ulong n = SILENCIO; var b = BitConverter.GetBytes(ligar ? 1 : 0);
            if (NtUpdateWnfStateData(ref n, b, 4, IntPtr.Zero, IntPtr.Zero, 0, 0) < 0) return false;
            Thread.Sleep(400);
            return NaoPerturbe() == (ligar ? 1 : 0);
        }
        catch { return false; }
    }
}
