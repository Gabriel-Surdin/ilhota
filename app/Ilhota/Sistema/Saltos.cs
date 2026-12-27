using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Ilhota.Sistema;

// Botão direito nos apps: "Tarefas" e listas próprias do app (ex.: Edge "Nova janela InPrivate", Chrome "Mais visitados").
// O Windows guarda isso em %APPDATA%\Microsoft\Windows\Recent\CustomDestinations\*.customDestinations-ms: dentro há
// atalhos (.lnk) em série. Lemos os atalhos e juntamos pelo programa que eles abrem (o .exe do app).
static class Saltos
{
    public record Item(string Titulo, string Alvo, string Args, string Pasta, string Categoria, string IcoArq = "", int IcoIdx = 0);
    // 0.16.2: ícone de cada item do menu (o que o próprio atalho indica; senão o do arquivo/programa), guardado por um tempo
    static readonly Dictionary<string, string> icones = new(StringComparer.OrdinalIgnoreCase);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint ExtractIconEx(string arq, int idx, IntPtr[]? grandes, IntPtr[]? pequenos, uint n);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    static string IconeDe(Item x)
    {
        string chave = x.IcoArq != "" ? x.IcoArq + "," + x.IcoIdx : x.Alvo;
        lock (icones) if (icones.TryGetValue(chave, out var ja)) return ja;
        string r = "";
        try
        {
            if (x.IcoArq != "")
            {
                var pq = new IntPtr[1]; var gr = new IntPtr[1];
                if (ExtractIconEx(Environment.ExpandEnvironmentVariables(x.IcoArq), x.IcoIdx, gr, pq, 1) > 0)
                {
                    var h = gr[0] != IntPtr.Zero ? gr[0] : pq[0];
                    if (h != IntPtr.Zero)
                    {
                        using var ic = System.Drawing.Icon.FromHandle(h); using var bmp = ic.ToBitmap(); using var ms = new MemoryStream();
                        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png); r = "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
                    }
                    if (gr[0] != IntPtr.Zero) DestroyIcon(gr[0]); if (pq[0] != IntPtr.Zero) DestroyIcon(pq[0]);
                }
            }
            if (r == "" && x.Alvo != "" && (File.Exists(x.Alvo) || Directory.Exists(x.Alvo))) r = Indice.Icone(x.Alvo, 32);
        }
        catch { }
        lock (icones) { if (icones.Count > 400) icones.Clear(); icones[chave] = r; }
        return r;
    }
    static readonly Dictionary<string, (DateTime quando, List<Item> itens)> cache = new(StringComparer.OrdinalIgnoreCase);
    static Dictionary<string, List<Item>> porExe; static DateTime lido;
    static readonly Dictionary<string, Item> porId = new();

    // Lista para o .exe da janela (ou do app fixado). Devolve [{categoria, itens:[{id, titulo}]}]
    public static List<object> Para(string exe, long janela = 0, string app = "")
    {
        if (string.IsNullOrEmpty(exe) && !string.IsNullOrEmpty(app)) exe = ExeDoApp(app);
        var recentes = Recentes(exe ?? "", janela, app);
        if (string.IsNullOrEmpty(exe)) return recentes.Count == 0 ? new() : recentes.GroupBy(x => x.Categoria).Select(g => (object)new { categoria = g.Key, itens = g.Select(x => { string id = "s" + (x.Alvo + "|" + x.Args).GetHashCode().ToString("x"); lock (porId) porId[id] = x; return new { id, titulo = x.Titulo, icone = IconeDe(x) }; }).ToList() }).ToList();
        if (porExe == null || (DateTime.Now - lido).TotalSeconds > 30) Ler();
        var nome = Path.GetFileName(exe);
        if (!porExe.TryGetValue(nome, out var l))
        {
            // mesmo programa, outro .exe (ex.: a janela da Steam é o steamwebhelper.exe, as tarefas abrem o steam.exe)
            string pasta = Path.GetDirectoryName(exe) ?? "";
            l = porExe.Values.SelectMany(x => x).Where(x => { var d = Path.GetDirectoryName(x.Alvo) ?? ""; return d.Length > 3 && pasta.StartsWith(d, StringComparison.OrdinalIgnoreCase) && !d.EndsWith("system32", StringComparison.OrdinalIgnoreCase); }).ToList();
            if (l.Count == 0 && recentes.Count == 0) return new();
        }
        l = (l ?? new()).ToList();
        // "Recente" do Windows primeiro, se o app não tem uma lista própria com esse nome
        if (recentes.Count > 0 && !l.Any(x => x.Categoria.StartsWith("Recente", StringComparison.OrdinalIgnoreCase))) l.InsertRange(0, recentes);
        return l.GroupBy(x => x.Categoria).Select(g => (object)new
        {
            categoria = g.Key,
            itens = g.Take(8).Select(x => { string id = "s" + (x.Alvo + "|" + x.Args).GetHashCode().ToString("x"); lock (porId) porId[id] = x; return new { id, titulo = x.Titulo, icone = IconeDe(x) }; }).ToList()
        }).ToList();
    }

    public static bool Abrir(string id)
    {
        Item x; lock (porId) if (!porId.TryGetValue(id, out x)) return false;
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo(x.Alvo, x.Args) { UseShellExecute = true };
            if (Directory.Exists(x.Pasta)) psi.WorkingDirectory = x.Pasta;
            System.Diagnostics.Process.Start(psi); return true;
        }
        catch (Exception e) { Dados.Log("saltos (abrir): " + e.Message); return false; }
    }

    static void Ler()
    {
        lido = DateTime.Now;
        var r = new Dictionary<string, List<Item>>(StringComparer.OrdinalIgnoreCase);
        string pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Recent\CustomDestinations");
        int arquivos = 0, total = 0;
        try
        {
            foreach (var f in Directory.EnumerateFiles(pasta, "*.customDestinations-ms"))
            {
                arquivos++;
                foreach (var it in LerArquivo(f))
                {
                    var n = Path.GetFileName(it.Alvo); if (string.IsNullOrEmpty(n)) continue;
                    if (!r.TryGetValue(n, out var l)) r[n] = l = new();
                    if (!l.Any(y => y.Titulo == it.Titulo)) { l.Add(it); total++; }
                }
            }
        }
        catch (Exception e) { Dados.Log("saltos: " + e.Message); }
        porExe = r;
        Dados.Log($"saltos: {arquivos} lista(s), {total} item(ns): " + string.Join(", ", r.Select(k => k.Key + " " + k.Value.Count)));
    }

    // Formato: cabeçalho; categorias (0 = com nome, 1 = recentes/frequentes do Windows (sem itens aqui), 2 = tarefas),
    // cada item = CLSID do ShellLink (16 bytes) + o atalho; fim de categoria = AB FB BF BA.
    static readonly byte[] CLSID_LINK = new Guid("00021401-0000-0000-C000-000000000046").ToByteArray();
    // Procura cada atalho dentro do arquivo (CLSID do ShellLink seguido do atalho), sem depender do formato das categorias.
    // A categoria com nome (tipo 0) mais próxima antes do atalho vira o título da seção; sem nome = "Tarefas".
    static IEnumerable<Item> LerArquivo(string f)
    {
        var res = new List<Item>();
        byte[] b; try { b = File.ReadAllBytes(f); } catch { return res; }
        var cats = new List<(int pos, string nome)>();
        // fim de cada categoria = AB FB BF BA; um atalho pertence à categoria do trecho onde está
        var fins = new List<int>();
        for (int p = 0; p + 4 <= b.Length; p++) if (BitConverter.ToUInt32(b, p) == 0xBABFFBAB) fins.Add(p);
        // nomes de categoria: [tipo 0][tamanho em letras][texto UTF-16][qtd]
        for (int p = 12; p + 8 < b.Length; p++)
        {
            if (BitConverter.ToInt32(b, p) != 0) continue;
            int len = BitConverter.ToUInt16(b, p + 4);
            if (len < 2 || len > 60 || p + 6 + len * 2 + 4 > b.Length) continue;
            string t = Encoding.Unicode.GetString(b, p + 6, len * 2);
            if (t.All(ch => !char.IsControl(ch)) && t.Any(char.IsLetter) && b.AsSpan(p + 6 + len * 2 + 4, Math.Min(16, b.Length - (p + 6 + len * 2 + 4))).SequenceEqual(CLSID_LINK.AsSpan(0, Math.Min(16, b.Length - (p + 6 + len * 2 + 4)))))
                cats.Add((p, t));
        }
        for (int p = 0; p + 16 < b.Length; p++)
        {
            if (!b.AsSpan(p, 16).SequenceEqual(CLSID_LINK)) continue;
            int inicioTrecho = fins.LastOrDefault(f => f < p); // 0 se for o primeiro trecho
            string cat = cats.LastOrDefault(c => c.pos < p && c.pos >= inicioTrecho).nome ?? "Tarefas";
            int lido = Atalho(b, p + 16, true, cat, res);
            if (lido > 0) p += 16 + lido - 1;
        }
        return res;
    }

    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int c, IntPtr fd, uint fl);
        void GetIDList(out IntPtr p); void SetIDList(IntPtr p);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder n, int c); void SetDescription(string n);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder d, int c); void SetWorkingDirectory(string d);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder a, int c); void SetArguments(string a);
        void GetHotkey(out short h); void SetHotkey(short h); void GetShowCmd(out int s); void SetShowCmd(int s);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder p, int c, out int i);
    }
    [ComImport, Guid("00000109-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPersistStream { void GetClassID(out Guid g); [PreserveSig] int IsDirty(); void Load(IStream s); void Save(IStream s, bool l); void GetSizeMax(out long t); }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore { void GetCount(out uint c); void GetAt(uint i, out PROPERTYKEY k); void GetValue(ref PROPERTYKEY k, out PROPVARIANT v); }
    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public uint pid; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] struct PROPVARIANT { [FieldOffset(0)] public ushort vt; [FieldOffset(8)] public IntPtr p; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);
    [DllImport("propsys.dll", CharSet = CharSet.Unicode)] static extern int PropVariantToStringAlloc(ref PROPVARIANT v, out IntPtr s);
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }

    static int Atalho(byte[] b, int ini, bool link, string cat, List<Item> res)
    {
        if (!link) return -1;
        var ms = new MemoryStream(b, ini, b.Length - ini, false);
        var obj = new ShellLink();
        try
        {
            ((IPersistStream)obj).Load(new Fluxo(ms));
            var sl = (IShellLinkW)obj;
            var sb = new StringBuilder(1024);
            sl.GetPath(sb, sb.Capacity, IntPtr.Zero, 0x4 /* SLGP_RAWPATH */); string alvo = Environment.ExpandEnvironmentVariables(sb.ToString());
            if (alvo == "") { sb.Clear(); sl.GetPath(sb, sb.Capacity, IntPtr.Zero, 0); alvo = sb.ToString(); }
            if (alvo == "") { try { sl.GetIDList(out var pidl); if (pidl != IntPtr.Zero) { var sp = new StringBuilder(1024); if (SHGetPathFromIDListW(pidl, sp)) alvo = sp.ToString(); Marshal.FreeCoTaskMem(pidl); } } catch { } }
            sb.Clear(); sl.GetArguments(sb, sb.Capacity); string args = sb.ToString();
            sb.Clear(); sl.GetWorkingDirectory(sb, sb.Capacity); string pasta = sb.ToString();
            string icoArq = ""; int icoIdx = 0;
            try { sb.Clear(); sl.GetIconLocation(sb, sb.Capacity, out icoIdx); icoArq = sb.ToString(); } catch { }
            string titulo = "";
            try
            {
                var k = new PROPERTYKEY { fmtid = new Guid("F29F85E0-4FF9-1068-AB91-08002B27B3D9"), pid = 2 }; // System.Title
                ((IPropertyStore)obj).GetValue(ref k, out var v);
                if (v.vt != 0 && PropVariantToStringAlloc(ref v, out var txt) == 0) { titulo = Marshal.PtrToStringUni(txt) ?? ""; Marshal.FreeCoTaskMem(txt); }
                PropVariantClear(ref v);
            }
            catch (Exception e) { if (descartados++ < 15) Dados.Log("saltos: título não leu: " + e.Message); }
            if (titulo == "") { sb.Clear(); sl.GetDescription(sb, sb.Capacity); titulo = sb.ToString(); }
            if (titulo.StartsWith("@")) titulo = Recurso(titulo);
            // nomes conhecidos quando o atalho não diz (Edge/Chrome/navegadores Chromium)
            if (titulo == "" && args.Contains("--inprivate")) titulo = "Nova janela InPrivate";
            if (titulo == "" && args.Contains("--incognito")) titulo = "Nova janela anônima";
            if (titulo == "" && (args.Contains("jumplist-new-window") || args.Contains("--new-window"))) titulo = "Nova janela";
            // sessões temporárias e navegadores embutidos de outros apps ficam de fora
            if (args.Contains(@"\Temp\") || alvo.EndsWith("msedgewebview2.exe", StringComparison.OrdinalIgnoreCase)) return (int)ms.Position;
            bool separador = false;
            try { var k2 = new PROPERTYKEY { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 6 }; ((IPropertyStore)obj).GetValue(ref k2, out var v2); separador = v2.vt == 11 && v2.p != IntPtr.Zero; PropVariantClear(ref v2); } catch { }
            if (titulo == "" && cat == "Recente" && alvo != "") titulo = Path.GetFileName(alvo.TrimEnd('\\')) is var nm && nm != "" ? nm : alvo;
            if (!separador && titulo != "" && alvo != "") res.Add(new Item(titulo, alvo, args, pasta, cat, icoArq, icoIdx));
            else if (!separador && descartados++ < 15) Dados.Log($"saltos: atalho sem {(titulo == "" ? "título" : "programa")} (\"{titulo}\" {alvo} {args})");
            return (int)ms.Position;
        }
        catch (Exception e) { if (descartados++ < 15) Dados.Log("saltos: atalho não abriu: " + e.Message); return -1; }
        finally { Marshal.ReleaseComObject(obj); }
    }

    static int descartados;
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool SHGetPathFromIDListW(IntPtr pidl, StringBuilder p);
    // ---------------------------------------------------------------- "Recente" automático do Windows
    // %APPDATA%\Microsoft\Windows\Recent\AutomaticDestinations\<id>.automaticDestinations-ms (arquivo OLE: cada atalho é
    // um fluxo numerado; "DestList" diz a ordem). O <id> é um CRC-64 do id do app em MAIÚSCULAS (UTF-16), conferido:
    // {1AC14E77-…}\NOTEPAD.EXE = 9b9cdc69c1c24e2b (Bloco de Notas) e {F38BF404-…}\EXPLORER.EXE = 1b4dd67f29cb1962 (Explorador).
    static ulong Crc64(string s)
    {
        ulong crc = ulong.MaxValue;
        foreach (var b in Encoding.Unicode.GetBytes(s.ToUpperInvariant()))
        {
            crc ^= b;
            for (int i = 0; i < 8; i++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0x92C64265D32139A4UL : crc >> 1;
        }
        return crc;
    }
    static readonly (string pasta, string guid)[] Pastas =
    {
        (Environment.GetFolderPath(Environment.SpecialFolder.System), "{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}"),
        (Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), "{D65231B0-B2F1-4857-A4CE-A8E7C6EA7D27}"),
        (Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}"),
        (Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "{6D809377-6AF0-444B-8957-A3773F02200E}"),
        (Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "{F1B32785-6FBA-4FCF-9D55-7B8E7F157091}"),
        (Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "{3EB685DB-65F9-4CF6-A03A-E3EF65729F3D}"),
        (Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "{62AB5D82-FDC1-4DC3-A9DD-070D1D495D97}"),
        (Environment.GetFolderPath(Environment.SpecialFolder.Windows), "{F38BF404-1D43-42F2-9305-67DE0B28FC23}"),
        (Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "{5E6C858F-0E22-4760-9AFE-EA3317B67173}"),
    };
    static IEnumerable<string> Ids(string exe, long janela)
    {
        var l = new List<string>();
        if (janela != 0) { var a = AumidJanela(new IntPtr(janela)); if (a != "") l.Add(a); }
        if (exe == "") return l.Select(x => Crc64(x).ToString("x16"));
        foreach (var (pasta, guid) in Pastas)
            if (pasta != "" && exe.StartsWith(pasta.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) l.Add(guid + exe[pasta.TrimEnd('\\').Length..]);
        l.Add(exe);
        if (Path.GetFileName(exe).Equals("explorer.exe", StringComparison.OrdinalIgnoreCase)) return new[] { "f01b4d95cf55d32a", "5f7b5f1e01b83767" }.Concat(l.Select(x => Crc64(x).ToString("x16")));
        return l.Select(x => Crc64(x).ToString("x16"));
    }

    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IPropertyStore ps);
    public static string AumidJanela(IntPtr h)
    {
        try
        {
            var iid = typeof(IPropertyStore).GUID;
            if (SHGetPropertyStoreForWindow(h, ref iid, out var ps) != 0 || ps == null) return "";
            var k = new PROPERTYKEY { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 };
            ps.GetValue(ref k, out var v); string r = "";
            if (v.vt != 0 && PropVariantToStringAlloc(ref v, out var t) == 0) { r = Marshal.PtrToStringUni(t) ?? ""; Marshal.FreeCoTaskMem(t); }
            PropVariantClear(ref v); Marshal.ReleaseComObject(ps);
            return r;
        }
        catch { return ""; }
    }

    [ComImport, Guid("0000000b-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IStorage
    {
        void CreateStream(string n, uint m, uint r1, uint r2, out IStream s);
        void OpenStream([MarshalAs(UnmanagedType.LPWStr)] string n, IntPtr r1, uint modo, uint r2, out IStream s);
        void CreateStorage(string n, uint m, uint r1, uint r2, out IStorage s);
        void OpenStorage(string n, IStorage p, uint m, IntPtr ex, uint r, out IStorage s);
        void CopyTo(uint c, IntPtr ex, IntPtr snb, IStorage d);
        void MoveElementTo(string n, IStorage d, string nn, uint f);
        void Commit(uint f); void Revert();
        void EnumElements(uint r1, IntPtr r2, uint r3, out IEnumSTATSTG e);
    }
    [ComImport, Guid("0000000d-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnumSTATSTG { [PreserveSig] int Next(uint n, [Out, MarshalAs(UnmanagedType.LPArray)] System.Runtime.InteropServices.ComTypes.STATSTG[] e, out uint pegou); }
    [DllImport("ole32.dll", CharSet = CharSet.Unicode)] static extern int StgOpenStorage(string nome, IntPtr pri, uint modo, IntPtr snb, uint r, out IStorage s);

    static readonly Dictionary<string, (DateTime quando, List<Item> itens)> recentesCache = new();
    // id da lista do Iniciar → programa (o atalho do Iniciar aponta para ele)
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetPropertyStoreFromParsingName(string caminho, IntPtr bc, int flags, ref Guid iid, out IPropertyStore ps);
    static string ExeDoApp(string app)
    {
        try
        {
            var iid = typeof(IPropertyStore).GUID;
            if (SHGetPropertyStoreFromParsingName("shell:AppsFolder\\" + app, IntPtr.Zero, 0, ref iid, out var ps) != 0 || ps == null) return "";
            var k = new PROPERTYKEY { fmtid = new Guid("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25"), pid = 2 }; // System.Link.TargetParsingPath
            ps.GetValue(ref k, out var v); string r = "";
            if (v.vt != 0 && PropVariantToStringAlloc(ref v, out var t) == 0) { r = Marshal.PtrToStringUni(t) ?? ""; Marshal.FreeCoTaskMem(t); }
            PropVariantClear(ref v); Marshal.ReleaseComObject(ps);
            return r.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? r : "";
        }
        catch { return ""; }
    }

    static readonly HashSet<string> avisados = new();
    static List<Item> Recentes(string exe, long janela, string app = "")
    {
        string pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Recent\AutomaticDestinations");
        var ids = Ids(exe, janela).ToList();
        if (app != "") ids.Insert(0, Crc64(app).ToString("x16"));
        bool achou = ids.Any(id => File.Exists(Path.Combine(pasta, id + ".automaticDestinations-ms")));
        lock (avisados) if (avisados.Add(exe + "|" + app)) Dados.Log($"saltos: recentes de {Path.GetFileName(exe)}{(app != "" ? " / " + app : "")}: " + (achou ? "achei" : "nenhum arquivo") + " (" + string.Join(",", ids.Distinct().Take(5)) + ")");
        foreach (var id in ids.Distinct())
        {
            string f = Path.Combine(pasta, id + ".automaticDestinations-ms");
            if (!File.Exists(f)) continue;
            lock (recentesCache) if (recentesCache.TryGetValue(f, out var c) && (DateTime.Now - c.quando).TotalSeconds < 20) return c.itens;
            var l = LerAutomatico(f);
            lock (recentesCache) recentesCache[f] = (DateTime.Now, l);
            if (l.Count > 0) return l;
        }
        return new();
    }

    static List<Item> LerAutomatico(string f)
    {
        var res = new List<(Item it, long ordem)>();
        string copia = Path.Combine(Path.GetTempPath(), "ilhota-jl-" + Path.GetFileName(f));
        try
        {
            File.Copy(f, copia, true); // o Explorer pode estar com o original aberto
            if (StgOpenStorage(copia, IntPtr.Zero, 0x10 /* leitura, exclusivo */, IntPtr.Zero, 0, out var stg) != 0) return new();
            try
            {
                stg.EnumElements(0, IntPtr.Zero, 0, out var en);
                var nomes = new List<string>(); var um = new System.Runtime.InteropServices.ComTypes.STATSTG[1];
                while (en.Next(1, um, out uint n) == 0 && n == 1) nomes.Add(um[0].pwcsName);
                Marshal.ReleaseComObject(en);
                var ordem = Ordem(stg); // número do fluxo → quando (mais novo = maior); fixados vão primeiro
                foreach (var nome in nomes)
                {
                    if (nome.Equals("DestList", StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        stg.OpenStream(nome, IntPtr.Zero, 0x10, 0, out var st);
                        var ms = new MemoryStream();
                        var buf = new byte[65536]; IntPtr lido = Marshal.AllocHGlobal(4);
                        try { while (true) { st.Read(buf, buf.Length, lido); int k = Marshal.ReadInt32(lido); if (k <= 0) break; ms.Write(buf, 0, k); } }
                        finally { Marshal.FreeHGlobal(lido); Marshal.ReleaseComObject(st); }
                        var b = ms.ToArray(); var um2 = new List<Item>();
                        Atalho(b, 0, true, "Recente", um2);
                        if (um2.Count == 0) continue;
                        var it = um2[0];
                        string titulo = it.Args == "" && it.Titulo == "" ? Path.GetFileName(it.Alvo) : it.Titulo;
                        long chave = long.TryParse(nome, System.Globalization.NumberStyles.HexNumber, null, out var num) && ordem.TryGetValue(num, out var o) ? o : num;
                        res.Add((it with { Titulo = titulo }, chave));
                    }
                    catch { }
                }
            }
            finally { Marshal.ReleaseComObject(stg); }
        }
        catch (Exception e) { Dados.Log("saltos (recentes): " + e.Message); }
        finally { try { File.Delete(copia); } catch { } }
        return res.OrderByDescending(x => x.ordem).Select(x => x.it).Take(8).ToList();
    }

    // DestList: cabeçalho de 32 bytes; cada registro tem o número do fluxo (@88), a hora do último uso (@100) e se está
    // fixado (@108, -1 = não); depois o tamanho do caminho (@128) + caminho em UTF-16 (+4 bytes nas versões novas).
    static Dictionary<long, long> Ordem(IStorage stg)
    {
        var r = new Dictionary<long, long>();
        try
        {
            stg.OpenStream("DestList", IntPtr.Zero, 0x10, 0, out var st);
            var ms = new MemoryStream(); var buf = new byte[65536]; IntPtr lido = Marshal.AllocHGlobal(4);
            try { while (true) { st.Read(buf, buf.Length, lido); int k = Marshal.ReadInt32(lido); if (k <= 0) break; ms.Write(buf, 0, k); } }
            finally { Marshal.FreeHGlobal(lido); Marshal.ReleaseComObject(st); }
            var b = ms.ToArray(); int versao = BitConverter.ToInt32(b, 0), p = 32;
            while (p + 130 <= b.Length)
            {
                long num = BitConverter.ToInt32(b, p + 88);
                long quando = BitConverter.ToInt64(b, p + 100);
                int fixo = BitConverter.ToInt32(b, p + 108);
                int len = BitConverter.ToUInt16(b, p + 128);
                r[num] = fixo >= 0 ? long.MaxValue - fixo : quando;
                p += 130 + len * 2 + (versao >= 3 ? 4 : 0);
            }
        }
        catch { }
        return r;
    }

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int SHLoadIndirectString(string fonte, StringBuilder saida, int tam, IntPtr r);
    static string Recurso(string s) { var sb = new StringBuilder(512); return SHLoadIndirectString(s, sb, sb.Capacity, IntPtr.Zero) == 0 ? sb.ToString() : ""; }

    // IStream mínimo por cima de um MemoryStream (só leitura)
    sealed class Fluxo : IStream
    {
        readonly Stream s; public Fluxo(Stream s) { this.s = s; }
        public void Read(byte[] pv, int cb, IntPtr pcbRead) { int n = s.Read(pv, 0, cb); if (pcbRead != IntPtr.Zero) Marshal.WriteInt32(pcbRead, n); }
        public void Seek(long dlibMove, int dwOrigin, IntPtr plibNewPosition) { long r = s.Seek(dlibMove, (SeekOrigin)dwOrigin); if (plibNewPosition != IntPtr.Zero) Marshal.WriteInt64(plibNewPosition, r); }
        public void Stat(out System.Runtime.InteropServices.ComTypes.STATSTG st, int f) { st = new() { cbSize = s.Length, type = 2 }; }
        public void Write(byte[] pv, int cb, IntPtr p) => throw new NotSupportedException();
        public void SetSize(long n) => throw new NotSupportedException();
        public void CopyTo(IStream d, long cb, IntPtr r, IntPtr w) => throw new NotSupportedException();
        public void Commit(int f) { }
        public void Revert() { }
        public void LockRegion(long o, long cb, int t) { }
        public void UnlockRegion(long o, long cb, int t) { }
        public void Clone(out IStream c) => throw new NotSupportedException();
    }
}
