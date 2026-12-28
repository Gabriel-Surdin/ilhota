// Onde a Ilhota guarda as coisas dela, o registro de erros e a versão.
using System.Reflection;

namespace Ilhota;

static class Dados
{
    // %APPDATA%\Ilhota: config.json, log.txt, barra-original.txt
    public static readonly string Pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Ilhota");
    // %LOCALAPPDATA%\Ilhota: coisas grandes e descartáveis (navegador interno, atualização baixada)
    public static readonly string PastaLocal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ilhota");
    public static string Programa => AppContext.BaseDirectory;
    public static string Config => Path.Combine(Pasta, "config.json");

    public static void Preparar()
    {
        try { Directory.CreateDirectory(Pasta); Directory.CreateDirectory(PastaLocal); } catch { }
    }

    public static string Versao
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
            int mais = v.IndexOf('+'); // tira o "+commit" que o .NET acrescenta
            return mais > 0 ? v[..mais] : v;
        }
    }

    static readonly object trava = new();

    public static void Log(string s)
    {
        try
        {
            lock (trava)
            {
                string arq = Path.Combine(Pasta, "log.txt");
                var info = new FileInfo(arq);
                if (info.Exists && info.Length > 512 * 1024) File.Move(arq, Path.Combine(Pasta, "log-anterior.txt"), true);
                File.AppendAllText(arq, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + s + Environment.NewLine);
            }
        }
        catch { }
    }

    // Os ajustes precisam sobreviver a um desligamento de repente (queda de energia, falha na suspensão).
    // Se o PC apaga logo depois de salvar, o config.json pode ficar zerado: a Ilhota voltou ao padrão.
    // Agora: grava num arquivo à parte, força o disco a gravar de verdade e só então troca, guardando a
    // versão anterior em config.json.bak. Ao ler, se o arquivo estiver estragado, usa o .bak; se o .bak
    // também estiver, usa a cópia no Google Drive (Meu Drive\Ilhota\_config\<nome do PC>.json).
    public static string LerConfig()
    {
        foreach (var (arq, nome) in new[] { (Config, "config.json"), (Config + ".bak", "cópia anterior"), (CopiaNoDrive(false), "cópia do Google Drive") })
        {
            if (arq == null) continue;
            try
            {
                if (!File.Exists(arq)) continue;
                string t = File.ReadAllText(arq);
                if (Valido(t))
                {
                    if (arq != Config) { Log("config: o config.json estava estragado, usei a " + nome); SalvarConfig(t); }
                    return t;
                }
                Log("config: " + nome + " estragado (" + t.Length + " caracteres), tentando outro");
            }
            catch (Exception e) { Log("config (ler " + nome + "): " + e.Message); }
        }
        return "{}";
    }

    // 0.31: sem ajustes em lugar nenhum = primeira vez neste PC. Começa mexendo no mínimo do Windows (a barra de tarefas fica)
    // até a pessoa escolher o perfil na tela que abre sozinha (telaAbertura, no app.js).
    public static void PrimeiraVez()
    {
        if (LerConfig() == "{}" && !File.Exists(Config))
            SalvarConfig("{\"abertura\":\"pendente\",\"barraWin\":\"manter\",\"modelo\":\"compacta\",\"altTab\":false,\"teclaWin\":false,\"trocas\":{\"volume\":false,\"print\":false,\"colar\":false,\"encaixe\":false,\"explorador\":false,\"pastas\":false}}");
    }

    static bool Valido(string t)
    {
        if (string.IsNullOrWhiteSpace(t) || t.IndexOf('\0') >= 0) return false;
        try { using var d = System.Text.Json.JsonDocument.Parse(t); return d.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object; }
        catch { return false; }
    }

    static readonly object travaConfig = new();
    static string paraODrive;
    static readonly System.Threading.Timer driveDepois = new(_ => CopiarParaODrive());

    public static void SalvarConfig(string json)
    {
        if (!Valido(json)) { Log("config (salvar): recusei salvar um conteúdo inválido"); return; }
        try
        {
            lock (travaConfig)
            {
                string tmp = Config + ".tmp";
                using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var b = System.Text.Encoding.UTF8.GetBytes(json);
                    f.Write(b, 0, b.Length);
                    f.Flush(true); // grava no disco agora, não só na memória do Windows
                }
                if (File.Exists(Config) && Valido(SemErro(() => File.ReadAllText(Config))))
                    File.Replace(tmp, Config, Config + ".bak", true);
                else
                    File.Move(tmp, Config, true);
            }
        }
        catch (Exception e) { Log("config (salvar): " + e.Message); }
        // Cópia no Drive: no máximo uma a cada 20 s (mexer num deslizante salva muitas vezes)
        paraODrive = json;
        try { driveDepois.Change(20000, Timeout.Infinite); } catch { }
    }

    static string SemErro(Func<string> f) { try { return f(); } catch { return null; } }

    static string CopiaNoDrive(bool criar)
    {
        try
        {
            var d = Sistema.DriveLocal.Achar(); if (d == null) return null;
            string pasta = Path.Combine(d, "Ilhota", "_config");
            if (criar) Directory.CreateDirectory(pasta);
            return Path.Combine(pasta, Environment.MachineName + ".json");
        }
        catch { return null; }
    }

    static void CopiarParaODrive()
    {
        var json = paraODrive; if (json == null) return;
        try { var arq = CopiaNoDrive(true); if (arq != null) File.WriteAllText(arq, json); }
        catch (Exception e) { Log("config (cópia no Drive): " + e.Message); }
    }

    // Ao fechar: manda a cópia pendente para o Drive na hora
    public static void CopiaFinal() { try { driveDepois.Change(Timeout.Infinite, Timeout.Infinite); } catch { } CopiarParaODrive(); }
}
