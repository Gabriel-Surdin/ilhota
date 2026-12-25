// Notificações do Windows (WhatsApp e todo o resto) dentro da Ilhota: o sino na pílula e o aviso que desce na ilha.
// O Windows guarda cada notificação num banco SQLite do usuário (wpndatabase.db). A gente só LÊ esse banco,
// com o leitor de SQLite que já vem no Windows (winsqlite3.dll). O jeito "oficial" (UserNotificationListener)
// exige que o app seja um pacote da Store, então não serve para a Ilhota.
// Balões: enquanto a Ilhota mostra os avisos, os balões do canto do Windows ficam desligados por app
// (ShowBanner = 0, o mesmo ajuste de Configurações > Notificações). Ao sair, volta exatamente como estava
// (Barra.Devolver chama DevolverBaloes, então vale para fechar, travar, desligar o PC e desinstalar).
using System.Runtime.InteropServices;
using System.Text;
using System.Xml;
using Microsoft.Win32;

namespace Ilhota.Sistema;

static class Avisos
{
    [DllImport("winsqlite3.dll")] static extern int sqlite3_open_v2(byte[] arquivo, out IntPtr db, int flags, IntPtr vfs);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_close(IntPtr db);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int n, out IntPtr st, IntPtr resto);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_step(IntPtr st);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_finalize(IntPtr st);
    [DllImport("winsqlite3.dll")] static extern long sqlite3_column_int64(IntPtr st, int i);
    [DllImport("winsqlite3.dll")] static extern IntPtr sqlite3_column_blob(IntPtr st, int i);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_column_bytes(IntPtr st, int i);
    [DllImport("winsqlite3.dll")] static extern IntPtr sqlite3_column_text(IntPtr st, int i);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_busy_timeout(IntPtr db, int ms);
    [DllImport("winsqlite3.dll")] static extern IntPtr sqlite3_errmsg(IntPtr db);

    static string Banco => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Notifications\wpndatabase.db");
    static byte[] U8(string s) => Encoding.UTF8.GetBytes(s + "\0");
    static string Texto(IntPtr p) => p == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(p) ?? "";

    static long ultimoId = -1, ultimaChegada = 0;
    static readonly HashSet<string> jaVistos = new(); // id|chegada: o Windows às vezes atualiza o mesmo registro em vez de criar outro
    static bool comTag = true; // as colunas Tag/Group existem em todo Windows 10/11 conhecido; se não, lê sem elas
    static DateTime conferiuEm = DateTime.MinValue, abertaEm = DateTime.MinValue;
    // 0.22: uma conexão só, aberta o tempo todo. "PRAGMA data_version" muda assim que o Windows grava um aviso, então dá
    // para olhar 4 vezes por segundo quase de graça (antes: a cada 2 s, pela data do arquivo, que o Windows atualiza tarde).
    static IntPtr conexao; static long versaoDados = -1;
    // id na tela → registro do Windows: quando o app ou a pessoa tira de lá (leu, abriu), sai do sino também
    static readonly Dictionary<long, string> registro = new();
    static readonly List<(Dictionary<string, object> aviso, DateTime quando)> espera = new();
    static Action aoMudar;
    static volatile bool leituraOk;
    static int falhasLeitura;
    static readonly object travaBaloes = new();
    static readonly List<Dictionary<string, object>> historico = new();
    static readonly Dictionary<string, (string nome, string icone)> apps = new();
    static readonly object trava = new();
    static Thread linha;
    static volatile bool parar;

    // Esconder os balões do Windows enquanto a Ilhota mostra os avisos (a página manda a escolha do usuário)
    public static volatile bool SoNaIlhota = true;

    public static List<Dictionary<string, object>> Historico() { lock (trava) return new(historico); }

    // Confere o banco 4 vezes por segundo numa linha própria. novos: o que chegou agora; tudo: a lista completa.
    static Action<List<Dictionary<string, object>>> aoChegar;
    static long contadorSite;

    // Notificação de um site da aba Conversas (WhatsApp Web, Discord, Teams, Slack). Devolve o id na tela (0 = repetida).
    public static long DoSite(string site, string app, string titulo, string texto, string icone)
    {
        if (titulo == "" && texto == "") return 0;
        var agora = DateTime.Now;
        long id = DateTimeOffset.Now.ToUnixTimeMilliseconds() * 1000 + (++contadorSite % 1000);
        var a = new Dictionary<string, object>
        {
            ["id"] = id, ["aumid"] = "site:" + site, ["app"] = app,
            ["icone"] = "", ["img"] = icone.StartsWith("https://") || icone.StartsWith("data:image") ? icone : "",
            ["titulo"] = titulo, ["texto"] = texto, ["hora"] = agora.ToString("s"), ["whatsapp"] = false, ["site"] = site, ["chave"] = "",
        };
        if (site == "whatsapp" && WhatsAppRepetido(titulo, texto, deFora: true)) { Dados.Log("notificação: WhatsApp (site) repetida, já avisada pelo app"); return 0; }
        lock (trava)
        {
            // o site às vezes manda a mesma mensagem pelos dois caminhos (comum e persistente) quase juntos
            if (historico.Any(h => (h.GetValueOrDefault("site") as string) == site && Recente(h, 3) && Igual(h, titulo, texto))) return 0;
            historico.Add(a); Aparar();
        }
        Dados.Log("notificação: " + app + " (site)");
        aoChegar?.Invoke(new List<Dictionary<string, object>> { a });
        return id;
    }
    static bool Igual(Dictionary<string, object> a, string titulo, string texto) =>
        string.Equals((a["titulo"] as string)?.Trim(), titulo?.Trim(), StringComparison.OrdinalIgnoreCase) &&
        string.Equals((a["texto"] as string)?.Trim(), texto?.Trim(), StringComparison.OrdinalIgnoreCase);
    static void Aparar()
    {
        if (historico.Count > 150) historico.RemoveRange(0, historico.Count - 150);
        if (registro.Count > 400) { var vivos = historico.Select(a => (long)a["id"]).ToHashSet(); foreach (var k in registro.Keys.Where(k => !vivos.Contains(k)).ToList()) registro.Remove(k); }
    }

    // A conversa foi lida (na ilha, no app ou no celular): sai do sino. conversa vazia = todas as do site.
    public static void Lida(string site, string conversa)
    {
        int n;
        lock (trava) n = historico.RemoveAll(a => (a.GetValueOrDefault("site") as string) == site && (conversa == "" || string.Equals((a["titulo"] as string)?.Trim(), conversa.Trim(), StringComparison.OrdinalIgnoreCase)));
        if (n > 0) { Dados.Log("avisos: " + n + " de " + site + " já lido(s), fora do sino"); aoMudar?.Invoke(); }
    }

    // 0.16.30: com o app e o site da ilha ligados, a mesma mensagem chega pelos dois. Só o segundo aviso igual
    // (mesma pessoa e mesmo texto, em 15 s) é descartado; mensagem diferente sempre passa.
    static bool DoAppWhats(Dictionary<string, object> a) => a.GetValueOrDefault("whatsapp") is true;
    static bool Recente(Dictionary<string, object> a, double segundos) =>
        DateTime.TryParse(a.GetValueOrDefault("hora")?.ToString(), out var h) && (DateTime.Now - h).TotalSeconds is var s && s >= -2 && s < segundos;
    static bool WhatsAppRepetido(string titulo, string texto, bool deFora)
    {
        lock (trava) return historico.Any(a => (deFora ? DoAppWhats(a) : (a.GetValueOrDefault("site") as string) == "whatsapp") && Recente(a, 15) &&
            Igual(a, titulo, texto)); // compara a["titulo"] e a["texto"]
    }
    // o app do WhatsApp já avisou desta conversa agora há pouco?
    public static bool WhatsAppDisse(string conversa, double segundos)
    { lock (trava) return historico.Any(a => DoAppWhats(a) && Recente(a, segundos) && string.Equals((a["titulo"] as string)?.Trim(), conversa.Trim(), StringComparison.OrdinalIgnoreCase)); }
    // o app do WhatsApp avisou alguma coisa agora há pouco? (o "Mensagem nova" genérico do site não precisa repetir)
    public static bool WhatsAppAvisou(double segundos) { lock (trava) return historico.Any(a => DoAppWhats(a) && Recente(a, segundos)); }

    // Mensageiros com notificação ligada: abrem escondidos junto com a Ilhota
    static string ArqSites => Path.Combine(Dados.Pasta, "sites-ligados.txt");
    public static List<string> SitesAtivos() { try { return File.Exists(ArqSites) ? File.ReadAllLines(ArqSites).Where(x => x.Trim() != "").ToList() : new(); } catch { return new(); } }
    public static void SiteAtivo(string site, bool ligado)
    {
        try
        {
            var l = SitesAtivos();
            if (ligado && !l.Contains(site)) l.Add(site); else if (!ligado) l.Remove(site); else return;
            File.WriteAllLines(ArqSites, l);
        }
        catch { }
    }

    // 0.22.5: mensageiros que já entraram na conta alguma vez. Serve para avisar só quem saiu, não quem nunca entrou.
    static string ArqContas => Path.Combine(Dados.Pasta, "sites-com-conta.txt");
    public static bool TemConta(string site) { try { return File.Exists(ArqContas) && File.ReadAllLines(ArqContas).Contains(site); } catch { return false; } }
    public static void Conta(string site, bool tem)
    {
        try
        {
            var l = File.Exists(ArqContas) ? File.ReadAllLines(ArqContas).Where(x => x.Trim() != "").ToList() : new();
            if (tem == l.Contains(site)) return;
            if (tem) l.Add(site); else l.Remove(site);
            File.WriteAllLines(ArqContas, l);
        }
        catch { }
    }

    public static void Comecar(Action<List<Dictionary<string, object>>> novos, Action mudou)
    {
        aoChegar = novos; aoMudar = mudou;
        parar = false;
        linha = new Thread(() =>
        {
            Thread.Sleep(1500);
            while (!parar)
            {
                try
                {
                    var n = Ler();
                    if (n != null) novos(n);
                }
                catch (Exception e) { Fechar(); FalhaLeitura("avisos: " + e.Message); }
                Thread.Sleep(leituraOk ? 250 : 2000);
            }
            Fechar();
        }) { IsBackground = true, Name = "avisos" };
        linha.SetApartmentState(ApartmentState.STA);
        linha.Start();
    }

    public static void Parar() { parar = true; }

    static void FalhaLeitura(string motivo)
    {
        if (++falhasLeitura == 1 || falhasLeitura == 3 || falhasLeitura % 30 == 0) Dados.Log(motivo);
        // Sem leitor confiável, restaurar os balões originais em vez de deixar
        // a pessoa sem aviso algum. Não altera a preferência escolhida no app.
        if (falhasLeitura >= 3)
        {
            if (leituraOk) Dados.Log("avisos: leitura indisponível; restaurando balões do Windows");
            leituraOk = false;
            if (falhasLeitura == 3 || falhasLeitura % 30 == 0) DevolverBaloes();
        }
    }

    static void Fechar() { if (conexao != IntPtr.Zero) { sqlite3_close(conexao); conexao = IntPtr.Zero; } versaoDados = -1; }
    static long Numero(IntPtr db, string sql)
    {
        if (sqlite3_prepare_v2(db, U8(sql), -1, out IntPtr st, IntPtr.Zero) != 0) return -1;
        try { return sqlite3_step(st) == 100 ? sqlite3_column_int64(st, 0) : -1; } finally { sqlite3_finalize(st); }
    }

    // null = nada mudou; lista vazia = mudou mas nada novo para avisar (primeira leitura, por exemplo)
    static List<Dictionary<string, object>> Ler()
    {
        string b = Banco;
        if (conexao != IntPtr.Zero && DateTime.UtcNow - abertaEm > TimeSpan.FromMinutes(5)) Fechar(); // o Windows pode recriar o arquivo
        if (conexao == IntPtr.Zero)
        {
            if (!File.Exists(b)) { FalhaLeitura("avisos: banco do Windows não encontrado"); return null; }
            if (sqlite3_open_v2(U8(b), out conexao, 1 /* só leitura */, IntPtr.Zero) != 0) { Fechar(); FalhaLeitura("avisos: não abriu o banco"); return null; }
            sqlite3_busy_timeout(conexao, 800); abertaEm = DateTime.UtcNow;
        }
        var db = conexao;
        var novos = new List<Dictionary<string, object>>();
        Vencidos(db, novos);
        long versao = Numero(db, "PRAGMA data_version");
        if (versao < 0) { Fechar(); FalhaLeitura("avisos: o banco não respondeu"); return null; }
        // Revalidar periodicamente mesmo sem mudança. Nunca guardar uma versão cujo SELECT não terminou com sucesso.
        if (versao == versaoDados && ultimoId >= 0 && leituraOk && DateTime.UtcNow - conferiuEm < TimeSpan.FromSeconds(10)) return novos.Count > 0 ? novos : null;
        bool primeira = ultimoId < 0;
        string Sql(bool tag) => "SELECT n.Id, n.ArrivalTime, n.Payload, h.PrimaryId" + (tag ? ", n.Tag, n.\"Group\"" : "") +
            " FROM Notification n JOIN NotificationHandler h ON h.RecordId = n.HandlerId " +
            "WHERE n.Type = 'toast' AND (n.Id > " + Math.Max(0, ultimoId) + " OR n.ArrivalTime > " + ultimaChegada + ") ORDER BY n.Id DESC LIMIT " + (primeira ? 60 : 30);
        IntPtr st;
        if (sqlite3_prepare_v2(db, U8(Sql(comTag)), -1, out st, IntPtr.Zero) != 0)
        {
            if (!comTag) { FalhaLeitura("avisos (consulta): " + Texto(sqlite3_errmsg(db))); Fechar(); return null; }
            comTag = false;
            if (sqlite3_prepare_v2(db, U8(Sql(false)), -1, out st, IntPtr.Zero) != 0) { FalhaLeitura("avisos (consulta): " + Texto(sqlite3_errmsg(db))); Fechar(); return null; }
        }
        var lidos = new List<Dictionary<string, object>>();
        var chaves = new HashSet<string>();
        long idLido = ultimoId, chegadaLida = ultimaChegada;
        int resultado;
        try
        {
            while ((resultado = sqlite3_step(st)) == 100) // SQLITE_ROW
            {
                long id = sqlite3_column_int64(st, 0), chegou = sqlite3_column_int64(st, 1);
                int n = sqlite3_column_bytes(st, 2);
                var xml = new byte[n];
                if (n > 0) Marshal.Copy(sqlite3_column_blob(st, 2), xml, 0, n);
                string aumid = Texto(sqlite3_column_text(st, 3));
                if (id > idLido) idLido = id;
                if (chegou > chegadaLida) chegadaLida = chegou;
                var visto = id + "|" + chegou;
                if (jaVistos.Contains(visto) || !chaves.Add(visto)) continue;
                string chave = comTag ? aumid + "|" + Texto(sqlite3_column_text(st, 4)) + "|" + Texto(sqlite3_column_text(st, 5)) : "";
                var a = Montar(id, chegou, Encoding.UTF8.GetString(xml), aumid);
                if (a != null) { a["chave"] = chave; lock (trava) registro[(long)a["id"]] = visto; lidos.Add(a); }
            }
            if (resultado != 101) // SQLITE_DONE
            {
                FalhaLeitura("avisos (leitura): " + Texto(sqlite3_errmsg(db))); return null;
            }
        }
        finally { sqlite3_finalize(st); }
        bool retomou = !leituraOk;
        leituraOk = true; falhasLeitura = 0;
        versaoDados = versao; conferiuEm = DateTime.UtcNow;
        ultimoId = Math.Max(0, idLido); ultimaChegada = chegadaLida;
        jaVistos.UnionWith(chaves);
        if (jaVistos.Count > 5000) jaVistos.Clear();
        if (retomou) Dados.Log("avisos: leitura do Windows disponível");
        lidos.Reverse(); // do mais antigo para o mais novo
        if (!primeira)
        {
            // 0.16.29: o app do WhatsApp põe um aviso e tira logo em seguida (o Windows nem mostra). Só os dele esperam
            // 1,2 s para ver se continuam lá; os dos outros apps descem na hora.
            foreach (var a in lidos.Where(DoAppWhats)) espera.Add((a, DateTime.UtcNow.AddMilliseconds(1200)));
            lidos.RemoveAll(DoAppWhats);
        }
        bool appNovo = Incluir(lidos, primeira, novos);
        bool tirou = TirarAusentes(db);
        if (SoNaIlhota && (primeira || retomou || appNovo)) EsconderBaloes();
        if (tirou && novos.Count == 0) aoMudar?.Invoke();
        if (!primeira && !retomou && lidos.Count == 0 && novos.Count == 0) return null; // leitura saudável sem novidades
        return novos;
    }

    static bool Incluir(List<Dictionary<string, object>> lidos, bool primeira, List<Dictionary<string, object>> novos)
    {
        bool appNovo = false;
        lock (trava)
        {
            foreach (var a in lidos)
            {
                if (!primeira && DoAppWhats(a) && WhatsAppRepetido((string)a["titulo"], (string)a["texto"], deFora: false)) { Dados.Log("notificação: WhatsApp repetida, já avisada pelo site"); continue; }
                // Cada chegada é uma notificação na lista (dois prints = duas). Desce na ilha se chegou agora.
                historico.Add(a);
                long ms = DateTimeOffset.Now.ToUnixTimeMilliseconds() - (long)a["id"] / 1000;
                bool recente = Math.Abs(ms) < 90000;
                if (!primeira && recente) novos.Add(a);
                if (!primeira) Dados.Log("notificação: " + a["app"] + (recente ? " (" + ms + " ms depois do Windows)" : " (antiga, " + a["hora"] + ": não desce)"));
                if (!vistosBalao.Contains((string)a["aumid"])) appNovo = true;
            }
            Aparar();
        }
        return appNovo;
    }
    static void Vencidos(IntPtr db, List<Dictionary<string, object>> novos)
    {
        if (espera.Count == 0) return;
        var prontos = espera.Where(e => e.quando <= DateTime.UtcNow).Select(e => e.aviso).ToList();
        if (prontos.Count == 0) return;
        espera.RemoveAll(e => prontos.Contains(e.aviso));
        int antes = prontos.Count;
        prontos.RemoveAll(a => { string v; lock (trava) v = registro.GetValueOrDefault((long)a["id"]); return v != null && !AindaExiste(db, long.Parse(v[..v.IndexOf('|')]), long.Parse(v[(v.IndexOf('|') + 1)..])); });
        if (prontos.Count < antes) Dados.Log("avisos: " + (antes - prontos.Count) + " retirado(s) pelo próprio WhatsApp antes de aparecer");
        if (Incluir(prontos, false, novos) && SoNaIlhota) EsconderBaloes();
    }

    // O que saiu da lista do Windows (o app tirou porque você leu, ou você limpou lá) sai do sino também.
    static bool TirarAusentes(IntPtr db)
    {
        if (sqlite3_prepare_v2(db, U8("SELECT Id, ArrivalTime FROM Notification WHERE Type = 'toast'"), -1, out IntPtr st, IntPtr.Zero) != 0) return false;
        var la = new HashSet<string>(); int res;
        try { while ((res = sqlite3_step(st)) == 100) la.Add(sqlite3_column_int64(st, 0) + "|" + sqlite3_column_int64(st, 1)); }
        finally { sqlite3_finalize(st); }
        if (res != 101) return false; // leitura incompleta: não tira nada
        lock (trava)
        {
            int n = historico.RemoveAll(a => registro.TryGetValue((long)a["id"], out var v) && !la.Contains(v));
            if (n > 0) Dados.Log("avisos: " + n + " saíram da lista do Windows, fora do sino");
            return n > 0;
        }
    }

    static Dictionary<string, object> Montar(long id, long chegou, string xml, string aumid)
    {
        try
        {
            if (aumid.Contains("Ilhota", StringComparison.OrdinalIgnoreCase)) return null;
            var doc = new XmlDocument(); doc.LoadXml(xml);
            var textos = new List<string>();
            foreach (XmlNode t in doc.SelectNodes("//binding//text")) { string s = (t.InnerText ?? "").Trim(); if (s != "") textos.Add(s); }
            if (textos.Count == 0 || Provisorio(aumid, textos)) return null;
            string img = "";
            foreach (XmlNode i in doc.SelectNodes("//binding//image"))
            {
                var src = i.Attributes?["src"]; if (src == null) continue;
                img = Imagem(src.Value, aumid); if (img != "") break;
            }
            var app = App(aumid);
            DateTime quando; try { quando = DateTime.FromFileTimeUtc(chegou).ToLocalTime(); } catch { quando = DateTime.Now; }
            return new Dictionary<string, object>
            {
                // id para a tela: hora de chegada (ms) + o número do Windows; o Windows reaproveita o número quando atualiza um aviso
                ["id"] = Math.Max(0, chegou / 10000 - 11644473600000) * 1000 + id % 1000, ["aumid"] = aumid, ["app"] = app.nome, ["icone"] = app.icone, ["img"] = img,
                ["titulo"] = textos[0], ["texto"] = textos.Count > 1 ? string.Join("\n", textos.Skip(1)) : "",
                ["hora"] = quando.ToString("s"),
                ["whatsapp"] = aumid.Contains("WhatsApp", StringComparison.OrdinalIgnoreCase),
            };
        }
        catch { return null; }
    }

    // "Pode haver mensagens novas": o app do WhatsApp deixa isto enquanto confere em segundo plano, mesmo sem mensagem.
    static readonly System.Text.RegularExpressions.Regex textoProvisorio = new(
        @"^(you may have new messages|checking for new messages|(você )?pode (ter|haver) (novas mensagens|mensagens novas)|(verificando|procurando)( se há)? (novas mensagens|mensagens novas))[.…]*$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    static bool Provisorio(string aumid, List<string> textos) =>
        aumid.Contains("WhatsApp", StringComparison.OrdinalIgnoreCase) &&
        textos.All(t => textoProvisorio.IsMatch(t) || t.Equals("WhatsApp", StringComparison.OrdinalIgnoreCase));

    // Na dúvida (consulta falhou), considera que existe: melhor um aviso a mais do que perder uma mensagem.
    static bool AindaExiste(IntPtr db, long id, long chegou)
    {
        if (sqlite3_prepare_v2(db, U8("SELECT 1 FROM Notification WHERE Id = " + id + " AND ArrivalTime = " + chegou), -1, out IntPtr st, IntPtr.Zero) != 0) return true;
        try { return sqlite3_step(st) != 101; } // 101 = nenhuma linha
        finally { sqlite3_finalize(st); }
    }

    // Foto do contato (o WhatsApp manda o caminho de um arquivo dele) → imagem pequena embutida
    static string Imagem(string src, string aumid)
    {
        try
        {
            string p = src;
            if (p.StartsWith("ms-appdata:///local/", StringComparison.OrdinalIgnoreCase))
            {
                int i = aumid.IndexOf('!'); if (i < 0) return "";
                p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", aumid[..i], "LocalState",
                    Uri.UnescapeDataString(p[20..]).Replace('/', '\\'));
            }
            else if (p.StartsWith("file:///", StringComparison.OrdinalIgnoreCase)) p = new Uri(p).LocalPath;
            else if (!(p.Length > 2 && p[1] == ':')) return "";
            if (!File.Exists(p) || new FileInfo(p).Length > 3_000_000) return "";
            using var im = Image.FromFile(p);
            using var bmp = new Bitmap(64, 64);
            using (var g = Graphics.FromImage(bmp)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(im, 0, 0, 64, 64); }
            using var ms = new MemoryStream();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            return "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
        }
        catch { return ""; }
    }

    // 0.22.6: a lista do menu Iniciar mudou (app instalado ou atualizado): os ícones guardados podem ser os antigos
    public static void EsquecerApps() { lock (trava) apps.Clear(); }

    // Nome e ícone do app que mandou (pelo mesmo cadastro do menu Iniciar, que a busca já montou)
    static (string nome, string icone) App(string aumid)
    {
        lock (trava) if (apps.TryGetValue(aumid, out var r)) return r;
        var doIndice = Indice.Apps.FirstOrDefault(a => string.Equals(a.Id, aumid, StringComparison.OrdinalIgnoreCase));
        var reg = doIndice != null && doIndice.Icone != "" ? ("", "") : Cadastro(aumid);
        string nome = doIndice?.Nome ?? reg.Item1;
        if (nome == "")
        {
            string s = aumid; int k = s.IndexOf('!'); if (k > 0) s = s[..k];
            k = s.IndexOf('_'); if (k > 0) s = s[..k];
            k = s.LastIndexOf('.'); if (k >= 0 && k < s.Length - 1) s = s[(k + 1)..];
            nome = s;
        }
        if (aumid.Contains("WhatsApp", StringComparison.OrdinalIgnoreCase)) nome = "WhatsApp";
        string icone = doIndice?.Icone ?? "";
        if (icone == "") icone = reg.Item2;
        if (icone == "") icone = Indice.Icone("shell:AppsFolder\\" + aumid) ?? "";
        if (icone == "") Dados.Log("avisos: sem ícone para " + aumid);
        var res = (nome, icone);
        if (doIndice != null || Indice.Apps.Count > 0) lock (trava) apps[aumid] = res; // só guarda quando o índice já existe
        return res;
    }

    // 0.22.3: programa fora do menu Iniciar (os avisos dos ícones da bandeja, por exemplo) deixa nome e ícone neste cadastro
    static (string, string) Cadastro(string aumid)
    {
        foreach (var raiz in new[] { Registry.CurrentUser, Registry.LocalMachine })
            try
            {
                using var k = raiz.OpenSubKey(@"Software\Classes\AppUserModelId\" + aumid);
                if (k == null) continue;
                string nome = (k.GetValue("DisplayName") as string ?? "").Trim(), p = (k.GetValue("IconUri") as string ?? "").Trim();
                if (nome.StartsWith('@') || nome.StartsWith("ms-resource", StringComparison.OrdinalIgnoreCase)) nome = "";
                p = Environment.ExpandEnvironmentVariables(p);
                string icone = Imagem(p, aumid);
                if (icone == "" && p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(p)) icone = Indice.Icone(p) ?? "";
                if (nome != "" || icone != "") return (nome, icone);
            }
            catch { }
        return ("", "");
    }

    public static void AbrirApp(string aumid) => Indice.AbrirApp(aumid);

    // ---------- balões do Windows
    const string CFG = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";
    static string ArqOriginais => Path.Combine(Dados.Pasta, "baloes-originais.txt");
    static readonly HashSet<string> vistosBalao = new(StringComparer.OrdinalIgnoreCase);

    static IEnumerable<string> AppsConhecidos()
    {
        var l = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try { using var k = Registry.CurrentUser.OpenSubKey(CFG); if (k != null) foreach (var n in k.GetSubKeyNames()) l.Add(n); } catch { }
        lock (trava) foreach (var a in historico) l.Add((string)a["aumid"]);
        return l;
    }

    public static void EsconderBaloes()
    {
        lock (travaBaloes)
        {
        if (!SoNaIlhota || !leituraOk) return;
        try
        {
            var orig = LerOriginais();
            bool mudou = false;
            foreach (var app in AppsConhecidos())
            {
                lock (trava) vistosBalao.Add(app);
                if (app == "" || app.Contains("Ilhota", StringComparison.OrdinalIgnoreCase)) continue;
                using var k = Registry.CurrentUser.CreateSubKey(CFG + "\\" + app);
                object v = k.GetValue("ShowBanner");
                if (!orig.ContainsKey(app)) { orig[app] = v == null ? "" : Convert.ToString(v); mudou = true; }
                if (v == null || Convert.ToInt32(v) != 0) k.SetValue("ShowBanner", 0, RegistryValueKind.DWord);
            }
            if (mudou) File.WriteAllLines(ArqOriginais, orig.Select(kv => kv.Key + "=" + kv.Value));
        }
        catch (Exception e) { Dados.Log("balões: " + e.Message); }
        }
    }

    static Dictionary<string, string> LerOriginais()
    {
        var orig = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (File.Exists(ArqOriginais))
                foreach (var linha in File.ReadAllLines(ArqOriginais)) { int i = linha.LastIndexOf('='); if (i > 0) orig[linha[..i]] = linha[(i + 1)..]; }
        }
        catch { }
        return orig;
    }

    // Volta os balões do Windows exatamente como estavam
    public static void DevolverBaloes()
    {
        lock (travaBaloes)
        {
        try
        {
            if (!File.Exists(ArqOriginais)) return;
            foreach (var kv in LerOriginais())
            {
                using var k = Registry.CurrentUser.OpenSubKey(CFG + "\\" + kv.Key, true);
                if (k == null) continue;
                if (kv.Value == "") k.DeleteValue("ShowBanner", false);
                else if (int.TryParse(kv.Value, out int n)) k.SetValue("ShowBanner", n, RegistryValueKind.DWord);
            }
            File.Delete(ArqOriginais);
            lock (trava) vistosBalao.Clear();
        }
        catch (Exception e) { Dados.Log("balões (devolver): " + e.Message); }
        }
    }
}
