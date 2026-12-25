// Conectar/desconectar fone e caixa Bluetooth do mesmo jeito que o "Conectar" do Windows: pelo sistema de som,
// pedindo ao driver de áudio Bluetooth para religar (KSPROPERTY_ONESHOT_RECONNECT) ou desligar (…_DISCONNECT).
// Acha o aparelho pelo endereço Bluetooth que aparece no identificador do driver (BTHENUM…&<endereço>_…).
using System.Runtime.InteropServices;

namespace Ilhota.Sistema;

[ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDeviceTopology
{
    [PreserveSig] int GetConnectorCount(out uint n);
    [PreserveSig] int GetConnector(uint i, out IConnector c);
}

[ComImport, Guid("9c2c4058-23f5-41de-877a-df3af236a09e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IConnector
{
    [PreserveSig] int GetType(out int t);
    [PreserveSig] int GetDataFlow(out int f);
    [PreserveSig] int ConnectTo(IConnector c);
    [PreserveSig] int Disconnect();
    [PreserveSig] int IsConnected(out bool b);
    [PreserveSig] int GetConnectedTo(out IConnector c);
    [PreserveSig] int GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
    [PreserveSig] int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
}

[ComImport, Guid("AE2DE0E4-5BCA-4F2D-AA46-5D13F8FDB3A9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IPart
{
    [PreserveSig] int GetName(out IntPtr s);
    [PreserveSig] int GetLocalId(out uint id);
    [PreserveSig] int GetGlobalId(out IntPtr s);
    [PreserveSig] int GetPartType(out int t);
    [PreserveSig] int GetSubType(out Guid g);
    [PreserveSig] int GetControlInterfaceCount(out uint n);
    [PreserveSig] int GetControlInterface(uint i, out IntPtr p);
    [PreserveSig] int EnumPartsIncoming(out IntPtr p);
    [PreserveSig] int EnumPartsOutgoing(out IntPtr p);
    [PreserveSig] int GetTopologyObject(out IntPtr p);
    [PreserveSig] int Activate(int ctx, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}

[ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IKsControl
{
    [PreserveSig] int KsProperty(IntPtr prop, uint len, IntPtr dados, uint tamDados, out uint devolvido);
}

static class BtAudio
{
    static readonly Guid BTAUDIO = new("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"); // KSPROPSETID_BtAudio
    static readonly Guid IID_TOPOLOGIA = new("2A07407E-6497-4A18-9787-32F79BD0D98F");
    static readonly Guid IID_KS = new("28F54685-06FD-11D2-B27A-00A0C9223196");

    // true = achou o fone no sistema de som e mandou o pedido
    static int logs; // anota como o Windows chama cada saída de som (só as primeiras vezes)

    static string NomeDe(IMMDevice d)
    {
        try
        {
            if (d.OpenPropertyStore(0, out var ps) != 0) return "";
            var k = new PROPERTYKEY { fmtid = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), pid = 14 };
            if (ps.GetValue(ref k, out var v) != 0 || v.vt != 31) return "";
            return Marshal.PtrToStringUni(v.p) ?? "";
        }
        catch { return ""; }
    }

    public static bool Mandar(string endereco, bool conectar) => Mandar(endereco, null, conectar);

    public static bool Mandar(string endereco, string nome, bool conectar)
    {
        if (nome == null) { try { nome = BtDispositivos.NomeDoEndereco(endereco); } catch { } }
        string addr = endereco.Replace(":", "").Replace("-", "").ToLowerInvariant().PadLeft(12, '0');
        int feitos = 0;
        try
        {
            var en = (IMMDeviceEnumerator)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!)!;
            if (en.EnumAudioEndpoints(2 /* saída e microfone */, 0xF /* todos, até desconectados */, out var col) != 0) return false;
            col.GetCount(out uint n);
            var vistos = new HashSet<string>();
            for (uint i = 0; i < n; i++)
            {
                try
                {
                    col.Item(i, out var dev);
                    string nomeSaida = NomeDe(dev);
                    var iid = IID_TOPOLOGIA;
                    int hr = dev.Activate(ref iid, 0x17, IntPtr.Zero, out object o);
                    if (hr != 0) { if (logs < 40) { logs++; Dados.Log($"bluetooth/som: \"{nomeSaida}\" sem topologia ({hr:X})"); } continue; }
                    var topo = (IDeviceTopology)o;
                    if ((hr = topo.GetConnector(0, out var con)) != 0) { if (logs < 40) { logs++; Dados.Log($"bluetooth/som: \"{nomeSaida}\" sem conector ({hr:X})"); } continue; }
                    hr = con.GetDeviceIdConnectedTo(out string idDriver);
                    string id = (idDriver ?? "").ToLowerInvariant();
                    if (logs < 40 && (id.Contains("bth") || hr != 0)) { logs++; Dados.Log($"bluetooth/som: \"{nomeSaida}\" → {(hr == 0 ? id : "erro " + hr.ToString("X"))}"); }
                    if (hr != 0) continue;
                                        bool doEndereco = id.Contains(addr);
                    bool doNome = !string.IsNullOrEmpty(nome) && nomeSaida.Contains(nome, StringComparison.OrdinalIgnoreCase);
                    if (!doEndereco && !doNome) continue;
                    if (!vistos.Add(id)) continue; // o mesmo driver serve saída e microfone
                    var kc = Controle(en, con, idDriver, nomeSaida);
                    if (kc == null) continue;
                    if (Pedir(kc, conectar ? 0u : 1u)) feitos++;
                    if (conectar && feitos > 0) break; // religar um basta: o Windows liga o resto
                }
                catch { }
            }
        }
        catch (Exception e) { Dados.Log("bluetooth (som): " + e.Message); }
        Dados.Log($"bluetooth: {(conectar ? "religar" : "desligar")} pelo som {endereco}: {feitos}");
        return feitos > 0;
    }

    // abre o "controle" do driver do fone. Jeito 1: abrir o próprio driver pelo id e pedir o controle a ele
    // (o que o ToothTray faz). Jeito 2: pelo conector do outro lado. Anota cada passo no log.
    static IKsControl Controle(IMMDeviceEnumerator en, IConnector con, string idDriver, string nome)
    {
        var ks = IID_KS;
        try
        {
            int hr = en.GetDevice(idDriver, out var drv);
            if (hr == 0)
            {
                hr = drv.Activate(ref ks, 0x17, IntPtr.Zero, out object k1);
                if (hr == 0 && k1 is IKsControl c1) { Dados.Log($"bluetooth/som: \"{nome}\" controle pelo driver"); return c1; }
                Dados.Log($"bluetooth/som: \"{nome}\" driver sem controle ({hr:X})");
            }
            else Dados.Log($"bluetooth/som: \"{nome}\" não abriu o driver ({hr:X})");
        }
        catch (Exception e) { Dados.Log($"bluetooth/som: \"{nome}\" jeito 1: {e.Message}"); }
        try
        {
            int hr = con.GetConnectedTo(out var outro);
            if (hr != 0) { Dados.Log($"bluetooth/som: \"{nome}\" sem o outro lado ({hr:X})"); return null; }
            if (outro is not IPart parte) { Dados.Log($"bluetooth/som: \"{nome}\" outro lado não é parte"); return null; }
            foreach (int ctx in new[] { 1, 0x17 })
            {
                hr = parte.Activate(ctx, ref ks, out object k2);
                if (hr == 0 && k2 is IKsControl c2) { Dados.Log($"bluetooth/som: \"{nome}\" controle pela parte ({ctx})"); return c2; }
                Dados.Log($"bluetooth/som: \"{nome}\" parte sem controle ({ctx}, {hr:X})");
            }
        }
        catch (Exception e) { Dados.Log($"bluetooth/som: \"{nome}\" jeito 2: {e.Message}"); }
        return null;
    }

    static bool Pedir(IKsControl ks, uint qual)
    {
        IntPtr p = Marshal.AllocHGlobal(24);
        try
        {
            Marshal.Copy(BTAUDIO.ToByteArray(), 0, p, 16);
            Marshal.WriteInt32(p, 16, (int)qual);   // 0 = religar, 1 = desligar
            Marshal.WriteInt32(p, 20, 1);           // KSPROPERTY_TYPE_GET
            int hr = ks.KsProperty(p, 24, IntPtr.Zero, 0, out _);
            Dados.Log($"bluetooth/som: pedido {(qual == 0 ? "religar" : "desligar")} → {hr:X}");
            return hr >= 0;
        }
        finally { Marshal.FreeHGlobal(p); }
    }
}
