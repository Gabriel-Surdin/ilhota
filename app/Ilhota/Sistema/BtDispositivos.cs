// Bluetooth: os aparelhos já pareados (fone, mouse, teclado, celular…), se estão conectados, e conectar/desconectar.
// Lista: pelo Windows (DeviceInformation). Conectar fone/caixa: liga os "serviços de áudio" do aparelho
// (BluetoothSetServiceState) — é o que faz o Windows reconectar. Se não der, a tela abre o painel de Bluetooth do Windows.
using System.Runtime.InteropServices;
using Windows.Devices.Enumeration;

namespace Ilhota.Sistema;

static class BtDispositivos
{
    const string CLASSICO = "{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}", LE = "{bb7bb05e-5972-42b5-94fc-76eaa7084d49}";
    static readonly string[] PROPS = { "System.Devices.Aep.IsConnected", "System.Devices.Aep.DeviceAddress", "System.Devices.Aep.Category", "System.Devices.Aep.ProtocolId" };

    // 1) lista rápida do próprio Bluetooth do Windows (aparelhos lembrados, com "conectado" e o tipo);
    // 2) depois tenta somar os aparelhos "Bluetooth LE" (mouse/teclado novos), com tempo limite — em alguns PCs essa consulta não responde.
    public static async Task<List<Dictionary<string, object>>> Lista()
    {
        var l = new List<Dictionary<string, object>>();
        var t0 = Environment.TickCount64;
        try { l.AddRange(Classicos()); } catch (Exception x) { Dados.Log("bluetooth (lista clássica): " + x.Message); }
        try
        {
            // em alguns PCs essa consulta nunca responde: espera só na primeira vez (1,5 s); depois usa se já tiver chegado
            // não espera: em alguns PCs essa consulta nunca responde. Usa o resultado se já tiver chegado.
            bool nova = le == null || (le.IsCompleted && Environment.TickCount64 - leDesde > 300000);
            if (nova) { le = LeDoWindows(); leDesde = Environment.TickCount64; await Task.WhenAny(le, Task.Delay(150)); }
            if (le.IsCompletedSuccessfully)
            {
                foreach (var d in le.Result)
                    if (!l.Any(o => (string)o["nome"] == (string)d["nome"])) l.Add(d);
            }
            else if (nova) Dados.Log("bluetooth: a lista do Windows (LE) não respondeu");
        }
        catch (Exception x) { Dados.Log("bluetooth (lista LE): " + x.Message); }
        Dados.Log($"bluetooth: {l.Count} aparelho(s) em {Environment.TickCount64 - t0} ms");
        return l.OrderByDescending(d => (bool)d["conectado"]).ThenBy(d => (string)d["nome"]).ToList();
    }

    static Task<List<Dictionary<string, object>>> le; static long leDesde;

    public static string NomeDoEndereco(string endereco)
    {
        ulong addr = Convert.ToUInt64(endereco.Replace(":", "").Replace("-", ""), 16);
        var info = new BLUETOOTH_DEVICE_INFO { dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_INFO>(), Address = addr };
        return BluetoothGetDeviceInfo(IntPtr.Zero, ref info) == 0 ? (info.szName ?? "").Trim() : null;
    }

    // ---------- parear um aparelho novo (procura uns 8 s aparelhos em modo de pareamento por perto)
    public static List<Dictionary<string, object>> Procurar(byte rodada = 6)
    {
        var l = new List<Dictionary<string, object>>();
        try
        {
            var p = new BLUETOOTH_DEVICE_SEARCH_PARAMS { dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_SEARCH_PARAMS>(), fReturnUnknown = 1, fReturnRemembered = 1, fIssueInquiry = 1, cTimeoutMultiplier = rodada };
            var info = new BLUETOOTH_DEVICE_INFO { dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_INFO>() };
            IntPtr h = BluetoothFindFirstDevice(ref p, ref info);
            if (h == IntPtr.Zero) { Dados.Log("bluetooth (procurar): nada (" + Marshal.GetLastWin32Error() + ")"); return l; }
            try
            {
                do
                {
                    string nome = (info.szName ?? "").Trim();
                    if (nome != "" && info.fAuthenticated == 0 && info.fRemembered == 0 && !l.Any(o => (string)o["id"] == info.Address.ToString("X12")))
                        l.Add(new() { ["id"] = info.Address.ToString("X12"), ["nome"] = nome, ["conectado"] = false, ["tipo"] = TipoPelaClasse(info.ulClassofDevice, nome) });
                    info = new BLUETOOTH_DEVICE_INFO { dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_INFO>() };
                } while (BluetoothFindNextDevice(h, ref info));
            }
            finally { BluetoothFindDeviceClose(h); }
        }
        catch (Exception e) { Dados.Log("bluetooth (procurar): " + e.Message); }
        if (l.Count > 0) Dados.Log($"bluetooth: procurou, {l.Count} aparelho(s) novo(s)");
        return l;
    }

    [DllImport("bthprops.cpl", SetLastError = true)] static extern uint BluetoothAuthenticateDeviceEx(IntPtr hwnd, IntPtr radio, ref BLUETOOTH_DEVICE_INFO info, IntPtr oob, int requisitos);

    // ---------- parear. Celular costuma pedir "confira se o código é igual": a ilha mostra o código (Codigo) e espera
    // a resposta da pessoa (Responder). Sem isso o Windows esperava uma confirmação que ninguém via (erro 258/1244).
    delegate bool AuthCallback(IntPtr param, IntPtr dados);
    [DllImport("bthprops.cpl", SetLastError = true)] static extern uint BluetoothRegisterForAuthenticationEx(ref BLUETOOTH_DEVICE_INFO info, out IntPtr reg, AuthCallback cb, IntPtr param);
    [DllImport("bthprops.cpl", SetLastError = true)] static extern bool BluetoothUnregisterAuthentication(IntPtr reg);
    [DllImport("bthprops.cpl", SetLastError = true)] static extern uint BluetoothSendAuthenticationResponseEx(IntPtr radio, IntPtr resposta);
    [DllImport("bthprops.cpl", SetLastError = true)] static extern uint BluetoothRemoveDevice(ref ulong endereco);

    static AuthCallback cbVivo; // guardado para o coletor de lixo não apagar enquanto o Windows usa
    static TaskCompletionSource<bool> esperaCodigo;
    public static Action<Dictionary<string, object>> Codigo; // a Janela mostra o código na tela
    public static Action Depois; // depois de tentar conectar o aparelho novo: a Janela atualiza a lista

    public static bool Recusou;
    public static void Responder(bool ok) { Recusou = !ok; esperaCodigo?.TrySetResult(ok); }

    // Parear do mesmo jeito do Windows (Configurações): ele já instala o som e conecta enquanto o aparelho está
    // em modo de pareamento. Se esse caminho não responder (em alguns PCs algumas consultas do Windows travam),
    // usa o jeito antigo (Parear).
    public static async Task<bool> ParearAsync(string endereco)
    {
        Recusou = false;
        try
        {
            ulong addr = Convert.ToUInt64(endereco, 16);
            var busca = Windows.Devices.Bluetooth.BluetoothDevice.FromBluetoothAddressAsync(addr).AsTask();
            if (await Task.WhenAny(busca, Task.Delay(5000)) != busca || busca.Result == null)
            {
                Dados.Log("bluetooth: parear do jeito do Windows não respondeu; usando o jeito antigo");
                return await Task.Run(() => Parear(endereco));
            }
            var dev = busca.Result;
            string nome = dev.Name;
            var custom = dev.DeviceInformation.Pairing.Custom;
            custom.PairingRequested += async (_, a) =>
            {
                var adiar = a.GetDeferral();
                try
                {
                    Dados.Log($"bluetooth: {nome} pediu {a.PairingKind}");
                    switch (a.PairingKind)
                    {
                        case DevicePairingKinds.ConfirmOnly: a.Accept(); break;
                        case DevicePairingKinds.DisplayPin:
                            Codigo?.Invoke(new() { ["id"] = endereco, ["nome"] = nome, ["codigo"] = a.Pin, ["confirmar"] = false });
                            a.Accept(); break;
                        case DevicePairingKinds.ConfirmPinMatch:
                            esperaCodigo = new TaskCompletionSource<bool>();
                            Codigo?.Invoke(new() { ["id"] = endereco, ["nome"] = nome, ["codigo"] = a.Pin, ["confirmar"] = true });
                            var t = esperaCodigo.Task;
                            if (await Task.WhenAny(t, Task.Delay(30000)) == t && t.Result) a.Accept();
                            break;
                        default: break; // pedir para digitar um código no PC: não aceita (abre o do Windows)
                    }
                }
                finally { adiar.Complete(); }
            };
            var tipos = DevicePairingKinds.ConfirmOnly | DevicePairingKinds.DisplayPin | DevicePairingKinds.ConfirmPinMatch;
            var par = custom.PairAsync(tipos, DevicePairingProtectionLevel.Default).AsTask();
            if (await Task.WhenAny(par, Task.Delay(45000)) != par) { Dados.Log("bluetooth: parear do jeito do Windows demorou demais"); return false; }
            var r = par.Result.Status;
            Dados.Log($"bluetooth: parear {nome} (jeito do Windows): {r}");
            if (r is DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired) return true;
            if (Recusou) return false;
            return await Task.Run(() => Parear(endereco)); // não deu: tenta o jeito antigo
        }
        catch (Exception e)
        {
            Dados.Log("bluetooth (parear do jeito do Windows): " + e.Message);
            return await Task.Run(() => Parear(endereco));
        }
        finally { Codigo?.Invoke(null); }
    }

    public static bool Parear(string endereco)
    {
        IntPtr reg = IntPtr.Zero; Recusou = false;
        try
        {
            ulong addr = Convert.ToUInt64(endereco, 16);
            var info = new BLUETOOTH_DEVICE_INFO { dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_INFO>(), Address = addr };
            BluetoothGetDeviceInfo(IntPtr.Zero, ref info);
            string nome = info.szName;
            int tam = Marshal.SizeOf<BLUETOOTH_DEVICE_INFO>();
            cbVivo = (param, dados) =>
            {
                int metodo = Marshal.ReadInt32(dados, tam);           // 1 PIN antigo, 2 OOB, 3 comparar código, 4 mostrar código para digitar no aparelho, 5 digitar no PC
                int io = Marshal.ReadInt32(dados, tam + 4);           // 3 = aparelho sem tela e sem botões (fone, caixa)
                uint numero = (uint)Marshal.ReadInt32(dados, tam + 12);
                Dados.Log($"bluetooth: {nome} pediu confirmação (método {metodo}, aparelho {io})");
                if (metodo == 3 && io == 3) { Task.Run(() => Enviar(addr, metodo, numero, true)); return true; } // fone: não há código para conferir
                Task.Run(async () =>
                {
                    bool aceitar;
                    if (metodo == 3) // conferir: espera a pessoa apertar Conectar ou Cancelar
                    {
                        esperaCodigo = new TaskCompletionSource<bool>();
                        Codigo?.Invoke(new() { ["id"] = endereco, ["nome"] = nome, ["codigo"] = numero.ToString("D6"), ["confirmar"] = true });
                        var t = esperaCodigo.Task;
                        aceitar = await Task.WhenAny(t, Task.Delay(30000)) == t && t.Result;
                    }
                    else if (metodo == 4) // digitar no aparelho: mostra o código e já aceita do lado do PC
                    {
                        Codigo?.Invoke(new() { ["id"] = endereco, ["nome"] = nome, ["codigo"] = numero.ToString("D6"), ["confirmar"] = false });
                        aceitar = true;
                    }
                    else aceitar = metodo == 1; // PIN antigo: fones velhos usam 0000
                    Enviar(addr, metodo, numero, aceitar);
                });
                return true;
            };
            BluetoothRegisterForAuthenticationEx(ref info, out reg, cbVivo, IntPtr.Zero);
            uint r = BluetoothAuthenticateDeviceEx(IntPtr.Zero, IntPtr.Zero, ref info, IntPtr.Zero, 4 /* sem proteção extra, ligação geral */);
            Dados.Log($"bluetooth: parear {nome}: {(r == 0 ? "ok" : "erro " + r)}");
            if (r != 0) return false;
            foreach (var g in AUDIO) { var s = g; BluetoothSetServiceState(IntPtr.Zero, ref info, ref s, 1); } // fone: já liga o som
            // o Windows leva uns segundos instalando o som do fone: tenta conectar assim que ele aparecer (até 12 s)
            string end = addr.ToString("X12");
            Task.Run(async () =>
            {
                bool foi = false;
                for (int i = 0; i < 12 && !foi; i++) { await Task.Delay(1000); foi = BtAudio.Mandar(end, true); }
                if (!foi) Conectar(end, true); // plano B: religa os serviços do aparelho
                Depois?.Invoke();
            });
            return true;
        }
        catch (Exception e) { Dados.Log("bluetooth (parear): " + e.Message); return false; }
        finally { if (reg != IntPtr.Zero) BluetoothUnregisterAuthentication(reg); Codigo?.Invoke(null); }
    }

    // BLUETOOTH_AUTHENTICATE_RESPONSE: endereço (8) + método (4) + dados (32, a partir do 12) + recusa (1, no 44) = 48 bytes
    static void Enviar(ulong addr, int metodo, uint numero, bool aceitar)
    {
        IntPtr p = Marshal.AllocHGlobal(48);
        try
        {
            for (int i = 0; i < 48; i++) Marshal.WriteByte(p, i, 0);
            Marshal.WriteInt64(p, 0, (long)addr);
            Marshal.WriteInt32(p, 8, metodo);
            if (metodo == 1) { foreach (var (c, i) in "0000".Select((c, i) => (c, i))) Marshal.WriteByte(p, 12 + i, (byte)c); Marshal.WriteByte(p, 28, 4); }
            else Marshal.WriteInt32(p, 12, (int)numero);
            Marshal.WriteByte(p, 44, (byte)(aceitar ? 0 : 1));
            uint r = BluetoothSendAuthenticationResponseEx(IntPtr.Zero, p);
            Dados.Log($"bluetooth: resposta {(aceitar ? "aceitar" : "recusar")}: {(r == 0 ? "ok" : "erro " + r)}");
        }
        finally { Marshal.FreeHGlobal(p); }
    }

    // esquecer o aparelho (o mesmo que "Remover dispositivo" do Windows)
    public static bool Remover(string endereco)
    {
        try
        {
            ulong addr = Convert.ToUInt64(endereco.Replace(":", "").Replace("-", ""), 16);
            uint r = BluetoothRemoveDevice(ref addr);
            Dados.Log($"bluetooth: remover {endereco}: {(r == 0 ? "ok" : "erro " + r)}");
            return r == 0;
        }
        catch (Exception e) { Dados.Log("bluetooth (remover): " + e.Message); return false; }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BLUETOOTH_DEVICE_SEARCH_PARAMS
    {
        public int dwSize; public int fReturnAuthenticated, fReturnRemembered, fReturnUnknown, fReturnConnected, fIssueInquiry;
        public byte cTimeoutMultiplier; public IntPtr hRadio;
    }
    [DllImport("bthprops.cpl", SetLastError = true)] static extern IntPtr BluetoothFindFirstDevice(ref BLUETOOTH_DEVICE_SEARCH_PARAMS p, ref BLUETOOTH_DEVICE_INFO info);
    [DllImport("bthprops.cpl", SetLastError = true)] static extern bool BluetoothFindNextDevice(IntPtr h, ref BLUETOOTH_DEVICE_INFO info);
    [DllImport("bthprops.cpl", SetLastError = true)] static extern bool BluetoothFindDeviceClose(IntPtr h);

    static List<Dictionary<string, object>> Classicos()
    {
        var l = new List<Dictionary<string, object>>();
        var p = new BLUETOOTH_DEVICE_SEARCH_PARAMS { dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_SEARCH_PARAMS>(), fReturnAuthenticated = 1, fReturnRemembered = 1, fReturnConnected = 1 };
        var info = new BLUETOOTH_DEVICE_INFO { dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_INFO>() };
        IntPtr h = BluetoothFindFirstDevice(ref p, ref info);
        if (h == IntPtr.Zero) return l;
        try
        {
            do
            {
                string nome = (info.szName ?? "").Trim();
                if (nome != "" && (info.fRemembered != 0 || info.fAuthenticated != 0))
                    l.Add(new()
                    {
                        ["id"] = info.Address.ToString("X12"), ["nome"] = nome, ["conectado"] = info.fConnected != 0,
                        ["tipo"] = TipoPelaClasse(info.ulClassofDevice, nome), ["le"] = false,
                    });
                info = new BLUETOOTH_DEVICE_INFO { dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_INFO>() };
            } while (BluetoothFindNextDevice(h, ref info));
        }
        finally { BluetoothFindDeviceClose(h); }
        return l;
    }

    // Está ligado agora? Nome e tipo pelo endereço (para a bateria). Aparelho que o Bluetooth comum não conhece: nome nulo
    public static (bool ligado, string nome, string tipo) Resumo(string endereco, string nome)
    {
        var info = new BLUETOOTH_DEVICE_INFO { dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_INFO>(), Address = Convert.ToUInt64(endereco, 16) };
        if (BluetoothGetDeviceInfo(IntPtr.Zero, ref info) != 0) return (false, null, Tipo("", nome));
        string n = (info.szName ?? "").Trim(); return (info.fConnected != 0, n, TipoPelaClasse(info.ulClassofDevice, nome != "" ? nome : n));
    }

    static string TipoPelaClasse(uint cod, string nome)
    {
        uint maior = (cod >> 8) & 0x1F, menor = cod & 0xFC;
        return maior switch
        {
            4 => "fone",
            2 => "celular",
            5 => (menor & 0xC0) == 0x40 ? "teclado" : (menor & 0xC0) == 0x80 ? "mouse" : (menor & 0x3C) is 0x08 or 0x04 ? "controle" : Tipo("", nome),
            _ => Tipo("", nome),
        };
    }

    static async Task<List<Dictionary<string, object>>> LeDoWindows()
    {
        var l = new List<Dictionary<string, object>>();
        string aqs = $"System.Devices.Aep.ProtocolId:=\"{LE}\" AND System.Devices.Aep.IsPaired:=System.StructuredQueryType.Boolean#True";
        var todos = await DeviceInformation.FindAllAsync(aqs, PROPS, DeviceInformationKind.AssociationEndpoint);
        foreach (var d in todos)
        {
            string nome = (d.Name ?? "").Trim(); if (nome == "") continue;
            string end = d.Properties.TryGetValue("System.Devices.Aep.DeviceAddress", out var e) ? e as string ?? "" : "";
            bool conectado = d.Properties.TryGetValue("System.Devices.Aep.IsConnected", out var c) && c is bool b && b;
            string cat = d.Properties.TryGetValue("System.Devices.Aep.Category", out var ct) && ct is string[] cs ? string.Join(",", cs) : "";
            l.Add(new() { ["id"] = end, ["nome"] = nome, ["conectado"] = conectado, ["tipo"] = Tipo(cat, nome), ["le"] = true });
        }
        return l;
    }

    static string Tipo(string cat, string nome)
    {
        string t = (cat + " " + nome).ToLowerInvariant();
        if (t.Contains("audio") || t.Contains("headphone") || t.Contains("headset") || t.Contains("fone") || t.Contains("buds") || t.Contains("speaker") || t.Contains("airpods")) return "fone";
        if (t.Contains("mouse")) return "mouse";
        if (t.Contains("keyboard") || t.Contains("teclado")) return "teclado";
        if (t.Contains("phone") || t.Contains("celular")) return "celular";
        if (t.Contains("gamepad") || t.Contains("controller") || t.Contains("controle")) return "controle";
        return "bt";
    }

    // ---------- conectar / desconectar (áudio)
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct BLUETOOTH_DEVICE_INFO
    {
        public int dwSize; public ulong Address; public uint ulClassofDevice; public int fConnected, fRemembered, fAuthenticated;
        public SYSTEMTIME stLastSeen, stLastUsed;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string szName;
    }
    [StructLayout(LayoutKind.Sequential)] struct SYSTEMTIME { public ushort a, b, c, d, e, f, g, h; }
    [DllImport("bthprops.cpl", SetLastError = true)] static extern uint BluetoothSetServiceState(IntPtr radio, ref BLUETOOTH_DEVICE_INFO dev, ref Guid servico, uint flags);
    [DllImport("bthprops.cpl", SetLastError = true)] static extern uint BluetoothGetDeviceInfo(IntPtr radio, ref BLUETOOTH_DEVICE_INFO dev);
    static readonly Guid[] AUDIO =
    {
        new("0000110b-0000-1000-8000-00805f9b34fb"), // som (A2DP)
        new("0000111e-0000-1000-8000-00805f9b34fb"), // viva-voz
        new("00001108-0000-1000-8000-00805f9b34fb"), // headset
        new("0000110e-0000-1000-8000-00805f9b34fb"), // controle de mídia
    };

    // true = pediu ao Windows; false = não deu (a tela abre o painel de Bluetooth do Windows)
    public static bool Conectar(string endereco, bool conectar)
    {
        if (BtAudio.Mandar(endereco, conectar)) return true; // fone/caixa: o mesmo caminho do "Conectar" do Windows
        try
        {
            ulong addr = Convert.ToUInt64(endereco.Replace(":", "").Replace("-", ""), 16);
            var info = new BLUETOOTH_DEVICE_INFO { dwSize = Marshal.SizeOf<BLUETOOTH_DEVICE_INFO>(), Address = addr };
            BluetoothGetDeviceInfo(IntPtr.Zero, ref info);
            int ok = 0;
            foreach (var g in AUDIO)
            {
                var s = g;
                if (conectar)
                {
                    // desligar e ligar de novo o serviço faz o Windows conectar o fone
                    BluetoothSetServiceState(IntPtr.Zero, ref info, ref s, 0);
                    Thread.Sleep(600);
                    if (BluetoothSetServiceState(IntPtr.Zero, ref info, ref s, 1) == 0) ok++;
                }
                else if (BluetoothSetServiceState(IntPtr.Zero, ref info, ref s, 0) == 0) ok++;
            }
            Dados.Log($"bluetooth: {(conectar ? "conectar" : "desconectar")} {info.szName}: {ok} serviço(s)");
            if (!conectar && ok > 0) // desconectou: liga os serviços de novo daqui a pouco, para ele poder voltar depois
                Task.Delay(1500).ContinueWith(_ => { foreach (var g in AUDIO) { var s = g; var i2 = info; BluetoothSetServiceState(IntPtr.Zero, ref i2, ref s, 1); } });
            return ok > 0;
        }
        catch (Exception e) { Dados.Log("bluetooth (conectar): " + e.Message); return false; }
    }
}
