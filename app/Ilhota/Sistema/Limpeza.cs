// PC > Limpeza: para onde foi o espaço, o que dá para limpar, desinstalar programas e o que sobra deles.
// Regras: nada aqui roda como administrador (o que é do Windows quem mede e limpa é o Ajudante, se a pessoa ligar); a página só manda números de itens que saíram daqui (nunca um caminho);
// nenhuma pasta "atalho" (reparse point) é seguida; o que é de um app aberto fica para depois.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Ilhota.Sistema;

static class Limpeza
{
    static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static string Roaming => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    static string Usuario => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static string LocalLow => Path.Combine(Usuario, "AppData", "LocalLow");
    static string Js(string o, object d) => "window.ilhota && ilhota.limpeza(" + JsonSerializer.Serialize(o) + "," + JsonSerializer.Serialize(d) + ")";
    static double Mb(long b) => Math.Round(b / 1048576.0, 2);

    // Pedidos da página (já fora da linha da interface). limparNavegador: esvazia o cache dos sites da própria Ilhota
    public static async Task Pedir(JsonElement m, Action<string> responder, Func<Task> limparNavegador)
    {
        string Txt(string k) => m.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
        bool Sim(string k) => m.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;
        switch (Txt("q"))
        {
            case "espaco": Espaco(responder, Sim("denovo")); break;
            case "itens": responder(Js("ajudante", Ajudante.Estado())); responder(Js("sensor", Cuidados.Sensor)); responder(Js("itens", Itens())); break;
            case "sensor": Cuidados.MudarSensor(Sim("on")); responder(Js("sensor", Cuidados.Sensor)); break;
            case "ajudante": Ajudante.Ligar(Sim("on"), Tecla.Ligada, () => responder(Js("ajudante", Ajudante.Estado()))); responder(Js("itens", Itens())); break;
            case "proxima": if (Txt("quando") is { Length: > 0 } qd) responder(Js("proxima", Cuidados.Proxima(qd))); break;
            case "estadoAjudante": responder(Js("ajudante", Ajudante.Estado())); break;
            case "memoria": { double solto = Cuidados.Liberar("a pedido"); responder(Js("memoria", new { mb = Math.Round(solto) })); break; }
            case "limpar":
                {
                    var ids = m.GetProperty("ids").EnumerateArray().Select(x => x.GetString()).ToHashSet();
                    double total = 0;
                    foreach (var it in Lista().Where(x => ids.Contains(x.Id)).ToList())
                    {
                        responder(Js("limpando", new { id = it.Id }));
                        double livre = 0;
                        try { livre = await Limpar(it, limparNavegador); } catch (Exception e) { Dados.Log("limpeza " + it.Id + ": " + e.Message); }
                        total += livre;
                        Dados.Log($"limpeza: {it.Id} liberou {livre:0.0} MB");
                    }
                    responder(Js("limpou", new { mb = Math.Round(total, 1), itens = Itens() }));
                    break;
                }
            case "programas": responder(Js("programas", ListaProgramas(false))); responder(Js("programas", ListaProgramas(true))); break; // a lista na hora, os tamanhos que faltam depois
            case "desinstalar": await Desinstalar(Txt("id"), responder); break;
            case "pararEspera": esperaVez++; break;
            case "restos": ApagarRestos(m.GetProperty("itens").EnumerateArray().Select(x => x.GetInt32()).ToList(), responder); break;
            case "windows": responder(Js("windows", AjustesWindows.Estado())); break;
            case "windowsMudar":
                foreach (var x in m.GetProperty("mudar").EnumerateObject()) AjustesWindows.Mudar(x.Name, x.Value.ValueKind == JsonValueKind.True);
                responder(Js("windows", AjustesWindows.Estado())); break;
            case "windowsPadrao": AjustesWindows.Voltar(); responder(Js("windows", AjustesWindows.Estado())); break;
        }
    }

    // ---------------------------------------------------------------- medir e apagar pastas
    static readonly EnumerationOptions tudo = new() { AttributesToSkip = 0, IgnoreInaccessible = true, RecurseSubdirectories = false };
    static bool Atalho(FileAttributes a) => (a & FileAttributes.ReparsePoint) != 0;
    // arquivo só na nuvem (OneDrive, Google Drive): não ocupa o disco
    static bool SoNaNuvem(FileAttributes a) => ((int)a & (0x400000 | 0x1000 | 0x40000)) != 0;

    public static long Tamanho(string pasta, HashSet<string> fora = null, Func<FileInfo, bool> filtro = null)
    {
        if (filtro == null)
        {
            // direto do que o Windows devolve, sem criar um objeto por arquivo: são centenas de milhares
            try
            {
                return new System.IO.Enumeration.FileSystemEnumerable<long>(pasta, (ref System.IO.Enumeration.FileSystemEntry e) => e.IsDirectory || SoNaNuvem(e.Attributes) ? 0 : e.Length,
                    new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true, RecurseSubdirectories = true })
                { ShouldRecursePredicate = (ref System.IO.Enumeration.FileSystemEntry e) => !Atalho(e.Attributes) && (fora == null || !fora.Contains(e.ToFullPath())) }.Sum();
            }
            catch { return 0; }
        }
        long t = 0; var pilha = new Stack<string>(); pilha.Push(pasta);
        while (pilha.Count > 0)
        {
            string d = pilha.Pop();
            try
            {
                foreach (var e in new DirectoryInfo(d).EnumerateFileSystemInfos("*", tudo))
                {
                    try
                    {
                        if (e is FileInfo f) { if (!SoNaNuvem(f.Attributes) && (filtro == null || filtro(f))) t += f.Length; }
                        else if (!Atalho(e.Attributes) && (fora == null || !fora.Contains(e.FullName))) pilha.Push(e.FullName);
                    }
                    catch { }
                }
            }
            catch { }
        }
        return t;
    }

    // Esvazia uma pasta (ela fica). O que estiver em uso fica também. Devolve quantos bytes saíram de verdade.
    public static long Esvaziar(string pasta, Func<FileInfo, bool> filtro = null)
    {
        long t = 0;
        DirectoryInfo raiz; try { raiz = new DirectoryInfo(pasta); if (!raiz.Exists || Atalho(raiz.Attributes)) return 0; } catch { return 0; }
        FileSystemInfo[] l; try { l = raiz.GetFileSystemInfos("*", tudo); } catch { return 0; }
        foreach (var e in l)
        {
            try
            {
                if (e is FileInfo f)
                {
                    if (filtro != null && !filtro(f)) continue;
                    long n = f.Length;
                    if (f.IsReadOnly) f.IsReadOnly = false;
                    f.Delete(); t += n;
                }
                else if (!Atalho(e.Attributes))
                {
                    var dd = (DirectoryInfo)e; bool velha = filtro == null || dd.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1);
                    t += Esvaziar(e.FullName, filtro);
                    if (velha && !dd.EnumerateFileSystemInfos("*", tudo).Any()) dd.Delete();
                }
            }
            catch { } // em uso ou protegido: fica
        }
        return t;
    }

    // ---------------------------------------------------------------- o que dá para limpar
    record Item(string Id, string Nome, string Sub, bool On, string App, string[] Pastas, Func<FileInfo, bool> Filtro = null, bool Win = false);
    static bool Velho(FileInfo f) { var lim = DateTime.UtcNow.AddDays(-1); return f.LastWriteTimeUtc < lim && f.CreationTimeUtc < lim; }

    // as pastas de cache de um navegador (ou app feito com um): nunca cookies, senhas ou dados dos sites
    static IEnumerable<string> CachesDe(string raiz, bool perfis = false)
    {
        var l = new List<string> { raiz };
        if (perfis) try { l = Directory.GetDirectories(raiz).Where(d => Path.GetFileName(d) == "Default" || Path.GetFileName(d).StartsWith("Profile ")).ToList(); } catch { return Array.Empty<string>(); }
        return l.SelectMany(p => new[] { "Cache", "Code Cache", "GPUCache" }.Select(n => Path.Combine(p, n)));
    }

    static List<Item> Lista()
    {
        string wv = Path.Combine(Dados.PastaLocal, "WebView2", "EBWebView", "Default"), covil = Path.Combine(Local, "Covil");
        var covilCaches = CachesDe(Path.Combine(covil, "navegador", "EBWebView", "Default")).ToList();
        try { foreach (var d in Directory.GetDirectories(Path.Combine(covil, "lojas"))) covilCaches.AddRange(CachesDe(Path.Combine(d, "EBWebView", "Default"))); } catch { }
        string steam = Path.Combine(Local, "Steam", "htmlcache");
        return new()
        {
            new("ilhota", "Cache da Ilhota", "Suas contas continuam conectadas", true, "", new[] { Path.Combine(wv, "Cache"), Path.Combine(wv, "Code Cache"), Path.Combine(wv, "Service Worker", "CacheStorage") }),
            new("covil", "Cache do Covil", "Suas lojas continuam conectadas", true, "Covil", covilCaches.ToArray()),
            new("temp", "Temporários", "Só o que tem mais de um dia", true, "", new[] { Path.Combine(Local, "Temp") }, Velho),
            new("erros", "Relatórios de erro", "Que os programas deixam quando travam", true, "", new[] { Path.Combine(Local, "CrashDumps"), Path.Combine(Local, "Microsoft", "Windows", "WER", "ReportArchive"), Path.Combine(Local, "Microsoft", "Windows", "WER", "ReportQueue") }),
            new("discord", "Cache do Discord", "Você continua conectado", true, "Discord", CachesDe(Path.Combine(Roaming, "discord")).ToArray()),
            new("steam", "Cache da loja da Steam", "Não mexe nos jogos", true, "Steam", CachesDe(steam).Concat(CachesDe(Path.Combine(steam, "Default"))).ToArray()),
            new("edge", "Cache do Edge", "Senhas e histórico ficam", false, "msedge", CachesDe(Path.Combine(Local, "Microsoft", "Edge", "User Data"), true).ToArray()),
            new("chrome", "Cache do Chrome", "Senhas e histórico ficam", false, "chrome", CachesDe(Path.Combine(Local, "Google", "Chrome", "User Data"), true).ToArray()),
            new("shaders", "Cache dos jogos", "Os jogos podem engasgar nas primeiras vezes", false, "", new[] { Path.Combine(Local, "NVIDIA", "DXCache"), Path.Combine(Local, "NVIDIA", "GLCache"), Path.Combine(LocalLow, "NVIDIA", "PerDriverVersion", "DXCache"), Path.Combine(Local, "AMD", "DxCache"), Path.Combine(Local, "AMD", "DxcCache"), Path.Combine(Local, "D3DSCache") }),
            new("antigo", "Versão antiga do Covil", "Sem ela, não dá para voltar à versão anterior", false, "Covil", new[] { Path.Combine(covil, "anterior") }),
            new("inet", "Cache de internet do Windows", "Guardado por apps antigos", true, "", new[] { Path.Combine(Local, "Microsoft", "Windows", "INetCache", "IE") }, Velho),
            // os do ajudante: aqui só o nome; as pastas estão dentro dele
            DoWindows("wintemp", "Temporários do Windows", "Só o que tem mais de um dia", true),
            DoWindows("atualizacoes", "Downloads do Windows Update", "Só os de mais de dez dias", true),
            DoWindows("winerros", "Erros guardados pelo Windows", "De travamentos e telas azuis", true),
            DoWindows("winlogs", "Registros do Windows", "Anotações de instalações antigas", true),
            DoWindows("drivers", "Instaladores da placa de vídeo", "O que ficou de atualizações antigas", true),
            DoWindows("prefetch", "Prefetch", "Os apps abrem mais devagar na primeira vez", false),
            new("lixeira", "Lixeira", "Não dá para recuperar depois", false, "", Array.Empty<string>()),
        };
    }

    static Item DoWindows(string id, string nome, string sub, bool on) => new(id, nome, sub, on, "", Array.Empty<string>(), null, true);
    static Dictionary<string, long> MedirWindows()
    {
        var d = new Dictionary<string, long>(); string r = Ajudante.Tem ? Ajudante.Pedir("medir") : null;
        if (r != null) foreach (var x in r.Split(' ', StringSplitOptions.RemoveEmptyEntries)) { int i = x.IndexOf('='); if (i > 0 && long.TryParse(x[(i + 1)..], out long n)) d[x[..i]] = n; }
        return d;
    }
    // a limpeza na hora marcada: o que a pessoa deixou marcado na tela, ou o padrão. Lixeira só se ela marcou.
    public static async Task<double> LimparMarcados(Dictionary<string, bool> marcas, Func<Task> limparNavegador)
    {
        double total = 0;
        foreach (var it in Lista().Where(x => (marcas.TryGetValue(x.Id, out bool on) ? on : x.On) && (!x.Win || Ajudante.Tem)))
            try { total += await Limpar(it, limparNavegador); } catch (Exception e) { Dados.Log("limpeza " + it.Id + ": " + e.Message); }
        return total;
    }

    static bool Aberto(string app) { if (app == "") return false; try { var l = Process.GetProcessesByName(app); bool s = l.Length > 0; foreach (var p in l) p.Dispose(); return s; } catch { return false; } }

    static object Itens() { var win = MedirWindows(); return Lista().Select(x => new
    {
        id = x.Id, nome = x.Nome, sub = x.Sub, on = x.On,
        win = x.Win, mb = Mb(x.Win ? win.GetValueOrDefault(x.Id) : x.Id == "lixeira" ? TamanhoLixeira() : x.Pastas.Sum(p => Tamanho(p, null, x.Filtro))),
        aberto = Aberto(x.App) ? (x.App == "msedge" ? "Edge" : x.App == "chrome" ? "Chrome" : x.App) : "",
    }).Where(x => x.mb >= 5).OrderByDescending(x => x.on).ThenByDescending(x => x.mb).ToList(); }

    static async Task<double> Limpar(Item it, Func<Task> limparNavegador)
    {
        if (it.Win) return long.TryParse(Ajudante.Pedir("limpar " + it.Id), out long saiu) ? Mb(saiu) : 0;
        if (Aberto(it.App)) return 0;
        if (it.Id == "lixeira")
        {
            long antes = TamanhoLixeira();
            SHEmptyRecycleBin(IntPtr.Zero, null, 1 | 2 | 4); // sem perguntar (a página já perguntou), sem janela, sem som
            return Mb(Math.Max(0, antes - TamanhoLixeira()));
        }
        if (it.Id == "ilhota")
        {
            // os sites estão abertos: quem limpa é o próprio navegador interno
            long antes = it.Pastas.Sum(p => Tamanho(p));
            await limparNavegador();
            for (int i = 0; i < 6; i++) { await Task.Delay(500); if (it.Pastas.Sum(p => Tamanho(p)) < antes / 5) break; }
            return Mb(Math.Max(0, antes - it.Pastas.Sum(p => Tamanho(p))));
        }
        return Mb(it.Pastas.Sum(p => Esvaziar(p, it.Filtro)));
    }

    // tamanho do cache da própria Ilhota: o Gerente limpa sozinho quando passa do limite
    public static double CacheDaIlhota() => Mb(Lista()[0].Pastas.Sum(p => Tamanho(p)));

    [StructLayout(LayoutKind.Sequential)] struct SHQUERYRBINFO { public int cbSize; public long i64Size, i64NumItems; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string raiz, ref SHQUERYRBINFO i);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr h, string raiz, uint f);
    static long TamanhoLixeira() { var i = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() }; try { return SHQueryRecycleBin(null, ref i) == 0 ? i.i64Size : 0; } catch { return 0; } }
    public static long ItensLixeira() { var i = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() }; try { return SHQueryRecycleBin(null, ref i) == 0 ? i.i64NumItems : 0; } catch { return 0; } }
    public static void EsvaziarLixeira() { try { SHEmptyRecycleBin(IntPtr.Zero, null, 1 | 2 | 4); } catch { } }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEOPSTRUCT { public IntPtr hwnd; public uint wFunc; public string pFrom; public string pTo; public ushort fFlags; public bool fAnyOperationsAborted; public IntPtr hNameMappings; public string lpszProgressTitle; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
    static bool Existe(string c) => File.Exists(c) || Directory.Exists(c);
    // Para a Lixeira. Se não couber nela, o Windows pergunta antes de apagar de vez. Devolve o que não saiu.
    public static List<string> ParaLixeira(IEnumerable<string> caminhos)
    {
        var l = caminhos.Where(Existe).ToList(); if (l.Count == 0) return l;
        var op = new SHFILEOPSTRUCT { wFunc = 3, pFrom = string.Join("\0", l) + "\0\0", fFlags = 0x40 | 0x10 | 0x4 | 0x400 | 0x4000 };
        try { SHFileOperation(ref op); } catch (Exception e) { Dados.Log("lixeira: " + e.Message); }
        return l.Where(Existe).ToList();
    }

    // ---------------------------------------------------------------- para onde foi o espaço
    record Parte(string nome, double mb, string caminho);
    static string ArqEspaco => Path.Combine(Dados.PastaLocal, "espaco.json");
    static int medindo;
    static void Espaco(Action<string> responder, bool denovo)
    {
        bool novo = false, jaTinha = false;
        try { if (File.Exists(ArqEspaco)) { responder("window.ilhota && ilhota.limpeza('espaco'," + File.ReadAllText(ArqEspaco) + ")"); jaTinha = true; novo = (DateTime.UtcNow - File.GetLastWriteTimeUtc(ArqEspaco)).TotalMinutes < 30; } } catch { }
        if (novo && !denovo) return;
        if (Interlocked.Exchange(ref medindo, 1) == 1) return;
        try
        {
            responder(Js("medindo", true));
            Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
            var t = Stopwatch.StartNew();
            string json = JsonSerializer.Serialize(MedirDisco(p => { if (!jaTinha) responder(Js("espaco", p)); }));
            try { File.WriteAllText(ArqEspaco, json); } catch { }
            Dados.Log($"limpeza: disco medido em {t.Elapsed.TotalSeconds:0.0} s");
            responder("window.ilhota && ilhota.limpeza('espaco'," + json + ")");
        }
        catch (Exception e) { Dados.Log("limpeza (medir): " + e.Message); responder(Js("medindo", false)); }
        finally { Thread.CurrentThread.Priority = ThreadPriority.Normal; Volatile.Write(ref medindo, 0); }
    }

    static List<Parte> Maiores(IEnumerable<Parte> l) => l.Where(x => x.mb >= 100).OrderByDescending(x => x.mb).Take(8).ToList();
    static IEnumerable<string> Pastas(string d)
    {
        try { return new DirectoryInfo(d).EnumerateDirectories("*", tudo).Where(x => !Atalho(x.Attributes)).Select(x => x.FullName).ToList(); } catch { return Array.Empty<string>(); }
    }

    // mostrar: chamado a cada parte que fica pronta (as rápidas primeiro), para a tela não ficar esperando o disco inteiro
    static object MedirDisco(Action<object> mostrar)
    {
        string raiz = Path.GetPathRoot(Environment.SystemDirectory);
        var disco = new DriveInfo(raiz); double usado = Mb(disco.TotalSize - disco.TotalFreeSpace), win = 0;
        List<Parte> jogos = new(), programas = new(), usuario = new(), memoria = new();
        double Soma(IEnumerable<Parte> l) => l.Sum(x => x.mb);
        object Montar(bool parcial)
        {
            double conhecido = Soma(jogos) + Soma(programas) + Soma(usuario) + Soma(memoria);
            double w = Math.Max(0, Math.Min(win, usado - conhecido)); // o Windows conta alguns arquivos dele mais de uma vez
            var partes = new List<object>();
            void Por(string id, string nome, double mb, List<Parte> itens) { if (mb >= 100) partes.Add(new { id, nome, mb = Math.Round(mb), itens }); }
            Por("jogos", "Jogos", Soma(jogos), Maiores(jogos));
            Por("usuario", "Seus arquivos e dados dos apps", Soma(usuario), Maiores(usuario));
            Por("programas", "Programas", Soma(programas), Maiores(programas));
            Por("windows", "Windows", w, new());
            Por("memoria", "Memória e hibernação", Soma(memoria), Maiores(memoria));
            if (!parcial) Por("resto", "Restauração e partes protegidas", usado - conhecido - w, new());
            return new { total = Mb(disco.TotalSize), usado, letra = raiz[..2], quando = DateTimeOffset.Now.ToUnixTimeMilliseconds(), partes, parcial };
        }
        try
        {
            foreach (var f in new DirectoryInfo(raiz).EnumerateFiles("*.sys", tudo))
                if (f.Name.ToLowerInvariant() is "pagefile.sys" or "swapfile.sys" or "hiberfil.sys") memoria.Add(new(f.Name.StartsWith("hiber", StringComparison.OrdinalIgnoreCase) ? "Hibernação" : f.Name.StartsWith("page", StringComparison.OrdinalIgnoreCase) ? "Memória em disco" : "Memória dos apps da Loja", Mb(f.Length), ""));
        }
        catch { }
        jogos = Jogos(raiz); var fora = jogos.Select(j => j.caminho).ToHashSet(StringComparer.OrdinalIgnoreCase); mostrar(Montar(true));
        usuario = PartesDoUsuario(fora); mostrar(Montar(true));
        win = Mb(Pastas(Environment.GetFolderPath(Environment.SpecialFolder.Windows)).AsParallel().WithDegreeOfParallelism(4).Sum(p => Tamanho(p))); mostrar(Montar(true));
        programas = PastasDeProgramas().SelectMany(Pastas).Where(p => !fora.Contains(p)).AsParallel().WithDegreeOfParallelism(4).Select(p => new Parte(Path.GetFileName(p), Mb(Tamanho(p, fora)), p)).ToList();
        return Montar(false);
    }

    static IEnumerable<string> PastasDeProgramas() => new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonApplicationData }
        .Select(Environment.GetFolderPath).Where(p => p != "").Distinct(StringComparer.OrdinalIgnoreCase);

    static List<Parte> PartesDoUsuario(HashSet<string> fora)
    {
        var l = new List<Parte>(); string dados = Path.Combine(Usuario, "AppData");
        foreach (var p in Pastas(Usuario).Where(p => !p.Equals(dados, StringComparison.OrdinalIgnoreCase)).Concat(new[] { Local, Roaming, LocalLow }.SelectMany(Pastas)))
            if (!fora.Contains(p)) l.Add(new(Path.GetFileName(p), Mb(Tamanho(p, fora)), p));
        double solto = 0; try { solto = Mb(new DirectoryInfo(Usuario).EnumerateFiles("*", tudo).Sum(f => SoNaNuvem(f.Attributes) ? 0 : f.Length)); } catch { }
        l.Add(new("Arquivos soltos", solto, Usuario));
        return l;
    }

    // Jogos da Steam e da Epic neste disco: as próprias lojas anotam o nome e o tamanho
    static List<Parte> Jogos(string raiz)
    {
        var l = new List<Parte>();
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (k?.GetValue("SteamPath") is string steam)
            {
                steam = Path.GetFullPath(steam);
                var pastas = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { steam };
                string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf)) foreach (Match x in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"")) pastas.Add(x.Groups[1].Value.Replace(@"\\", @"\"));
                foreach (var p in pastas.Where(p => p.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)))
                    if (Directory.Exists(Path.Combine(p, "steamapps")))
                        foreach (var acf in Directory.GetFiles(Path.Combine(p, "steamapps"), "appmanifest_*.acf"))
                            try
                            {
                                string t = File.ReadAllText(acf); string C(string n) => Regex.Match(t, "\"" + n + "\"\\s+\"([^\"]*)\"").Groups[1].Value;
                                string c = Path.Combine(p, "steamapps", "common", C("installdir"));
                                if (C("installdir") != "" && Directory.Exists(c)) l.Add(new(C("name"), Mb(long.TryParse(C("SizeOnDisk"), out var n) && n > 0 ? n : Tamanho(c)), c));
                            }
                            catch { }
            }
        }
        catch (Exception e) { Dados.Log("limpeza (steam): " + e.Message); }
        try
        {
            string man = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests");
            if (Directory.Exists(man)) foreach (var a in Directory.GetFiles(man, "*.item"))
                    try
                    {
                        var j = JsonDocument.Parse(File.ReadAllText(a)).RootElement; string c = Path.GetFullPath(j.GetProperty("InstallLocation").GetString());
                        if (c.StartsWith(raiz, StringComparison.OrdinalIgnoreCase) && Directory.Exists(c) && !l.Any(x => x.caminho.Equals(c, StringComparison.OrdinalIgnoreCase))) l.Add(new(j.GetProperty("DisplayName").GetString(), Mb(Tamanho(c)), c));
                    }
                    catch { }
        }
        catch { }
        return l;
    }

    // ---------------------------------------------------------------- aviso: algo cresceu demais em uma semana
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
    [DllImport("kernel32.dll")] static extern bool SetThreadPriority(IntPtr t, int p);
    public const double LimiteCrescer = 5000;
    record Foto(DateTime dia, Dictionary<string, double> mb);
    // Uma vez por dia, no modo de segundo plano do Windows (disco e processador só quando ninguém precisa)
    public static void ConferirCrescimento(Action<string> todas)
    {
        string arq = Path.Combine(Dados.PastaLocal, "espaco-semana.json");
        var fotos = new List<Foto>();
        try { if (File.Exists(arq)) fotos = JsonSerializer.Deserialize<List<Foto>>(File.ReadAllText(arq)) ?? new(); } catch { }
        if (fotos.Count > 0 && fotos[^1].dia.Date == DateTime.Now.Date) return;
        if (Interlocked.Exchange(ref medindo, 1) == 1) return;
        try
        {
            SetThreadPriority(GetCurrentThread(), 0x10000);
            var fora = Jogos(Path.GetPathRoot(Environment.SystemDirectory)).Select(j => j.caminho).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var hoje = PartesDoUsuario(fora).GroupBy(x => x.caminho, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Sum(x => x.mb));
            var (caminho, mais) = Cresceu(fotos.Select(f => (f.dia, f.mb)).ToList(), hoje, DateTime.Now);
            if (caminho != null)
            {
                // só avisa uma vez: a pasta recomeça a contar daqui
                foreach (var f in fotos) if (f.mb.ContainsKey(caminho)) f.mb[caminho] = hoje[caminho];
                Dados.Log($"limpeza: uma pasta cresceu {mais / 1000:0.0} GB em uma semana");
                todas(Js("cresceu", new { nome = Path.GetFileName(caminho), mb = Math.Round(mais), caminho }));
            }
            fotos = fotos.Where(f => f.dia > DateTime.Now.AddDays(-8)).Append(new Foto(DateTime.Now, hoje.Where(x => x.Value >= 50).ToDictionary(x => x.Key, x => x.Value))).ToList();
            File.WriteAllText(arq, JsonSerializer.Serialize(fotos));
        }
        catch (Exception e) { Dados.Log("limpeza (semana): " + e.Message); }
        finally { SetThreadPriority(GetCurrentThread(), 0x20000); Volatile.Write(ref medindo, 0); }
    }
    // a pasta que mais cresceu em relação à foto mais antiga da última semana; menos que o limite não conta
    public static (string caminho, double mais) Cresceu(List<(DateTime dia, Dictionary<string, double> mb)> fotos, Dictionary<string, double> hoje, DateTime agora)
    {
        var base_ = fotos.Where(f => f.dia > agora.AddDays(-8)).OrderBy(f => f.dia).FirstOrDefault();
        if (base_.mb == null) return (null, 0);
        var x = hoje.Select(h => (h.Key, h.Value - (base_.mb.TryGetValue(h.Key, out var a) ? a : 0))).OrderByDescending(d => d.Item2).FirstOrDefault();
        return x.Item2 >= LimiteCrescer ? (x.Key, x.Item2) : (null, 0);
    }

    // ---------------------------------------------------------------- programas
    record Prog(string Id, string Nome, string Editor, string Icone, string Comando, string Pasta, double Mb);
    static readonly (RegistryHive, RegistryView, string)[] CHAVES =
    {
        (RegistryHive.LocalMachine, RegistryView.Registry64, "m64"), (RegistryHive.LocalMachine, RegistryView.Registry32, "m32"), (RegistryHive.CurrentUser, RegistryView.Default, "u"),
    };
    const string UNINSTALL = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";

    static List<Prog> LerProgramas(bool medir)
    {
        var l = new List<Prog>();
        foreach (var (raiz, vista, sigla) in CHAVES)
            try
            {
                using var b = RegistryKey.OpenBaseKey(raiz, vista); using var k = b.OpenSubKey(UNINSTALL); if (k == null) continue;
                foreach (var nome in k.GetSubKeyNames())
                    try
                    {
                        using var s = k.OpenSubKey(nome); if (s == null) continue;
                        string V(string c) => (s.GetValue(c) as string ?? "").Trim();
                        if (V("DisplayName") == "" || V("UninstallString") == "" || s.GetValue("SystemComponent") is 1 || V("ParentKeyName") != "" || V("ReleaseType") != "") continue;
                        if (nome.StartsWith("Steam App ") || V("UninstallString").Contains("steam://uninstall")) continue; // os jogos são com a loja (ou com o Covil)
                        if (V("DisplayName").StartsWith("Ilhota") || V("DisplayName").StartsWith("Microsoft Edge") || V("DisplayName").Contains("WebView2")) continue;
                        if (l.Any(x => x.Nome == V("DisplayName") && x.Editor == V("Publisher"))) continue;
                        string pasta = V("InstallLocation").Trim('"').TrimEnd('\\');
                        double mb = s.GetValue("EstimatedSize") is int kb && kb > 0 ? kb / 1024.0 : medir && PastaDeUmPrograma(pasta) ? Mb(Tamanho(pasta)) : 0;
                        l.Add(new(sigla + ":" + nome, V("DisplayName"), V("Publisher"), V("DisplayIcon"), V("UninstallString"), pasta, Math.Round(mb, 1)));
                    }
                    catch { }
            }
            catch (Exception e) { Dados.Log("programas: " + e.Message); }
        return l;
    }

    static object ListaProgramas(bool medir) => LerProgramas(medir).OrderByDescending(p => p.Mb).ThenBy(p => p.Nome).Select(p =>
    {
        string ic = p.Icone.Trim('"'); int v = ic.LastIndexOf(','); if (v > 2 && int.TryParse(ic[(v + 1)..], out _)) ic = ic[..v].Trim('"');
        string png = ""; try { if (File.Exists(ic)) png = Som.Icone(ic); } catch { }
        return new { id = p.Id, nome = p.Nome, editor = p.Editor, mb = p.Mb, icone = png };
    }).ToList();

    static bool AindaInstalado(string id)
    {
        try
        {
            var c = CHAVES.First(x => id.StartsWith(x.Item3 + ":"));
            using var b = RegistryKey.OpenBaseKey(c.Item1, c.Item2); using var k = b.OpenSubKey(UNINSTALL + "\\" + id[(c.Item3.Length + 1)..]);
            return k?.GetValue("UninstallString") != null;
        }
        catch { return false; }
    }

    // "C:\a b\x.exe" /S  |  C:\a b\x.exe /S  |  MsiExec.exe /I{...}
    public static (string exe, string args) Separar(string c)
    {
        c = Environment.ExpandEnvironmentVariables(c.Trim());
        string exe, args;
        if (c.StartsWith('"')) { int f = c.IndexOf('"', 1); if (f < 0) return (c.Trim('"'), ""); exe = c[1..f]; args = c[(f + 1)..].Trim(); }
        else { int i = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); if (i < 0) return (c, ""); exe = c[..(i + 4)]; args = c[(i + 4)..].Trim(); }
        if (Path.GetFileName(exe).Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase)) args = Regex.Replace(args, @"/I\s*(\{)", "/X$1", RegexOptions.IgnoreCase);
        return (exe, args);
    }

    static int esperaVez;
    static List<string> restos = new();
    static async Task Desinstalar(string id, Action<string> responder)
    {
        void Fase(string f, object d = null) => responder(Js("programa", new { id, fase = f, restos = d }));
        var todos = LerProgramas(false); var p = todos.FirstOrDefault(x => x.Id == id);
        if (p == null) { Fase("saiu"); return; }
        int vez = ++esperaVez; restos = new();
        var candidatos = AcharRestos(p, todos.Where(x => x.Id != id).Select(x => x.Pasta).Where(x => x != "").ToList());
        var (exe, args) = Separar(p.Comando); var inicio = DateTime.Now; Process pr;
        try { pr = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true }); }
        catch (Exception e) { Dados.Log("desinstalar: " + e.Message); Fase(e is System.ComponentModel.Win32Exception { NativeErrorCode: 1223 } ? "ficou" : "erro"); return; }
        Dados.Log("desinstalar: abri o desinstalador de " + p.Nome);
        int parado = 0;
        for (int i = 0; i < 1800 && vez == esperaVez; i++)
        {
            await Task.Delay(1000);
            if (!AindaInstalado(id))
            {
                await Task.Delay(1500); // o desinstalador ainda está apagando os últimos arquivos dele
                if (vez != esperaVez) return;
                restos = candidatos.Where(Existe).ToList();
                Fase(restos.Count > 0 ? "restos" : "saiu", restos.Select(c => new { nome = Path.GetFileName(c), onde = Onde(c), mb = Mb(Directory.Exists(c) ? Tamanho(c) : new FileInfo(c).Length) }).ToList());
                return;
            }
            // o desinstalador costuma se copiar para outro lugar e continuar de lá: só desiste quando nenhum está aberto
            bool vivo = false; try { vivo = pr != null && !pr.HasExited; } catch { vivo = true; }
            parado = vivo || DesinstaladorAberto(inicio, p.Pasta) ? 0 : parado + 1;
            if (parado >= 8) break;
        }
        if (vez == esperaVez) Fase("ficou");
    }
    static bool DesinstaladorAberto(DateTime desde, string pasta)
    {
        foreach (var x in Process.GetProcesses())
            using (x)
                try
                {
                    if (x.StartTime < desde.AddSeconds(-2)) continue;
                    string n = x.ProcessName.ToLowerInvariant(), c = Processos.Caminho(x.Id) ?? "";
                    if (n.StartsWith("au_") || n.StartsWith("_iu") || n.Contains("unins") || n == "msiexec" || c.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase) || (PastaDeUmPrograma(pasta) && c.StartsWith(pasta + "\\", StringComparison.OrdinalIgnoreCase))) return true;
                }
                catch { }
        return false;
    }

    static string Onde(string c) => c.StartsWith(Usuario, StringComparison.OrdinalIgnoreCase) ? c[(Usuario.Length + 1)..] : c;

    // ---------------------------------------------------------------- restos
    public static string Chave(string s) => new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    // nomes que são de muita gente ao mesmo tempo: nunca contam como resto de um programa só
    static readonly HashSet<string> COMUNS = new() { "microsoft", "windows", "google", "adobe", "nvidia", "nvidiacorporation", "amd", "intel", "steam", "epic", "epicgames", "common", "commonfiles", "packages", "programs", "temp", "java", "python", "mozilla", "apple", "logs", "cache", "data", "update", "updater", "launcher", "setup", "install", "installer", "game", "games", "tools", "bin", "user", "users", "public", "default", "covil", "ilhota", "surdin" };
    public static HashSet<string> NomesDe(string nome, string pasta)
    {
        // tira a versão, o "(x64)" e coisas do tipo do fim do nome
        string limpo = Regex.Replace(nome, @"\s*\((?:[^)]*(?:bit|x64|x86|user|usuário|remove)[^)]*)\)", "", RegexOptions.IgnoreCase);
        limpo = Regex.Replace(limpo, @"\s+(?:version|versão)?\s*v?\d+(?:\.\d+)+.*$", "", RegexOptions.IgnoreCase);
        var r = new HashSet<string> { Chave(nome), Chave(limpo) };
        string folha = Chave(Path.GetFileName(pasta ?? ""));
        if (folha.Length >= 4 && (Chave(limpo).Contains(folha) || folha.Contains(Chave(limpo)))) r.Add(folha);
        r.RemoveWhere(x => x.Length < 4 || COMUNS.Contains(x));
        return r;
    }
    static bool PastaDeUmPrograma(string p)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(p) || !Path.IsPathFullyQualified(p) || p.Count(c => c == '\\') < 2 || !Directory.Exists(p)) return false;
            p = Path.GetFullPath(p).TrimEnd('\\');
            var raizes = PastasDeProgramas().Concat(new[] { Path.Combine(Local, "Programs"), Local, Roaming, LocalLow, Usuario, Path.Combine(Usuario, "AppData") }).ToList();
            if (raizes.Any(r => r.Equals(p, StringComparison.OrdinalIgnoreCase) || r.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase))) return false;
            return !p.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }
    static List<string> AcharRestos(Prog p, List<string> outras)
    {
        var nomes = NomesDe(p.Nome, p.Pasta); var l = new List<string>(); string editor = Chave(p.Editor);
        if (PastaDeUmPrograma(p.Pasta) && nomes.Contains(Chave(Path.GetFileName(p.Pasta)))) l.Add(p.Pasta);
        foreach (var raiz in new[] { Roaming, Local, LocalLow, Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) })
            foreach (var d in Pastas(raiz))
            {
                string n = Chave(Path.GetFileName(d));
                if (nomes.Contains(n)) l.Add(d);
                else if (n.Length >= 4 && (n == editor || editor.StartsWith(n))) l.AddRange(Pastas(d).Where(x => nomes.Contains(Chave(Path.GetFileName(x)))));
            }
        foreach (var raiz in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory }.Select(Environment.GetFolderPath).Where(x => x != ""))
            try
            {
                l.AddRange(Directory.GetFiles(raiz, "*.lnk").Where(x => nomes.Contains(Chave(Path.GetFileNameWithoutExtension(x)))));
                if (raiz.EndsWith("Programs", StringComparison.OrdinalIgnoreCase)) l.AddRange(Pastas(raiz).Where(x => nomes.Contains(Chave(Path.GetFileName(x)))));
            }
            catch { }
        // uma pasta que também guarda outro programa instalado não é resto
        return l.Distinct(StringComparer.OrdinalIgnoreCase).Where(c => !outras.Any(o => o.Equals(c, StringComparison.OrdinalIgnoreCase) || o.StartsWith(c + "\\", StringComparison.OrdinalIgnoreCase))).ToList();
    }
    static void ApagarRestos(List<int> quais, Action<string> responder)
    {
        var l = quais.Where(i => i >= 0 && i < restos.Count).Select(i => restos[i]).Distinct().ToList(); restos = new();
        var ficou = ParaLixeira(l);
        Dados.Log($"limpeza: {l.Count - ficou.Count} de {l.Count} resto(s) para a Lixeira");
        responder(Js("restosFim", new { foram = l.Count - ficou.Count, ficaram = ficou.Count }));
    }
}
