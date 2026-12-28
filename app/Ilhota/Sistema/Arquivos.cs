// O motor do explorador da Ilhota: listar, procurar, copiar, mover, renomear, apagar, desfazer, Lixeira e ZIP.
// Copiar, mover e apagar usam a mesma operação do Explorador do Windows (IFileOperation): respeita permissões,
// atalhos e a Lixeira. As perguntas (já existe um arquivo igual?) e o andamento são da nossa página.
using System.Collections.Concurrent;
using System.IO.Compression;
using System.IO.Enumeration;
using System.Runtime.InteropServices;

namespace Ilhota.Sistema;

static class Arquivos
{
    // ---------------------------------------------------------------- listar
    static readonly EnumerationOptions TUDO = new() { IgnoreInaccessible = false, AttributesToSkip = 0, ReturnSpecialDirectories = false };
    static readonly EnumerationOptions FUNDO = new() { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System, RecurseSubdirectories = true, ReturnSpecialDirectories = false };
    static readonly DateTime ZERO = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    static long Ms(DateTimeOffset d) => (long)(d.UtcDateTime - ZERO).TotalMilliseconds;

    // [nome, é pasta, tamanho, mudou em, oculto, caminho (só na procura)]
    static object[] Linha(ref FileSystemEntry e) => new object[] { e.FileName.ToString(), e.IsDirectory ? 1 : 0, e.IsDirectory ? 0L : e.Length, Ms(e.LastWriteTimeUtc), (e.Attributes & FileAttributes.Hidden) != 0 ? 1 : 0 };
    public static object Listar(string pasta, bool ocultos)
    {
        try
        {
            var l = new FileSystemEnumerable<object[]>(pasta, (ref FileSystemEntry e) => Linha(ref e), TUDO)
            {
                ShouldIncludePredicate = (ref FileSystemEntry e) => (e.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != (FileAttributes.Hidden | FileAttributes.System) && (ocultos || (e.Attributes & FileAttributes.Hidden) == 0),
            }.ToList();
            // a área de trabalho é a soma de duas pastas: a da pessoa e a que vale para todos do PC (é lá que os instaladores põem o atalho)
            if (EhMesa(pasta) && Conhecida(MESA_DE_TODOS) is { } comum) try { l.AddRange(new FileSystemEnumerable<object[]>(comum, (ref FileSystemEntry e) => Linha(ref e).Append(e.ToFullPath()).ToArray(), TUDO) { ShouldIncludePredicate = (ref FileSystemEntry e) => (e.Attributes & FileAttributes.System) == 0 && (ocultos || (e.Attributes & FileAttributes.Hidden) == 0) }); } catch { }
            return new { caminho = pasta, itens = l };
        }
        catch (UnauthorizedAccessException) { return new { caminho = pasta, erro = "acesso" }; }
        catch (DirectoryNotFoundException) { return new { caminho = pasta, erro = "sumiu" }; }
        catch (Exception e) { return new { caminho = pasta, erro = "outro", texto = e.Message }; }
    }

    static string Sem(string s) { var d = s.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD); return new string(d.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()); }
    // procura pelo nome em todas as pastas de dentro; manda aos poucos
    public static void Procurar(string raiz, string q, bool ocultos, CancellationToken fim, Action<List<object[]>, bool> achou)
    {
        var partes = Sem(q).Split(' ', StringSplitOptions.RemoveEmptyEntries); var lote = new List<object[]>(); int total = 0; var t = Environment.TickCount64;
        try
        {
            foreach (var x in new FileSystemEnumerable<object[]>(raiz, (ref FileSystemEntry e) => Linha(ref e).Append(e.ToFullPath()).ToArray(), FUNDO)
            {
                ShouldRecursePredicate = (ref FileSystemEntry e) => !fim.IsCancellationRequested && (ocultos || (e.Attributes & FileAttributes.Hidden) == 0),
                ShouldIncludePredicate = (ref FileSystemEntry e) => { if (!ocultos && (e.Attributes & FileAttributes.Hidden) != 0) return false; var n = Sem(e.FileName.ToString()); foreach (var p in partes) if (!n.Contains(p)) return false; return true; },
            })
            {
                if (fim.IsCancellationRequested) return;
                lote.Add(x); total++;
                if (lote.Count >= 200 || Environment.TickCount64 - t > 250) { achou(lote, false); lote = new(); t = Environment.TickCount64; }
                if (total >= 5000) break;
            }
        }
        catch (Exception e) { Dados.Log("explorador (procurar): " + e.Message); }
        if (!fim.IsCancellationRequested) achou(lote, true);
    }

    public static long TamanhoDe(string caminho, CancellationToken fim, ref long n)
    {
        if (File.Exists(caminho)) { n++; return new FileInfo(caminho).Length; }
        long s = 0; try { foreach (var l in new FileSystemEnumerable<long>(caminho, (ref FileSystemEntry e) => e.IsDirectory ? 0 : e.Length, new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint })) { s += l; n++; if (fim.IsCancellationRequested) break; } } catch { }
        return s;
    }

    // ---------------------------------------------------------------- lugares do lado
    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id, uint f, IntPtr t, out IntPtr p);
    public static string Conhecida(string guid) { var g = new Guid(guid); if (SHGetKnownFolderPath(ref g, 0x4000, IntPtr.Zero, out var p) != 0) return null; var s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); return s; }
    const string MESA_DE_TODOS = "C4AA340D-F20F-4863-AFEF-F87EF2E6BA25";
    public static bool EhMesa(string p) => string.Equals(p.TrimEnd('\\'), Conhecida("B4BFCC3A-DB2C-424C-B029-7FE99A87C641")?.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
    public static string MesaDeTodos => Conhecida(MESA_DE_TODOS);
    public static object Lugares()
    {
        var l = new List<object>();
        foreach (var (id, nome, ic) in new[] { ("B4BFCC3A-DB2C-424C-B029-7FE99A87C641", "Área de trabalho", "mesa"), ("374DE290-123F-4565-9164-39C4925E467B", "Downloads", "baixados"), ("FDD39AD0-238F-46AF-ADB4-6C85480369C7", "Documentos", "doc"), ("33E28130-4E1E-4676-835A-98395C3BC3BB", "Imagens", "fotos"), ("4BD8D571-6D19-48D3-BE97-422220080E43", "Músicas", "musica"), ("18989B1D-99B5-455B-841C-AB7C74E4DDFC", "Vídeos", "videos") })
        { var p = Conhecida(id); if (p != null && Directory.Exists(p)) l.Add(new { nome, ic, caminho = p }); }
        var d = new List<object>();
        foreach (var x in DriveInfo.GetDrives())
            try { if (!x.IsReady) continue; string rot = x.VolumeLabel; d.Add(new { nome = (rot != "" ? rot : x.DriveType switch { DriveType.Removable => "Pendrive", DriveType.Network => "Rede", DriveType.CDRom => "Disco", _ => "Disco local" }) + " (" + x.Name[..2] + ")", ic = x.DriveType == DriveType.Network ? "rede" : "disco", caminho = x.RootDirectory.FullName, total = x.TotalSize, livre = x.AvailableFreeSpace }); } catch { }
        return new { pastas = l, discos = d, drive = Prateleira.Drive(), casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), lixeira = Limpeza.ItensLixeira() };
    }

    // ---------------------------------------------------------------- operações do Windows
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItem
    {
        [PreserveSig] int BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        [PreserveSig] int GetParent(out IShellItem ppsi);
        [PreserveSig] int GetDisplayName(uint sigdn, out IntPtr nome);
        [PreserveSig] int GetAttributes(uint mask, out uint attrs);
        [PreserveSig] int Compare(IShellItem psi, uint hint, out int order);
    }
    [ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperation
    {
        void Advise(IFileOperationProgressSink s, out uint c); void Unadvise(uint c); void SetOperationFlags(uint f);
        void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string m); void SetProgressDialog(IntPtr d); void SetProperties(IntPtr a); void SetOwnerWindow(IntPtr h);
        void ApplyPropertiesToItem(IShellItem i); void ApplyPropertiesToItems(IntPtr i);
        void RenameItem(IShellItem i, [MarshalAs(UnmanagedType.LPWStr)] string n, IFileOperationProgressSink s); void RenameItems(IntPtr i, [MarshalAs(UnmanagedType.LPWStr)] string n);
        void MoveItem(IShellItem i, IShellItem d, [MarshalAs(UnmanagedType.LPWStr)] string n, IFileOperationProgressSink s); void MoveItems(IntPtr i, IShellItem d);
        void CopyItem(IShellItem i, IShellItem d, [MarshalAs(UnmanagedType.LPWStr)] string n, IFileOperationProgressSink s); void CopyItems(IntPtr i, IShellItem d);
        void DeleteItem(IShellItem i, IFileOperationProgressSink s); void DeleteItems(IntPtr i);
        void NewItem(IShellItem d, uint a, [MarshalAs(UnmanagedType.LPWStr)] string n, [MarshalAs(UnmanagedType.LPWStr)] string t, IFileOperationProgressSink s);
        [PreserveSig] int PerformOperations(); void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool a);
    }
    [ComImport, Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IFileOperationProgressSink
    {
        [PreserveSig] int StartOperations(); [PreserveSig] int FinishOperations(int hr);
        [PreserveSig] int PreRenameItem(uint f, IShellItem i, [MarshalAs(UnmanagedType.LPWStr)] string n); [PreserveSig] int PostRenameItem(uint f, IShellItem i, [MarshalAs(UnmanagedType.LPWStr)] string n, int hr, IShellItem novo);
        [PreserveSig] int PreMoveItem(uint f, IShellItem i, IShellItem d, [MarshalAs(UnmanagedType.LPWStr)] string n); [PreserveSig] int PostMoveItem(uint f, IShellItem i, IShellItem d, [MarshalAs(UnmanagedType.LPWStr)] string n, int hr, IShellItem novo);
        [PreserveSig] int PreCopyItem(uint f, IShellItem i, IShellItem d, [MarshalAs(UnmanagedType.LPWStr)] string n); [PreserveSig] int PostCopyItem(uint f, IShellItem i, IShellItem d, [MarshalAs(UnmanagedType.LPWStr)] string n, int hr, IShellItem novo);
        [PreserveSig] int PreDeleteItem(uint f, IShellItem i); [PreserveSig] int PostDeleteItem(uint f, IShellItem i, int hr, IShellItem novo);
        [PreserveSig] int PreNewItem(uint f, IShellItem d, [MarshalAs(UnmanagedType.LPWStr)] string n); [PreserveSig] int PostNewItem(uint f, IShellItem d, [MarshalAs(UnmanagedType.LPWStr)] string n, [MarshalAs(UnmanagedType.LPWStr)] string t, uint a, int hr, IShellItem novo);
        [PreserveSig] int UpdateProgress(uint total, uint feito); [PreserveSig] int ResetTimer(); [PreserveSig] int PauseTimer(); [PreserveSig] int ResumeTimer();
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string p, IntPtr b, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItem i);
    static IShellItem Item(string p) { var g = typeof(IShellItem).GUID; SHCreateItemFromParsingName(p, IntPtr.Zero, ref g, out var i); return i; }
    static string Caminho(IShellItem i) { if (i == null || i.GetDisplayName(0x80058000, out var p) != 0) return null; var s = Marshal.PtrToStringUni(p); Marshal.FreeCoTaskMem(p); return s; }

    // [ClassInterface None]: o Windows só enxerga a interface do andamento
    [ClassInterface(ClassInterfaceType.None)]
    sealed class Andamento : IFileOperationProgressSink
    {
        public Action<uint, uint> Mudou; public CancellationToken Fim; public readonly List<(string de, string para, int hr)> Feitos = new();
        int Seguir => Fim.IsCancellationRequested ? unchecked((int)0x80270000) : 0; // cancelado pela pessoa
        int Fez(IShellItem i, int hr, IShellItem novo) { lock (Feitos) Feitos.Add((Caminho(i), Caminho(novo), hr)); return 0; }
        public int StartOperations() => 0; public int FinishOperations(int hr) => 0;
        public int PreRenameItem(uint f, IShellItem i, string n) => Seguir; public int PostRenameItem(uint f, IShellItem i, string n, int hr, IShellItem novo) => Fez(i, hr, novo);
        public int PreMoveItem(uint f, IShellItem i, IShellItem d, string n) => Seguir; public int PostMoveItem(uint f, IShellItem i, IShellItem d, string n, int hr, IShellItem novo) => Fez(i, hr, novo);
        public int PreCopyItem(uint f, IShellItem i, IShellItem d, string n) => Seguir; public int PostCopyItem(uint f, IShellItem i, IShellItem d, string n, int hr, IShellItem novo) => Fez(i, hr, novo);
        public int PreDeleteItem(uint f, IShellItem i) => Seguir; public int PostDeleteItem(uint f, IShellItem i, int hr, IShellItem novo) => Fez(i, hr, novo);
        public int PreNewItem(uint f, IShellItem d, string n) => Seguir; public int PostNewItem(uint f, IShellItem d, string n, string t, uint a, int hr, IShellItem novo) => 0;
        public int UpdateProgress(uint total, uint feito) { Mudou?.Invoke(total, feito); return Seguir; }
        public int ResetTimer() => 0; public int PauseTimer() => 0; public int ResumeTimer() => 0;
    }

    public static Task<T> Sta<T>(Func<T> f)
    {
        var t = new TaskCompletionSource<T>(); var th = new Thread(() => { try { t.SetResult(f()); } catch (Exception e) { t.SetException(e); } }) { IsBackground = true }; th.SetApartmentState(ApartmentState.STA); th.Start(); return t.Task;
    }

    public record Resultado(bool ok, bool parou, string erro, List<(string de, string para)> feitos);
    // tipo: copiar | mover | lixeira | apagar. conflito: trocar (por cima) | ambos (fica com os dois)
    public static Resultado Fazer(string tipo, IReadOnlyList<string> itens, string destino, string conflito, IntPtr dono, bool doWindows, CancellationToken fim, Action<uint, uint> andou)
    {
        var op = (IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3ad05575-8857-4850-9277-11b85bdb8e09"))!)!; var s = new Andamento { Mudou = andou, Fim = fim };
        try
        {
            uint fl = 0x200; // cria pastas sem perguntar
            // doWindows: sem permissão, deixa o próprio Windows mostrar a janela dele (e pedir o administrador)
            fl |= doWindows ? 0x40u | 0x40000u : 0x10u | 0x4u | 0x400u;
            if (conflito == "ambos") fl |= 0x8;
            if (tipo == "lixeira") fl |= 0x40 | 0x80000 | 0x4000; else if (tipo != "apagar") fl |= 0x40;
            op.SetOperationFlags(fl); if (dono != IntPtr.Zero) op.SetOwnerWindow(dono);
            op.Advise(s, out uint c);
            var d = destino != null ? Item(destino) : null;
            foreach (var p in itens)
            {
                IShellItem i; try { i = Item(p); } catch { continue; } // sumiu enquanto isso
                if (tipo == "copiar") op.CopyItem(i, d, null, null); else if (tipo == "mover") op.MoveItem(i, d, null, null); else op.DeleteItem(i, null);
            }
            int hr = op.PerformOperations(); op.GetAnyOperationsAborted(out bool parou); try { op.Unadvise(c); } catch { }
            var pedidos = itens.Select(Limpo).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var feitos = s.Feitos.Where(x => x.hr >= 0 && x.de != null && pedidos.Contains(Limpo(x.de))).Select(x => (x.de, x.para)).ToList();
            int ruim = s.Feitos.Where(x => x.hr < 0).Select(x => x.hr).FirstOrDefault(); if (ruim == 0 && hr < 0) ruim = hr;
            return new(ruim == 0 && !parou, parou && fim.IsCancellationRequested, ruim == 0 ? null : Erro(ruim), feitos);
        }
        finally { Marshal.FinalReleaseComObject(op); }
    }
    static string Limpo(string p) => p.TrimEnd('\\');
    static string Erro(int hr) => unchecked((uint)hr) switch
    {
        0x80070005 or 0x80270022 or 0x80270021 or 0x80270023 => "acesso", 0x80070020 or 0x80070021 or 0x80270024 or 0x80270025 => "uso", 0x80070070 or 0x80270031 => "cheio",
        0x80270000 => "parou", 0x800700CE or 0x80270026 or 0x80270027 => "comprido", 0x80270029 or 0x80070052 => "mesmo", 0x80070002 or 0x80070003 => "sumiu", _ => "0x" + hr.ToString("X8"),
    };

    // ---------------------------------------------------------------- desfazer
    record Feito(string texto, string tipo, List<(string de, string para)> itens);
    static readonly List<Feito> feitos = new();
    static void Guardar(string texto, string tipo, List<(string, string)> l) { if (l.Count == 0) return; lock (feitos) { feitos.Add(new(texto, tipo, l)); if (feitos.Count > 50) feitos.RemoveAt(0); } }
    static string Quantos(int n, string um) => n == 1 ? um : n + " itens";
    static string Nome(string p) => Path.GetFileName(Limpo(p)) is { Length: > 0 } n ? n : p;

    public static Resultado FazerGuardando(string tipo, IReadOnlyList<string> itens, string destino, string conflito, IntPtr dono, bool doWindows, CancellationToken fim, Action<uint, uint> andou)
    {
        var r = Fazer(tipo, itens, destino, conflito, dono, doWindows, fim, andou);
        var l = r.feitos; if (l.Count == 0) return r;
        if (tipo == "lixeira") Guardar("apagar " + Quantos(l.Count, Nome(l[0].de)), "lixeira", l);
        else if (tipo is "copiar" or "mover" && conflito != "trocar") Guardar(tipo + " " + Quantos(l.Count, Nome(l[0].de)), tipo, l.Where(x => x.para != null).ToList());
        return r;
    }
    public static string UltimoFeito() { lock (feitos) return feitos.Count > 0 ? feitos[^1].texto : null; }
    public static object Desfazer(IntPtr dono)
    {
        Feito f; lock (feitos) { if (feitos.Count == 0) return new { ok = false, nada = true }; f = feitos[^1]; feitos.RemoveAt(feitos.Count - 1); }
        int bem = 0;
        foreach (var (de, para) in f.itens)
            try
            {
                switch (f.tipo)
                {
                    case "copiar" or "novo": if (Fazer("lixeira", new[] { para }, null, null, dono, false, default, null).ok) bem++; break;
                    case "mover": { string pasta = Path.GetDirectoryName(Limpo(de)); if (!Directory.Exists(pasta)) break; if (Path.GetFileName(Limpo(para)).Equals(Path.GetFileName(Limpo(de)), StringComparison.OrdinalIgnoreCase)) { if (Fazer("mover", new[] { para }, pasta, "ambos", dono, false, default, null).ok) bem++; } else { string livre = Livre(pasta, Path.GetFileName(Limpo(de))); if (Directory.Exists(para)) Directory.Move(para, livre); else File.Move(para, livre); bem++; } break; }
                    case "renomear": if (Existe(de) && !Limpo(de).Equals(Limpo(para), StringComparison.OrdinalIgnoreCase)) break; if (Directory.Exists(para)) MoverPasta(para, de); else File.Move(para, de); bem++; break;
                    case "lixeira": if (Restaurar(de)) bem++; break;
                }
            }
            catch (Exception e) { Dados.Log("explorador (desfazer): " + e.Message); }
        return new { ok = bem == f.itens.Count, f.texto, bem };
    }
    static bool Existe(string p) => File.Exists(p) || Directory.Exists(p);
    // só mudar maiúsculas de uma pasta precisa de um passo no meio
    static void MoverPasta(string de, string para) { if (de.Equals(para, StringComparison.OrdinalIgnoreCase)) { string m = de + "~" + Guid.NewGuid().ToString("N")[..6]; Directory.Move(de, m); Directory.Move(m, para); } else Directory.Move(de, para); }
    public static string Livre(string pasta, string nome)
    {
        string p = Path.Combine(pasta, nome); if (!Existe(p)) return p;
        string ext = Path.GetExtension(nome), b = Path.GetFileNameWithoutExtension(nome); if (b == "") { b = nome; ext = ""; }
        for (int i = 2; ; i++) { p = Path.Combine(pasta, $"{b} ({i}){ext}"); if (!Existe(p)) return p; }
    }

    // ---------------------------------------------------------------- criar e renomear
    static readonly string[] RESERVADOS = "CON PRN AUX NUL COM1 COM2 COM3 COM4 COM5 COM6 COM7 COM8 COM9 LPT1 LPT2 LPT3 LPT4 LPT5 LPT6 LPT7 LPT8 LPT9".Split(' ');
    public static string NomeRuim(string n)
    {
        if (string.IsNullOrWhiteSpace(n) || n is "." or "..") return "Escreva um nome.";
        if (n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return "O nome não pode ter \\ / : * ? \" < > |";
        if (n.EndsWith('.') || n.EndsWith(' ')) return "O nome não pode terminar com ponto ou espaço.";
        return RESERVADOS.Contains(n.Split('.')[0].ToUpperInvariant()) ? "O Windows não aceita esse nome." : null;
    }
    static object Explica(Exception e) => new { ok = false, erro = e is UnauthorizedAccessException ? "acesso" : e is PathTooLongException ? "comprido" : unchecked((uint)e.HResult) is 0x80070020 or 0x80070021 ? "uso" : "outro", texto = e.Message };
    public static object Renomear(string p, string nome)
    {
        var ruim = NomeRuim(nome); if (ruim != null) return new { ok = false, texto = ruim };
        string novo = Path.Combine(Path.GetDirectoryName(Limpo(p))!, nome); if (novo == p) return new { ok = true, caminho = p };
        if (Existe(novo) && !novo.Equals(p, StringComparison.OrdinalIgnoreCase)) return new { ok = false, texto = "Já existe um item com esse nome." };
        try { if (Directory.Exists(p)) MoverPasta(p, novo); else File.Move(p, novo); Guardar("renomear " + nome, "renomear", new() { (p, novo) }); return new { ok = true, caminho = novo }; }
        catch (Exception e) { return Explica(e); }
    }
    public static object Criar(string pasta, string nome, bool ehPasta)
    {
        try { string p = Livre(pasta, nome); if (ehPasta) Directory.CreateDirectory(p); else using (File.Create(p)) { } Guardar("criar " + Nome(p), "novo", new() { (null, p) }); return new { ok = true, caminho = p }; }
        catch (Exception e) { return Explica(e); }
    }

    // ---------------------------------------------------------------- Lixeira (os arquivos $I dizem de onde veio cada $R)
    static string MinhaLixeira(string raiz) => Path.Combine(raiz, "$Recycle.Bin", System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value);
    record Jogado(string info, string dado, string original, long tamanho, DateTime quando);
    static List<Jogado> LerLixeira()
    {
        var l = new List<Jogado>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady || d.DriveType is not (DriveType.Fixed or DriveType.Removable)) continue; var p = MinhaLixeira(d.RootDirectory.FullName); if (!Directory.Exists(p)) continue;
                foreach (var f in Directory.EnumerateFiles(p, "$I*"))
                    try
                    {
                        var b = File.ReadAllBytes(f); if (b.Length < 28) continue; long v = BitConverter.ToInt64(b, 0);
                        string nome = v >= 2 ? System.Text.Encoding.Unicode.GetString(b, 28, Math.Min(b.Length - 28, BitConverter.ToInt32(b, 24) * 2)) : System.Text.Encoding.Unicode.GetString(b, 24, b.Length - 24);
                        string r = Path.Combine(p, "$R" + Path.GetFileName(f)[2..]); if (!Existe(r)) continue;
                        l.Add(new(f, r, nome.TrimEnd('\0'), BitConverter.ToInt64(b, 8), DateTime.FromFileTimeUtc(BitConverter.ToInt64(b, 16))));
                    }
                    catch { }
            }
            catch { }
        }
        return l;
    }
    public static object Lixeira() => new { caminho = "lixeira", itens = LerLixeira().OrderByDescending(x => x.quando).Select(x => new object[] { Nome(x.original), Directory.Exists(x.dado) ? 1 : 0, x.tamanho, (long)(x.quando - ZERO).TotalMilliseconds, 0, x.dado, x.original }).ToList() };
    static bool Volta(Jogado j)
    {
        string pasta = Path.GetDirectoryName(j.original)!; Directory.CreateDirectory(pasta); string p = Livre(pasta, Path.GetFileName(j.original));
        if (Directory.Exists(j.dado)) Directory.Move(j.dado, p); else File.Move(j.dado, p); try { File.Delete(j.info); } catch { } return true;
    }
    static bool Restaurar(string original) { var j = LerLixeira().Where(x => x.original.Equals(Limpo(original), StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.quando).FirstOrDefault(); return j != null && Volta(j); }
    public static object RestaurarDados(IEnumerable<string> dados)
    {
        var q = dados.ToHashSet(StringComparer.OrdinalIgnoreCase); int bem = 0, mal = 0; foreach (var j in LerLixeira().Where(x => q.Contains(x.dado))) try { Volta(j); bem++; } catch (Exception e) { mal++; Dados.Log("explorador (restaurar): " + e.Message); }
        return new { ok = mal == 0, bem };
    }
    public static object ApagarDados(IEnumerable<string> dados)
    {
        var q = dados.ToHashSet(StringComparer.OrdinalIgnoreCase); int mal = 0; foreach (var j in LerLixeira().Where(x => q.Contains(x.dado))) try { if (Directory.Exists(j.dado)) Directory.Delete(j.dado, true); else File.Delete(j.dado); File.Delete(j.info); } catch { mal++; }
        return new { ok = mal == 0 };
    }
    // pendrive e pasta de rede não têm Lixeira: apagar ali não tem volta
    public static bool TemLixeira(string p) { try { return new DriveInfo(Path.GetPathRoot(p)!).DriveType == DriveType.Fixed; } catch { return false; } }

    // ---------------------------------------------------------------- ZIP
    public static object Compactar(IReadOnlyList<string> itens, CancellationToken fim, Action<uint, uint> andou)
    {
        string pasta = Path.GetDirectoryName(Limpo(itens[0]))!, zip = Livre(pasta, (itens.Count == 1 ? Path.GetFileNameWithoutExtension(Limpo(itens[0])) : Nome(pasta).Replace(":", "").Replace("\\", "")) + ".zip");
        try
        {
            var l = new List<(string arq, string nome)>(); var vazias = new List<string>(); int corte = Limpo(pasta).Length + 1;
            foreach (var i in itens) if (File.Exists(i)) l.Add((i, i[corte..])); else { var fs = Directory.GetFiles(i, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }); if (fs.Length == 0) vazias.Add(i[corte..]); l.AddRange(fs.Select(f => (f, f[corte..]))); }
            using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                foreach (var v in vazias) z.CreateEntry(v.Replace('\\', '/').TrimEnd('/') + "/");
                for (int n = 0; n < l.Count; n++) { fim.ThrowIfCancellationRequested(); z.CreateEntryFromFile(l[n].arq, l[n].nome.Replace('\\', '/'), CompressionLevel.Optimal); andou((uint)l.Count, (uint)n + 1); }
            }
            Guardar("compactar " + Nome(zip), "novo", new() { (null, zip) }); return new { ok = true, caminho = zip };
        }
        catch (Exception e) { try { File.Delete(zip); } catch { } return e is OperationCanceledException ? new { ok = false, parou = true } : Explica(e); }
    }
    public static object Extrair(string zip, CancellationToken fim, Action<uint, uint> andou)
    {
        string dest = Livre(Path.GetDirectoryName(zip)!, Path.GetFileNameWithoutExtension(zip));
        try
        {
            Directory.CreateDirectory(dest); string raiz = Path.GetFullPath(dest) + Path.DirectorySeparatorChar;
            using var z = ZipFile.OpenRead(zip); int n = 0;
            foreach (var e in z.Entries)
            {
                fim.ThrowIfCancellationRequested(); string p = Path.GetFullPath(Path.Combine(dest, e.FullName));
                if (!p.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)) continue; // um ZIP mal-intencionado tenta escrever fora da pasta
                if (e.FullName.EndsWith('/') || e.FullName.EndsWith('\\')) Directory.CreateDirectory(p); else { Directory.CreateDirectory(Path.GetDirectoryName(p)!); e.ExtractToFile(p, true); }
                andou((uint)z.Entries.Count, (uint)++n);
            }
            Guardar("extrair " + Nome(zip), "novo", new() { (null, dest) }); return new { ok = true, caminho = dest };
        }
        catch (Exception e) { try { Directory.Delete(dest, true); } catch { } return e is OperationCanceledException ? new { ok = false, parou = true } : e is InvalidDataException ? new { ok = false, texto = "Esse ZIP está estragado ou tem senha." } : Explica(e); }
    }

    // ---------------------------------------------------------------- imagens pequenas e ícones: poucas linhas STA, uma fila
    static readonly BlockingCollection<Action> fila = new(new ConcurrentStack<Action>()); static int linhas; // pilha: o que acabou de aparecer na tela vem primeiro
    public static Task<byte[]> Imagem(string p, int tam, bool soIcone)
    {
        if (Interlocked.CompareExchange(ref linhas, 1, 0) == 0) for (int i = 0; i < 3; i++) { var th = new Thread(() => { foreach (var a in fila.GetConsumingEnumerable()) try { a(); } catch { } }) { IsBackground = true, Name = "Miniaturas", Priority = ThreadPriority.BelowNormal }; th.SetApartmentState(ApartmentState.STA); th.Start(); }
        var t = new TaskCompletionSource<byte[]>(); fila.Add(() => { try { t.SetResult(Indice.Imagem(p, tam, soIcone ? 0x4 : 0x8)); } catch { t.SetResult(null); } }); return t.Task;
    }
}
