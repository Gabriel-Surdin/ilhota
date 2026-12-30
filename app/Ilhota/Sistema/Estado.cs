// O que a barra do Windows mostra no canto: bateria de cada aparelho, rede, volume e quem usa o microfone ou a câmera.
// A página pede só o que está à vista; várias telas pedindo juntas usam a mesma leitura.
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Ilhota.Sistema;

static class Estado
{
    static readonly object trava = new();
    static readonly Dictionary<string, (long em, object v)> cache = new();

    static object Guardado(string nome, int ms, Func<object> ler)
    {
        if (cache.TryGetValue(nome, out var c) && Environment.TickCount64 - c.em < ms) return c.v;
        object v = null; try { v = ler(); } catch (Exception e) { Dados.Log($"estado ({nome}): {e.Message}"); }
        cache[nome] = (Environment.TickCount64, v); return v;
    }

    public static Dictionary<string, object> Ler(IEnumerable<string> quer)
    {
        var r = new Dictionary<string, object>();
        lock (trava)
            foreach (string q in quer)
                switch (q)
                {
                    case "bateria": r["baterias"] = Guardado(q, 20000, Baterias.Ler) ?? new List<Dictionary<string, object>>(); break;
                    case "rede": r["rede"] = Guardado(q, 3000, Rapido.Rede); break;
                    case "volume": r["som"] = Guardado(q, 900, Som.Estado); break;
                    case "uso": r["uso"] = Guardado(q, 3000, () => new Dictionary<string, object> { ["mic"] = EmUso("microphone"), ["cam"] = EmUso("webcam") }); break;
                }
        return r;
    }

    // O Windows anota quando cada app começou e parou de usar o microfone ou a câmera: "parou" zerado = está usando.
    // Um desligamento brusco deixa o zero para trás: só vale o que começou depois que o PC ligou e, nos programas comuns, ainda está aberto.
    static List<string> EmUso(string qual)
    {
        var l = new List<string>();
        using var raiz = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + qual);
        if (raiz == null) return l;
        long ligou = DateTime.UtcNow.AddMilliseconds(-Environment.TickCount64).ToFileTimeUtc();
        void Ver(RegistryKey pai, bool comum)
        {
            foreach (string n in pai.GetSubKeyNames())
            {
                if (n == "NonPackaged") continue;
                using var k = pai.OpenSubKey(n);
                if (k?.GetValue("LastUsedTimeStart") is not long ini || k.GetValue("LastUsedTimeStop") is not long fim || fim != 0 || ini < ligou) continue;
                string nome = comum ? Path.GetFileNameWithoutExtension(n.Replace('#', '\\')) : n.Split('_')[0].Split('.').Last();
                if (comum) { var ps = System.Diagnostics.Process.GetProcessesByName(nome); foreach (var p in ps) p.Dispose(); if (ps.Length == 0) continue; }
                if (nome.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase)) nome = "Ilhota";
                if (nome != "" && !l.Contains(nome)) l.Add(nome);
            }
        }
        Ver(raiz, false);
        using var np = raiz.OpenSubKey("NonPackaged"); if (np != null) Ver(np, true);
        return l;
    }
}

static class Baterias
{
    [StructLayout(LayoutKind.Sequential)] struct CHAVE { public Guid g; public uint id; public CHAVE(string s, uint i) { g = new Guid(s); id = i; } }
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_SizeW(out uint n, string filtro, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_ListW(string filtro, [Out] char[] buf, uint n, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint no, string id, uint flags);
    [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_PropertyW(uint no, ref CHAVE chave, out uint tipo, [Out] byte[] buf, ref uint tam, uint flags);
    [DllImport("cfgmgr32.dll")] static extern int CM_Get_Child(out uint filho, uint no, uint flags);
    [DllImport("cfgmgr32.dll")] static extern int CM_Get_Sibling(out uint irmao, uint no, uint flags);
    [StructLayout(LayoutKind.Sequential)] struct XBAT { public byte tipo, nivel; }
    [DllImport("xinput1_4.dll")] static extern uint XInputGetBatteryInformation(uint i, byte qual, out XBAT b);

    // a mesma bateria que as Configurações do Windows mostram em Bluetooth e dispositivos
    static CHAVE BATERIA = new("104EA319-6EE2-4701-BD47-8DDBF425BBE5", 2), LIGADO = new("83DA6326-97A6-4088-9453-A1923F573B29", 15),
        NOME = new("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14), CLASSE = new("A45C254E-DF1C-4EFD-8020-67D146A850E0", 9);
    static readonly Regex ENDERECO = new(@"(?:DEV_|[&_])([0-9A-F]{12})(?=[_\\]|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static string anotado;

    static byte[] Prop(uint no, CHAVE c) { var b = new byte[1024]; uint t = 1024; return CM_Get_DevNode_PropertyW(no, ref c, out _, b, ref t, 0) == 0 && t > 0 ? b[..(int)t] : null; }
    static string Texto(uint no, CHAVE c) { var b = Prop(no, c); return b == null ? "" : Encoding.Unicode.GetString(b).TrimEnd('\0').Trim(); }

    static string[] Presentes(string enumerador)
    {
        const uint POR_ENUMERADOR = 1, PRESENTE = 0x100;
        if (CM_Get_Device_ID_List_SizeW(out uint n, enumerador, POR_ENUMERADOR | PRESENTE) != 0 || n < 2) return Array.Empty<string>();
        var b = new char[n]; return CM_Get_Device_ID_ListW(enumerador, b, n, POR_ENUMERADOR | PRESENTE) == 0 ? new string(b).Split('\0', StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();
    }

    class Achado { public string nome = ""; public int v = -1; public bool? ligado; public uint no; }

    public static List<Dictionary<string, object>> Ler()
    {
        var l = new List<Dictionary<string, object>>();
        // a do próprio PC
        var pw = SystemInformation.PowerStatus;
        if (!pw.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery) && pw.BatteryLifePercent is >= 0 and <= 1)
            l.Add(new() { ["id"] = "pc", ["nome"] = "Este PC", ["tipo"] = "notebook", ["v"] = (int)Math.Round(pw.BatteryLifePercent * 100), ["carga"] = pw.PowerLineStatus == PowerLineStatus.Online });

        // Bluetooth: um aparelho aparece em vários pedaços; o endereço junta todos
        var ap = new Dictionary<string, Achado>();
        foreach (string en in new[] { "BTHENUM", "BTHLE", "BTHLEDEVICE", "BTHHFENUM" })
            foreach (string id in Presentes(en))
            {
                var m = ENDERECO.Matches(id); if (m.Count == 0 || CM_Locate_DevNodeW(out uint no, id, 0) != 0) continue;
                string end = m[^1].Groups[1].Value.ToUpperInvariant(); if (end == "000000000000") continue;
                if (!ap.TryGetValue(end, out var a)) ap[end] = a = new();
                if (Prop(no, BATERIA) is { Length: >= 1 } b && b[0] <= 100) a.v = b[0];
                if (Prop(no, LIGADO) is { Length: >= 1 } c) a.ligado = a.ligado == true || c[0] != 0;
                if (id.Contains(@"\DEV_", StringComparison.OrdinalIgnoreCase)) { a.nome = Texto(no, NOME); a.no = no; }
            }
        foreach (var (end, a) in ap)
        {
            if (a.v < 0) continue;
            var (con, nome, tipo) = BtDispositivos.Resumo(end, a.nome);
            if (!(con || (a.ligado ?? !con && nome == null))) continue; // desligado: o Windows guarda a última leitura, que já não vale
            if (tipo == "bt" && a.no != 0) tipo = PelosFilhos(a.no) ?? tipo;
            l.Add(new() { ["id"] = end, ["nome"] = a.nome != "" ? a.nome : nome ?? "Bluetooth", ["tipo"] = tipo, ["v"] = a.v, ["carga"] = false });
        }

        // controle do Xbox pelo receptor sem fio: o Windows só diz um de quatro níveis; vira a porcentagem aproximada
        if (!l.Any(x => (string)x["tipo"] == "controle"))
            try
            {
                for (uint i = 0; i < 4; i++)
                    if (XInputGetBatteryInformation(i, 0, out var x) == 0 && x.tipo is 2 or 3 && x.nivel <= 3)
                        l.Add(new() { ["id"] = "xbox" + i, ["nome"] = i == 0 ? "Controle" : "Controle " + (i + 1), ["tipo"] = "controle", ["v"] = new[] { 10, 40, 70, 100 }[x.nivel], ["aprox"] = true, ["carga"] = false });
            }
            catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }

        // só tipos e conta: sem nomes de aparelhos
        string res = $"baterias: {l.Count} à vista ({string.Join(", ", l.Select(x => x["tipo"]))}); Bluetooth: {ap.Count} aparelho(s), {ap.Values.Count(x => x.v >= 0)} com bateria";
        if (res != anotado) { anotado = res; Dados.Log(res); }
        return l;
    }

    // mouse ou teclado sem isso no nome: olha o que o Windows criou embaixo dele
    static string PelosFilhos(uint no)
    {
        bool mouse = false, teclado = false;
        void Descer(uint n, int nivel)
        {
            if (nivel > 5 || CM_Get_Child(out uint f, n, 0) != 0) return;
            do { string c = Texto(f, CLASSE); mouse |= c == "Mouse"; teclado |= c == "Keyboard"; Descer(f, nivel + 1); } while (CM_Get_Sibling(out f, f, 0) == 0);
        }
        Descer(no, 0);
        return mouse ? "mouse" : teclado ? "teclado" : null; // muito mouse se apresenta também como teclado
    }
}
