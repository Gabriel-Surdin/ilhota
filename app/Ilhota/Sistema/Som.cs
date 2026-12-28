// Som (Core Audio do Windows): volume e mudo da saída atual, lista de saídas (fone, caixas, TV) e troca,
// volume de cada app.
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Ilhota.Sistema;

[StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public int pid; }
[StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort vt; public ushort r1, r2, r3; public IntPtr p; public IntPtr p2; }

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceEnumerator
{
    [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
    [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient c);
    [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient c);
}

[ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMNotificationClient
{
    void OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, int estado);
    void OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
    void OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
    void OnDefaultDeviceChanged(int fluxo, int papel, [MarshalAs(UnmanagedType.LPWStr)] string id);
    void OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PROPERTYKEY k);
}

[ComVisible(true)]
sealed class AvisoSom : IMMNotificationClient
{
    public volatile bool Mudou;
    public void OnDeviceStateChanged(string id, int estado) => Mudou = true;
    public void OnDeviceAdded(string id) => Mudou = true;
    public void OnDeviceRemoved(string id) => Mudou = true;
    public void OnDefaultDeviceChanged(int fluxo, int papel, string id) { if (fluxo == 0) Mudou = true; }
    public void OnPropertyValueChanged(string id, PROPERTYKEY k) { }
}

[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDeviceCollection
{
    [PreserveSig] int GetCount(out uint n);
    [PreserveSig] int Item(uint i, out IMMDevice device);
}

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMMDevice
{
    [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
    [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
}

[ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPropertyStore
{
    [PreserveSig] int GetCount(out uint n);
    [PreserveSig] int GetAt(uint i, out PROPERTYKEY k);
    [PreserveSig] int GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
}

[ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolumeCallback { [PreserveSig] int OnNotify(IntPtr dados); }
[ComVisible(true)] sealed class AvisoVolume : IAudioEndpointVolumeCallback { public int OnNotify(IntPtr dados) { Som.VolumeMudou(); return 0; } }

[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioEndpointVolume
{
    [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback p);
    [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback p);
    [PreserveSig] int GetChannelCount(out uint n);
    [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid ctx);
    [PreserveSig] int SetMasterVolumeLevelScalar(float v, ref Guid ctx);
    [PreserveSig] int GetMasterVolumeLevel(out float db);
    [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
    [PreserveSig] int SetChannelVolumeLevel(uint c, float db, ref Guid ctx);
    [PreserveSig] int SetChannelVolumeLevelScalar(uint c, float v, ref Guid ctx);
    [PreserveSig] int GetChannelVolumeLevel(uint c, out float db);
    [PreserveSig] int GetChannelVolumeLevelScalar(uint c, out float v);
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mudo, ref Guid ctx);
    [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mudo);
}

// Trocar a saída padrão: interface não documentada que o próprio Windows usa.
[ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPolicyConfig
{
    [PreserveSig] int GetMixFormat(); [PreserveSig] int GetDeviceFormat(); [PreserveSig] int ResetDeviceFormat();
    [PreserveSig] int SetDeviceFormat(); [PreserveSig] int GetProcessingPeriod(); [PreserveSig] int SetProcessingPeriod();
    [PreserveSig] int GetShareMode(); [PreserveSig] int SetShareMode(); [PreserveSig] int GetPropertyValue(); [PreserveSig] int SetPropertyValue();
    [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
}

[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionManager2
{
    [PreserveSig] int GetAudioSessionControl(IntPtr a, int b, out IntPtr c);
    [PreserveSig] int GetSimpleAudioVolume(IntPtr a, int b, out IntPtr c);
    [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e);
}

[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionEnumerator
{
    [PreserveSig] int GetCount(out int n);
    [PreserveSig] int GetSession(int i, out IAudioSessionControl2 s);
}

[ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioSessionControl2
{
    [PreserveSig] int GetState(out int estado);
    [PreserveSig] int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string nome);
    [PreserveSig] int SetDisplayName(); [PreserveSig] int GetIconPath(); [PreserveSig] int SetIconPath();
    [PreserveSig] int GetGroupingParam(); [PreserveSig] int SetGroupingParam();
    [PreserveSig] int RegisterAudioSessionNotification(); [PreserveSig] int UnregisterAudioSessionNotification();
    [PreserveSig] int GetSessionIdentifier(); [PreserveSig] int GetSessionInstanceIdentifier();
    [PreserveSig] int GetProcessId(out uint pid);
    [PreserveSig] int IsSystemSoundsSession();
}

[ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISimpleAudioVolume
{
    [PreserveSig] int SetMasterVolume(float v, ref Guid ctx);
    [PreserveSig] int GetMasterVolume(out float v);
    [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mudo, ref Guid ctx);
    [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mudo);
}

static class Som
{
    static readonly object trava = new();
    static IMMDeviceEnumerator en;
    static IAudioEndpointVolume vol;
    static AvisoSom aviso;
    static string idAtual = "", nomeAtual = "";
    // avisa quando o volume geral muda, venha de onde vier (fone, teclado, outro programa)
    static readonly AvisoVolume avisoVolume = new(); static long mudouEm = -100000; public static long MudouEm => Interlocked.Read(ref mudouEm); public static Action MudouVolume;
    public static void VolumeMudou() { Interlocked.Exchange(ref mudouEm, Environment.TickCount64); try { MudouVolume?.Invoke(); } catch { } }
    public static void Acompanhar() { lock (trava) { if (vol == null || aviso == null || aviso.Mudou) Conferir(); } }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);

    static IMMDeviceEnumerator En()
    {
        if (en == null)
        {
            en = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
            try { aviso = new AvisoSom(); en.RegisterEndpointNotificationCallback(aviso); } catch (Exception e) { Dados.Log("aviso de som: " + e.Message); }
        }
        return en;
    }

    static string Nome(IMMDevice d) => Nome(d, "a45c254e-df1c-4efd-8020-67d146a850e0", 14); // "Fones de ouvido (JBL)"
    static string Nome(IMMDevice d, string fmt, int pid)
    {
        try
        {
            if (d.OpenPropertyStore(0, out var ps) != 0 || ps == null) return "";
            var k = new PROPERTYKEY { fmtid = new Guid(fmt), pid = pid };
            if (ps.GetValue(ref k, out var v) != 0) return "";
            string s = v.vt == 31 ? Marshal.PtrToStringUni(v.p) : "";
            PropVariantClear(ref v);
            Marshal.ReleaseComObject(ps);
            return s ?? "";
        }
        catch { return ""; }
    }

    static void Conferir()
    {
        if (aviso != null && aviso.Mudou) { aviso.Mudou = false; vol = null; }
        try
        {
            if (En().GetDefaultAudioEndpoint(0, 1, out var d) != 0 || d == null) { vol = null; idAtual = ""; nomeAtual = ""; return; }
            d.GetId(out string id);
            if (id != idAtual || vol == null)
            {
                var iid = typeof(IAudioEndpointVolume).GUID;
                d.Activate(ref iid, 23, IntPtr.Zero, out object o);
                if (vol != null) try { vol.UnregisterControlChangeNotify(avisoVolume); Marshal.ReleaseComObject(vol); } catch { }
                vol = (IAudioEndpointVolume)o; try { vol.RegisterControlChangeNotify(avisoVolume); } catch { } idAtual = id; nomeAtual = Nome(d);
            }
            Marshal.ReleaseComObject(d);
        }
        catch (Exception e) { vol = null; Dados.Log("som: " + e.Message); }
    }

    public static Dictionary<string, object> Estado()
    {
        lock (trava)
        {
            Conferir();
            if (vol == null) return null;
            try
            {
                vol.GetMasterVolumeLevelScalar(out float v); vol.GetMute(out bool m);
                return new() { ["v"] = (int)Math.Round(v * 100), ["mudo"] = m, ["saida"] = nomeAtual };
            }
            catch { vol = null; return null; }
        }
    }

    public static void Volume(int v)
    {
        lock (trava)
        {
            Conferir(); if (vol == null) return;
            var g = Guid.Empty;
            try { vol.SetMasterVolumeLevelScalar(Math.Clamp(v, 0, 100) / 100f, ref g); if (v > 0) vol.SetMute(false, ref g); } catch { }
        }
    }

    public static void AlternarMudo()
    {
        lock (trava)
        {
            Conferir(); if (vol == null) return;
            var g = Guid.Empty;
            try { vol.GetMute(out bool m); vol.SetMute(!m, ref g); } catch { }
        }
    }

    public static List<Dictionary<string, object>> Saidas()
    {
        var l = new List<Dictionary<string, object>>();
        lock (trava)
        {
            try
            {
                Conferir();
                if (En().EnumAudioEndpoints(0, 1, out var c) != 0 || c == null) return l; // saídas ativas
                c.GetCount(out uint n);
                for (uint i = 0; i < n; i++)
                {
                    if (c.Item(i, out var d) != 0 || d == null) continue;
                    d.GetId(out string id);
                    string nome = Nome(d), b = nome.ToLowerInvariant();
                    string tipo = (b.Contains("fone") || b.Contains("headphone") || b.Contains("headset")) ? "fone"
                        : (b.Contains("hdmi") || b.Contains("tv") || b.Contains("nvidia") || b.Contains("display") || b.Contains("monitor")) ? "tv" : "caixa";
                    l.Add(new() { ["id"] = id, ["nome"] = nome, ["tipo"] = tipo, ["padrao"] = id == idAtual });
                    Marshal.ReleaseComObject(d);
                }
                Marshal.ReleaseComObject(c);
            }
            catch (Exception e) { Dados.Log("saídas: " + e.Message); }
        }
        return l;
    }

    public static void UsarSaida(string id)
    {
        lock (trava)
        {
            try
            {
                var pc = (IPolicyConfig)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9"))!)!;
                pc.SetDefaultEndpoint(id, 0); pc.SetDefaultEndpoint(id, 1); pc.SetDefaultEndpoint(id, 2);
                Marshal.ReleaseComObject(pc);
                vol = null; Conferir();
            }
            catch (Exception e) { Dados.Log("usar saída: " + e.Message); }
        }
    }

    // ---------- volume de cada app
    static readonly Dictionary<string, string> icones = new();

    // 0.22.7: o som dos sites da ilha sai pelo navegador interno e aparecia como "Microsoft Edge WebView2". O dos outros
    // programas que usam o mesmo navegador continua separado.
    static string IdDoApp(Process p, HashSet<uint> nossos) =>
        p.Id == Environment.ProcessId || (p.ProcessName.Equals(Processos.WebView, StringComparison.OrdinalIgnoreCase) && nossos.Contains((uint)p.Id)) ? "Ilhota" : p.ProcessName;

    static void CadaSessao(Action<string, ISimpleAudioVolume> f, bool soTocando = false)
    {
        if (En().GetDefaultAudioEndpoint(0, 1, out var d) != 0 || d == null) return;
        var iid = typeof(IAudioSessionManager2).GUID;
        d.Activate(ref iid, 23, IntPtr.Zero, out object o);
        var mgr = (IAudioSessionManager2)o;
        if (mgr.GetSessionEnumerator(out var lista) == 0 && lista != null)
        {
            lista.GetCount(out int n);
            for (int i = 0; i < n; i++)
            {
                if (lista.GetSession(i, out var s) != 0 || s == null) continue;
                try
                {
                    s.GetState(out int estado); if (estado == 2 || (soTocando && estado != 1)) continue; // expirada
                    s.GetProcessId(out uint pid);
                    string chave = s.IsSystemSoundsSession() == 0 ? "sistema" : "pid" + pid;
                    f(chave, (ISimpleAudioVolume)s);
                }
                catch { }
                finally { Marshal.ReleaseComObject(s); }
            }
            Marshal.ReleaseComObject(lista);
        }
        Marshal.ReleaseComObject(mgr); Marshal.ReleaseComObject(d);
    }

    // 0.27: programas feitos com o navegador interno da Microsoft (o Covil, por exemplo) aparecem nos controles de mídia
    // como "Edge". Quem está mesmo com som saindo agora: o programa que abriu aquele navegador. edge = o Edge de verdade.
    public static (List<string> donos, bool edge) SomDeNavegador()
    {
        var donos = new List<string>(); bool edge = false;
        lock (trava)
        {
            try
            {
                var nossos = Processos.Nossos(); var pais = new Dictionary<uint, uint>();
                foreach (var (pid, pai) in AltTab.Pais()) pais[pid] = pai;
                CadaSessao((chave, _) =>
                {
                    if (chave == "sistema") return;
                    uint pid = uint.Parse(chave[3..]); if (nossos.Contains(pid)) return;
                    string nome = NomeDe(pid);
                    if (nome == "msedge") { edge = true; return; }
                    for (int i = 0; i < 6 && nome == Processos.WebView.ToLowerInvariant() && pais.TryGetValue(pid, out var pai); i++) { pid = pai; nome = NomeDe(pid); }
                    if (nome == "" || nome == Processos.WebView.ToLowerInvariant() || chave == "pid" + pid) return;
                    string c = Processos.Caminho((int)pid); if (!string.IsNullOrEmpty(c) && !donos.Contains(c)) donos.Add(c);
                }, true);
            }
            catch (Exception e) { Dados.Log("som de navegador: " + e.Message); }
        }
        return (donos, edge);
    }
    static string NomeDe(uint pid) { try { using var p = Process.GetProcessById((int)pid); return p.ProcessName.ToLowerInvariant(); } catch { return ""; } }

    public static List<Dictionary<string, object>> Apps()
    {
        var porId = new Dictionary<string, Dictionary<string, object>>();
        var r = new List<Dictionary<string, object>>();
        lock (trava)
        {
            try
            {
                var nossos = Processos.Nossos();
                CadaSessao((chave, v) =>
                {
                    v.GetMasterVolume(out float vv); v.GetMute(out bool mudo);
                    string id, nome, icone = "";
                    if (chave == "sistema") { id = "sistema"; nome = "Sons do Windows"; }
                    else
                    {
                        try
                        {
                            using var p = Process.GetProcessById(int.Parse(chave[3..]));
                            id = IdDoApp(p, nossos);
                            string caminho = id == "Ilhota" ? Environment.ProcessPath ?? "" : Processos.Caminho(p.Id);
                            nome = id == "Ilhota" ? id : caminho != "" ? Processos.Descricao(caminho) : "";
                            if (nome == "") nome = p.ProcessName;
                            icone = Icone(caminho);
                        }
                        catch { return; }
                    }
                    if (porId.TryGetValue(id, out var it)) { if (!mudo) it["mudo"] = false; return; }
                    it = new() { ["id"] = id, ["nome"] = nome, ["icone"] = icone, ["v"] = (int)Math.Round(vv * 100), ["mudo"] = mudo };
                    porId[id] = it; r.Add(it);
                });
            }
            catch (Exception e) { Dados.Log("apps de som: " + e.Message); }
        }
        r.Sort((a, b) => ((string)a["id"] == "sistema" ? 1 : 0) - ((string)b["id"] == "sistema" ? 1 : 0));
        return r;
    }

    public static string Icone(string caminho)
    {
        if (string.IsNullOrEmpty(caminho)) return "";
        string chave = Indice.Carimbo(caminho); // app atualizado: ícone lido de novo
        lock (icones)
        {
            if (icones.TryGetValue(chave, out var r)) return r;
            r = "";
            try
            {
                using var ic = Icon.ExtractAssociatedIcon(caminho);
                using var bmp = ic!.ToBitmap();
                using var ms = new MemoryStream();
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                r = "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
            }
            catch { }
            icones[chave] = r;
            return r;
        }
    }

    static bool Bate(string id, string chave, HashSet<uint> nossos)
    {
        if (chave == "sistema") return id == "sistema";
        try { using var p = Process.GetProcessById(int.Parse(chave[3..])); return IdDoApp(p, nossos) == id; } catch { return false; }
    }

    public static void AppVolume(string id, int v)
    {
        var g = Guid.Empty;
        lock (trava) { try { var nossos = Processos.Nossos(); CadaSessao((chave, sv) => { if (Bate(id, chave, nossos)) { sv.SetMasterVolume(Math.Clamp(v, 0, 100) / 100f, ref g); if (v > 0) sv.SetMute(false, ref g); } }); } catch { } }
    }

    public static void AppMudo(string id)
    {
        var g = Guid.Empty; int novo = -1;
        lock (trava)
        {
            try
            {
                var nossos = Processos.Nossos();
                CadaSessao((chave, sv) =>
                {
                    if (!Bate(id, chave, nossos)) return;
                    if (novo < 0) { sv.GetMute(out bool m); novo = m ? 0 : 1; }
                    sv.SetMute(novo == 1, ref g);
                });
            }
            catch { }
        }
    }
}
