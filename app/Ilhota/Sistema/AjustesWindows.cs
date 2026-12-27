// PC > Windows: liga e desliga partes do Windows que incomodam. Só mexe no que é do usuário (HKCU), sem administrador.
// O valor de antes de cada ajuste fica guardado na primeira mudança: "Voltar como estava" devolve exatamente ele.
using System.Text.Json;
using Microsoft.Win32;

namespace Ilhota.Sistema;

static class AjustesWindows
{
    const string CDM = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", AV = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    record Valor(string Chave, string Nome, int Desligado, int Ligado = 1);
    record Ajuste(string Id, string Grupo, string Nome, string Sub, Valor[] Valores);
    static readonly Ajuste[] LISTA =
    {
        new("sugestoes", "anuncios", "Sugestões no Iniciar e nas Configurações", "", new Valor[] { new(CDM, "SubscribedContent-338388Enabled", 0), new(CDM, "SystemPaneSuggestionsEnabled", 0), new(CDM, "SubscribedContent-338393Enabled", 0), new(CDM, "SubscribedContent-353694Enabled", 0), new(CDM, "SubscribedContent-353696Enabled", 0), new(CDM, "SubscribedContent-338389Enabled", 0), new(CDM, "SoftLandingEnabled", 0), new(AV, "Start_IrisRecommendations", 0) }),
        new("instalar", "anuncios", "Instalar apps sugeridos sozinho", "", new Valor[] { new(CDM, "SilentInstalledAppsEnabled", 0) }),
        new("bloqueio", "anuncios", "Dicas na tela de bloqueio", "", new Valor[] { new(CDM, "RotatingLockScreenOverlayEnabled", 0), new(CDM, "SubscribedContent-338387Enabled", 0) }),
        new("anuncio", "anuncios", "Anúncios com base no que você usa", "", new Valor[] { new(@"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0), new(@"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0) }),
        new("explorador", "anuncios", "Propaganda no Explorador de Arquivos", "", new Valor[] { new(AV, "ShowSyncProviderNotifications", 0) }),
        new("terminar", "anuncios", "“Termine de configurar seu PC”", "", new Valor[] { new(@"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0), new(CDM, "SubscribedContent-310093Enabled", 0) }),
        new("gravar", "fundo", "Gravação de jogos do Xbox", "Pode pesar durante o jogo", new Valor[] { new(@"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0), new(@"System\GameConfigStore", "GameDVR_Enabled", 0) }),
        new("destaques", "fundo", "Destaques na busca do Windows", "", new Valor[] { new(@"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", 0) }),
        new("digitar", "fundo", "Mandar o que você digita para a Microsoft", "", new Valor[] { new(@"Software\Microsoft\Input\TIPC", "Enabled", 0) }),
        new("opiniao", "fundo", "Pedidos de opinião", "", new Valor[] { new(@"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0, -1) }), // -1: sem o valor, o Windows pergunta quando quiser
    };
    static string Arq => Path.Combine(Dados.Pasta, "windows-antes.json");
    static readonly object trava = new();

    static int? Ler(Valor v) { try { using var k = Registry.CurrentUser.OpenSubKey(v.Chave); return k?.GetValue(v.Nome) is int i ? i : null; } catch { return null; } }
    static void Escrever(string chave, string nome, int? v)
    {
        if (v == null) { using var a = Registry.CurrentUser.OpenSubKey(chave, true); a?.DeleteValue(nome, false); return; }
        using var k = Registry.CurrentUser.CreateSubKey(chave); k.SetValue(nome, v.Value, RegistryValueKind.DWord);
    }
    static Dictionary<string, int?> Antes() { try { return JsonSerializer.Deserialize<Dictionary<string, int?>>(File.ReadAllText(Arq)) ?? new(); } catch { return new(); } }
    static void Guardar(Dictionary<string, int?> d) { try { File.WriteAllText(Arq, JsonSerializer.Serialize(d)); } catch (Exception e) { Dados.Log("windows (guardar): " + e.Message); } }

    public static object Estado()
    {
        lock (trava)
        {
            var grupos = LISTA.Select(a => new { id = a.Id, grupo = a.Grupo, nome = a.Nome, sub = a.Sub, on = a.Valores.Any(v => Ler(v) != v.Desligado), rec = true, icone = "" })
                .Concat(Inicio().Select(i => new { id = i.Id, grupo = "inicio", nome = i.Nome, sub = "", on = i.On, rec = false, icone = i.Icone })).ToList();
            return new { itens = grupos, mudou = Antes().Count > 0 };
        }
    }

    public static void Mudar(string id, bool ligar)
    {
        lock (trava)
            try
            {
                if (id.StartsWith("ini:")) { MudarInicio(id, ligar); return; }
                var a = LISTA.FirstOrDefault(x => x.Id == id); if (a == null) return;
                var antes = Antes(); bool novo = false;
                foreach (var v in a.Valores) { string c = v.Chave + "|" + v.Nome; if (!antes.ContainsKey(c)) { antes[c] = Ler(v); novo = true; } }
                if (novo) Guardar(antes);
                foreach (var v in a.Valores) Escrever(v.Chave, v.Nome, !ligar ? v.Desligado : v.Ligado < 0 ? null : v.Ligado);
                Dados.Log("windows: " + id + (ligar ? " ligado" : " desligado"));
            }
            catch (Exception e) { Dados.Log("windows " + id + ": " + e.Message); }
    }

    public static void Voltar()
    {
        lock (trava)
        {
            foreach (var x in Antes())
                try
                {
                    int i = x.Key.LastIndexOf('|');
                    if (x.Key.StartsWith("ini:")) MudarInicio(x.Key, x.Value == 1, false); else Escrever(x.Key[..i], x.Key[(i + 1)..], x.Value);
                }
                catch (Exception e) { Dados.Log("windows (voltar): " + e.Message); }
            try { File.Delete(Arq); } catch { }
        }
    }

    // ---------- apps que abrem junto com o Windows (os do usuário; os de todos os usuários são com o próprio Windows).
    // Igual ao Gerenciador de Tarefas: a entrada fica, e uma marca diz se está valendo.
    record App(string Id, string Nome, bool On, string Icone);
    const string RUN = @"Software\Microsoft\Windows\CurrentVersion\Run", APROVADO = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
    static bool Valendo(string onde, string nome) { try { using var k = Registry.CurrentUser.OpenSubKey(APROVADO + onde); return k?.GetValue(nome) is not byte[] b || b.Length == 0 || (b[0] & 1) == 0; } catch { return true; } }
    static List<App> Inicio()
    {
        var l = new List<App>();
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(RUN);
            foreach (var n in k?.GetValueNames() ?? Array.Empty<string>())
            {
                if (n == "" || n == "Ilhota" || k.GetValue(n) is not string cmd || cmd == "") continue;
                string exe = Limpeza.Separar(cmd).exe, nome = "", ic = "";
                try { if (File.Exists(exe)) { nome = Processos.Descricao(exe); ic = Som.Icone(exe); } } catch { }
                l.Add(new("ini:Run|" + n, nome != "" ? nome : n, Valendo("Run", n), ic));
            }
        }
        catch (Exception e) { Dados.Log("início: " + e.Message); }
        try
        {
            foreach (var f in Directory.GetFiles(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "*.lnk"))
                l.Add(new("ini:StartupFolder|" + Path.GetFileName(f), Path.GetFileNameWithoutExtension(f), Valendo("StartupFolder", Path.GetFileName(f)), ""));
        }
        catch { }
        return l.OrderBy(x => x.Nome).ToList();
    }
    static void MudarInicio(string id, bool ligar, bool guardar = true)
    {
        int i = id.IndexOf('|'); string onde = id[4..i], nome = id[(i + 1)..];
        if (onde != "Run" && onde != "StartupFolder") return;
        if (guardar) { var antes = Antes(); if (!antes.ContainsKey(id)) { antes[id] = Valendo(onde, nome) ? 1 : 0; Guardar(antes); } }
        var b = new byte[12]; b[0] = (byte)(ligar ? 2 : 3); if (!ligar) BitConverter.GetBytes(DateTime.Now.ToFileTime()).CopyTo(b, 4);
        using var k = Registry.CurrentUser.CreateSubKey(APROVADO + onde); k.SetValue(nome, b, RegistryValueKind.Binary);
        Dados.Log("abre com o Windows: um app " + (ligar ? "ligado" : "desligado"));
    }
}
