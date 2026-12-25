// Atualização automática.
// Confere o GitHub 1 minuto depois de abrir e depois a cada 6 horas (e na hora, pelo botão "Procurar agora").
// Se tiver versão nova, baixa o instalador em segundo plano e confere o código (SHA-256) publicado junto.
// Aí aparece o botão "Instalar agora" (e uma bolinha na aba Personalizar). A instalação acontece:
//  - na hora, pelo botão, ou
//  - na próxima vez que a Ilhota abrir (normalmente ao ligar o PC).
// Estados (iguais aos do Covil): nunca, conferindo, em-dia, baixando, pronta, sem-acesso.
// O instalador é por usuário (não pede administrador): fecha a Ilhota, instala por cima e abre de novo.
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace Ilhota;

static class Atualizacao
{
    // Onde ficam as versões publicadas (página Releases do GitHub).
    const string Repositorio = "Gabriel-Surdin/ilhota";
    const string NomeInstalador = "Ilhota-Instalador.exe";

    static string Pasta => Path.Combine(Dados.PastaLocal, "atualizacao");
    static string ArquivoPendente => Path.Combine(Pasta, "pendente.json");
    static readonly SemaphoreSlim uma = new(1, 1);
    static System.Threading.Timer timer;

    record Pendente(string Versao, string Arquivo, string Sha256, int Tentativas);

    static Action<string> js = _ => { };
    static Action sair = () => { };
    static SynchronizationContext tela;
    static string estado = "nunca", versaoNova;
    static string ArquivoUltima => Path.Combine(Dados.Pasta, "atualizacao-ultima.txt");

    // js: manda um comando para as ilhas; sair: fecha a Ilhota (para o instalador trabalhar)
    public static void Comecar(Action<string> mandarJs, Action fechar)
    {
        js = mandarJs; sair = fechar; tela = SynchronizationContext.Current;
        var p = LerPendente();
        if (p != null && MaisNova(p.Versao, Dados.Versao) && Valido(p)) { estado = "pronta"; versaoNova = p.Versao; }
        timer = new System.Threading.Timer(_ => Procurar(false), null, TimeSpan.FromMinutes(1), TimeSpan.FromHours(6));
    }

    public static object Estado()
    {
        string ultima = null; try { if (File.Exists(ArquivoUltima)) ultima = File.ReadAllText(ArquivoUltima).Trim(); } catch { }
        return new { estado, versao = versaoNova, ultima };
    }

    static void Mudar(string e, string versao = null)
    {
        estado = e; if (versao != null) versaoNova = versao;
        Js("window.ilhota && ilhota.atualizacao(" + JsonSerializer.Serialize(Estado()) + ")");
    }

    public static void InstalarAgora()
    {
        var p = LerPendente();
        if (p == null || !Valido(p)) { Mudar("sem-acesso"); return; }
        Rodar(p);
        if (tela != null) tela.Post(_ => sair(), null); else sair();
    }

    static void Js(string s) { if (tela != null) tela.Post(_ => js(s), null); else js(s); }

    // Descobre a versão mais nova. Primeiro pela API do GitHub; se ela falhar (fora do ar ou limite de
    // 60 consultas por hora por internet), pelo link público "releases/latest", que não tem limite.
    static async Task<(string versao, string exe, string hash)> Ultima(HttpClient http)
    {
        try
        {
            using var resp = await http.GetAsync($"https://api.github.com/repos/{Repositorio}/releases/latest");
            if (resp.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                string versao = (doc.RootElement.GetProperty("tag_name").GetString() ?? "").TrimStart('v');
                string exe = null, hash = null;
                foreach (var a in doc.RootElement.GetProperty("assets").EnumerateArray())
                {
                    string nome = a.GetProperty("name").GetString();
                    string url = a.GetProperty("browser_download_url").GetString();
                    if (nome == NomeInstalador) exe = url; else if (nome == "SHA256.txt") hash = url;
                }
                if (versao.Length > 0) return (versao, exe, hash);
            }
            else Dados.Log("atualização: API do GitHub respondeu " + (int)resp.StatusCode + ", tentando pelo link");
        }
        catch (Exception e) { Dados.Log("atualização (API): " + e.Message + ", tentando pelo link"); }
        try
        {
            using var h = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(30) };
            h.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Ilhota", Dados.Versao.Split('-')[0]));
            using var r = await h.GetAsync($"https://github.com/{Repositorio}/releases/latest");
            string local = r.Headers.Location?.ToString() ?? "";
            int i = local.IndexOf("/tag/");
            if (i < 0) { Dados.Log("atualização (link): resposta " + (int)r.StatusCode); return (null, null, null); }
            string tag = Uri.UnescapeDataString(local.Substring(i + 5).Trim('/'));
            string baseUrl = $"https://github.com/{Repositorio}/releases/download/{tag}/";
            return (tag.TrimStart('v'), baseUrl + NomeInstalador, baseUrl + "SHA256.txt");
        }
        catch (Exception e) { Dados.Log("atualização (link): " + e.Message); return (null, null, null); }
    }

    // Só os dois arquivos oficiais da release podem ser baixados, inclusive pelo BITS.
    static bool UrlOficial(string url, string versao, string arquivo) =>
        Version.TryParse(versao, out var v) && v.ToString() == versao &&
        url == $"https://github.com/{Repositorio}/releases/download/v{versao}/{arquivo}";

    // A troca de transporte é específica a falhas de conexão TLS sem resposta HTTP.
    // Nunca tentar outra rota depois de HTTP 401/403, hash inválido, ou falha de disco.
    static async Task<bool> Baixar(HttpClient http, string url, string destino, string arquivo, bool usarBits, int segundos)
    {
        if (!usarBits)
        {
            try
            {
                using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(segundos));
                using var resposta = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, limite.Token);
                resposta.EnsureSuccessStatusCode();
                await using var entrada = await resposta.Content.ReadAsStreamAsync(limite.Token);
                await using var saida = new FileStream(destino, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
                await entrada.CopyToAsync(saida, limite.Token);
                return false;
            }
            catch (HttpRequestException e) when (e.HttpRequestError == HttpRequestError.SecureConnectionError && e.StatusCode == null)
            {
                Dados.Log("atualização (" + arquivo + "): falha TLS no HTTP; tentando BITS (" + AtualizacaoBits.Detalhe(e) + ")");
                File.Delete(destino);
            }
        }
        Dados.Log("atualização (" + arquivo + "): baixando via BITS");
        await AtualizacaoBits.Baixar(url, destino, segundos);
        Dados.Log("atualização (" + arquivo + "): BITS concluiu");
        return true;
    }

    static void ApagarTemporario(string arquivo)
    {
        try { if (arquivo != null) File.Delete(arquivo); } catch { }
    }

    public static async void Procurar(bool manual)
    {
        if (!await uma.WaitAsync(0)) return;
        string etapa = "consulta da versão", hashTmp = null, exeTmp = null;
        try
        {
            Mudar("conferindo");
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Ilhota", Dados.Versao.Split('-')[0]));
            var (versao, urlExe, urlHash) = await Ultima(http);
            if (versao == null) { Mudar("sem-acesso"); return; }
            try { File.WriteAllText(ArquivoUltima, DateTime.Now.ToString("s")); } catch { }
            if (!MaisNova(versao, Dados.Versao)) { Mudar("em-dia"); return; }
            var ja = LerPendente();
            if (ja != null && ja.Versao == versao && Valido(ja)) { Mudar("pronta", versao); return; }
            if (!UrlOficial(urlExe, versao, NomeInstalador) || !UrlOficial(urlHash, versao, "SHA256.txt"))
                throw new InvalidDataException("endereços dos arquivos da release ausentes ou inválidos");
            Mudar("baixando", versao);

            Directory.CreateDirectory(Pasta);
            string id = Guid.NewGuid().ToString("N");
            hashTmp = Path.Combine(Pasta, "hash-" + id + ".part");
            exeTmp = Path.Combine(Pasta, "instalador-" + id + ".part");
            etapa = "SHA256.txt";
            bool bits = await Baixar(http, urlHash, hashTmp, "SHA256.txt", false, 45);
            if (new FileInfo(hashTmp).Length > 4096) throw new InvalidDataException("SHA256.txt maior que o esperado");
            string esperado = (await File.ReadAllTextAsync(hashTmp)).Trim().Split(' ', '\t', '\r', '\n')[0].ToLowerInvariant();
            if (esperado.Length != 64 || !esperado.All(Uri.IsHexDigit))
                throw new InvalidDataException("SHA256.txt inválido");

            etapa = NomeInstalador;
            // Se o hash precisou do BITS, usa o mesmo transporte para o executável.
            await Baixar(http, urlExe, exeTmp, NomeInstalador, bits, 300);
            etapa = "verificação SHA-256";
            var baixado = new Pendente(versao, exeTmp, esperado, 0);
            if (!Valido(baixado)) throw new InvalidDataException("o arquivo baixado não confere");

            etapa = "registro da atualização";
            string destino = Path.Combine(Pasta, $"Ilhota-{versao}.exe");
            File.Move(exeTmp, destino, true);
            var p = baixado with { Arquivo = destino };
            File.WriteAllText(ArquivoPendente, JsonSerializer.Serialize(p));
            Dados.Log("atualização " + versao + " baixada");
            Mudar("pronta", versao);
        }
        catch (Exception e) { Dados.Log("atualização (" + etapa + "): " + AtualizacaoBits.Detalhe(e)); Mudar("sem-acesso"); }
        finally { ApagarTemporario(hashTmp); ApagarTemporario(exeTmp); uma.Release(); }
    }


    // Chamado no começo do Program: se tem atualização baixada e válida, roda o instalador e a Ilhota não abre agora.
    public static bool AplicarPendente()
    {
        try
        {
            var p = LerPendente();
            if (p == null) return false;
            if (!MaisNova(p.Versao, Dados.Versao) || p.Tentativas >= 2 || !Valido(p)) { Limpar(); return false; }
            File.WriteAllText(ArquivoPendente, JsonSerializer.Serialize(p with { Tentativas = p.Tentativas + 1 }));
            Rodar(p);
            return true;
        }
        catch (Exception e) { Dados.Log("atualização (aplicar): " + e.Message); return false; }
    }

    static void Rodar(Pendente p)
    {
        Dados.Log("instalando a atualização " + p.Versao);
        Process.Start(new ProcessStartInfo(p.Arquivo, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP-") { UseShellExecute = true });
    }

    static Pendente LerPendente()
    {
        try { return File.Exists(ArquivoPendente) ? JsonSerializer.Deserialize<Pendente>(File.ReadAllText(ArquivoPendente)) : null; }
        catch { return null; }
    }

    static bool Valido(Pendente p)
    {
        if (!File.Exists(p.Arquivo) || string.IsNullOrEmpty(p.Sha256)) return false;
        using var f = File.OpenRead(p.Arquivo);
        return Convert.ToHexString(SHA256.HashData(f)).ToLowerInvariant() == p.Sha256;
    }

    static void Limpar() { try { Directory.Delete(Pasta, true); } catch { } }

    // "0.2.0" é mais nova que "0.1.3" e que "0.1.0-dev.12"
    static bool MaisNova(string nova, string atual)
    {
        static Version V(string s) { var basev = s.Split('-')[0]; return Version.TryParse(basev, out var v) ? v : new Version(0, 0); }
        var vn = V(nova); var va = V(atual);
        if (vn != va) return vn > va;
        return !nova.Contains('-') && atual.Contains('-'); // mesma base: a final ganha da de teste
    }
}
