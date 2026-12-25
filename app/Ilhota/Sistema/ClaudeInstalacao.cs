using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

namespace Ilhota.Sistema;

// Binário nativo Windows x64 da Anthropic. Versão e SHA fixos, conferidos
// contra o manifesto assinado no CI. Não executa scripts remotos, não instala
// Git/npm, não altera PATH, não eleva privilégios nem toca no perfil Claude.
static class ClaudeInstalacao
{
    internal const string Versao = "2.1.353";
    internal const string Sha256 = "133e0a0bcd1da2ce0184474e050d8976e76b8697e499b46b537adb4af905c9db";
    internal const string BaseUrl = "https://downloads.claude.ai/claude-code-releases/" + Versao;
    internal const string Url = BaseUrl + "/win32-x64/claude.exe";
    const long LimiteBytes = 512L * 1024 * 1024;
    static readonly SemaphoreSlim trava = new(1, 1);
    internal static string Home => Path.Combine(Dados.PastaLocal, "assistente-claude");

    internal static string Achar(string home) => RuntimeAssistente.Buscar(home, Versao,
        p => File.Exists(Path.Combine(p, "claude.exe")) ? Path.Combine(p, "claude.exe") : null);

    internal static bool Integridade(string arquivo, string sha = Sha256)
    {
        if (!File.Exists(arquivo)) return false;
        long n = new FileInfo(arquivo).Length;
        if (n <= 0 || n > LimiteBytes) return false;
        using var f = File.OpenRead(arquivo);
        return Convert.ToHexString(SHA256.HashData(f)).Equals(sha, StringComparison.OrdinalIgnoreCase);
    }

    static async Task Baixar(string destino, Action<string> progresso)
    {
        try
        {
            using var c = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("Ilhota-Claude-Installer/1.0");
            using var prazo = new CancellationTokenSource(TimeSpan.FromMinutes(12));
            using var r = await c.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead, prazo.Token);
            r.EnsureSuccessStatusCode();
            long? tamanho = r.Content.Headers.ContentLength;
            if (tamanho > LimiteBytes || tamanho == 0) throw new InvalidDataException("Tamanho do binário inválido");
            using var entrada = await r.Content.ReadAsStreamAsync(prazo.Token);
            using var f = new FileStream(destino, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true);
            byte[] buf = new byte[131072];
            long total = 0; int anterior = -10, l;
            while ((l = await entrada.ReadAsync(buf, prazo.Token)) > 0)
            {
                total += l;
                if (total > LimiteBytes) throw new InvalidDataException("Binário maior que o limite");
                await f.WriteAsync(buf.AsMemory(0,l), prazo.Token);
                if (tamanho > 0)
                {
                    int pct = (int)(100 * total / tamanho.Value);
                    if (pct >= anterior + 10) { anterior = pct; progresso("Baixando Claude Code… " + pct + "%"); }
                }
            }
            if (tamanho.HasValue && total != tamanho.Value) throw new InvalidDataException("Download incompleto");
        }
        catch (HttpRequestException e) when (e.HttpRequestError == HttpRequestError.SecureConnectionError && e.StatusCode == null)
        {
            Dados.Log("claude instalação: TLS HTTP; tentando BITS");
            if (File.Exists(destino)) File.Delete(destino);
            progresso("Baixando Claude Code pelo serviço do Windows…");
            await AtualizacaoBits.Baixar(Url, destino, 720);
        }
    }

    // Só afetar o binário gerenciado pela Ilhota; nenhuma variável de ambiente
    // persistida, nenhum settings.json alterado. Atualizações pelo próprio app.
    internal static bool Gerenciado(string exe)
    {
        var raiz = Path.GetFullPath(Path.Combine(Home, "runtime")) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(exe).StartsWith(raiz, StringComparison.OrdinalIgnoreCase);
    }

    internal static async Task<(int codigo, string saida)> Executar(string exe, string argumentos, string perfil = null)
    {
        var psi = new ProcessStartInfo(exe, argumentos)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(exe)
        };
        psi.Environment["DISABLE_UPDATES"] = "1";
        psi.Environment["CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC"] = "1";
        if (perfil != null)
        {
            Directory.CreateDirectory(perfil);
            psi.Environment["CLAUDE_CONFIG_DIR"] = perfil;
            psi.Environment.Remove("ANTHROPIC_API_KEY");
            psi.Environment.Remove("ANTHROPIC_AUTH_TOKEN");
        }
        using var p = Process.Start(psi) ?? throw new IOException("Claude Code não iniciou");
        var saida = p.StandardOutput.ReadToEndAsync(); var erro = p.StandardError.ReadToEndAsync();
        using var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        try { await p.WaitForExitAsync(prazo.Token); }
        catch (OperationCanceledException) { try { p.Kill(true); } catch { } throw new TimeoutException("Claude Code não respondeu no prazo"); }
        await erro;
        return (p.ExitCode, await saida);
    }

    internal static bool LerAutenticacao(string saida, out bool logado)
    {
        logado = false;
        try
        {
            // Rodar() pode anexar stderr depois do JSON. Ler somente o primeiro
            // objeto JSON sem confundir "CLI falhou" com "não está logado".
            int i = saida.IndexOf('{'); if (i < 0) return false;
            var leitor = new Utf8JsonReader(System.Text.Encoding.UTF8.GetBytes(saida[i..]));
            using var d = JsonDocument.ParseValue(ref leitor);
            if (!d.RootElement.TryGetProperty("loggedIn", out var v) || v.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return false;
            logado = v.GetBoolean(); return true;
        }
        catch (JsonException) { return false; }
    }

    internal static async Task<bool> Verificar(string exe, string perfil = null)
    {
        var (codigo, saida) = await Executar(exe, "--version", perfil);
        return codigo == 0 && saida.Trim().Equals(Versao + " (Claude Code)", StringComparison.Ordinal);
    }

    public static async Task<(bool ok, string erro)> Instalar(string home, Action<string> progresso)
    {
        await trava.WaitAsync();
        string etapa = "preparar a instalação", pasta = null;
        bool publicado = false;
        try
        {
            var existente = Achar(home);
            if (existente != null)
            {
                try { if (Integridade(existente) && await Verificar(existente)) return (true, ""); }
                catch (Exception e) { Dados.Log("claude instalação: runtime anterior indisponível: " + AtualizacaoBits.Detalhe(e)); }
            }
            pasta = RuntimeAssistente.NovaPasta(home, Versao);
            string exe = Path.Combine(pasta, "claude.exe");
            etapa = "baixar o Claude Code oficial";
            Dados.Log("claude instalação: baixando " + Versao);
            progresso("Baixando o Claude Code oficial…");
            await Baixar(exe, progresso);
            etapa = "verificar a integridade";
            progresso("Verificando o Claude Code…");
            if (!Integridade(exe)) throw new InvalidDataException("SHA-256 ou tamanho divergente");
            etapa = "verificar o executável";
            if (!await Verificar(exe)) throw new InvalidDataException("Claude Code não respondeu com a versão esperada");
            etapa = "finalizar a instalação";
            progresso("Finalizando a instalação…");
            RuntimeAssistente.Concluir(pasta, Versao);
            publicado = true;
            Dados.Log("claude instalação: concluída " + Versao);
            return (true, "");
        }
        catch (Exception e)
        {
            Dados.Log("claude instalação (" + etapa + "): " + AtualizacaoBits.Detalhe(e));
            string detalhe = e is HttpRequestException h && h.StatusCode is not null ? "HTTP " + (int)h.StatusCode.Value : "0x" + e.HResult.ToString("X8");
            return (false, "Não consegui " + etapa + " (" + detalhe + "). Tente novamente.");
        }
        finally { if (!publicado) RuntimeAssistente.LimparIncompleta(pasta, Versao); trava.Release(); }
    }
}
