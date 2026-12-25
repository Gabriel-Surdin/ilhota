using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Ilhota.Sistema;

// Pacote completo publicado pelo OpenAI Codex, não apenas o executável.
// Conservar a estrutura bin/codex-resources/codex-path. Sem npm, scripts de
// instalação, PATH global, elevação ou alteração da configuração do app oficial.
static class CodexInstalacao
{
    internal const string Versao = "0.179.0";
    internal const string Asset = "codex-package-x86_64-pc-windows-msvc.tar.gz";
    internal const string Url = "https://github.com/openai/codex/releases/download/rust-v" + Versao + "/" + Asset;
    internal const long Tamanho = 207424517;
    internal const string Sha256 = "8de841b1c6a3615a95f573ea20825d8b1f7f3c545a8dc6ebc5c1e0fcb0c1cf16";
    static readonly SemaphoreSlim trava = new(1, 1);

    // A instalação antiga 0.16.26 continua válida; preferir slots publicados.
    internal static string Raiz(string home) => RuntimeAssistente.Buscar(home, Versao,
        pasta => ResolverPacote(Path.Combine(pasta, "pacote"))) ?? Path.Combine(home, "runtime", Versao);
    internal static string ResolverPacote(string pacote)
    {
        if (Completo(pacote)) return pacote;
        if (!Directory.Exists(pacote)) return null;
        var filhos = Directory.GetDirectories(pacote);
        return filhos.Length == 1 && Directory.GetFiles(pacote).Length == 0 && Completo(filhos[0]) ? filhos[0] : null;
    }
    internal static string Executavel(string raiz) => Path.Combine(raiz, "bin", "codex.exe");
    internal static bool Completo(string raiz) => new[] {
        "codex-package.json", "bin/codex.exe", "bin/codex-code-mode-host.exe",
        "codex-path/rg.exe", "codex-resources/codex-command-runner.exe", "codex-resources/codex-windows-sandbox-setup.exe"
    }.All(n => File.Exists(Path.Combine(raiz, n)));

    internal static bool Integridade(string arquivo, long tamanho, string sha)
    {
        if (!File.Exists(arquivo) || new FileInfo(arquivo).Length != tamanho) return false;
        using var f = File.OpenRead(arquivo);
        return Convert.ToHexString(SHA256.HashData(f)).Equals(sha, StringComparison.OrdinalIgnoreCase);
    }

    static async Task Baixar(string destino, Action<string> progresso)
    {
        try
        {
            using var c = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("Ilhota-Codex-Installer/1.0");
            using var prazo = new CancellationTokenSource(TimeSpan.FromMinutes(12));
            using var r = await c.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead, prazo.Token);
            r.EnsureSuccessStatusCode();
            if (r.Content.Headers.ContentLength is long n && n != Tamanho) throw new InvalidDataException("Tamanho do pacote divergente");
            using var entrada = await r.Content.ReadAsStreamAsync(prazo.Token);
            using var f = new FileStream(destino, FileMode.CreateNew, FileAccess.Write, FileShare.None, 131072, true);
            byte[] buf = new byte[131072];
            long total = 0; int anterior = -10;
            int l;
            while ((l = await entrada.ReadAsync(buf, prazo.Token)) > 0)
            {
                total += l; if (total > Tamanho) throw new InvalidDataException("Pacote maior que o esperado");
                await f.WriteAsync(buf.AsMemory(0, l), prazo.Token);
                int pct = (int)(100 * total / Tamanho);
                if (pct >= anterior + 10) { anterior = pct; progresso("Baixando Codex… " + pct + "%"); }
            }
        }
        catch (HttpRequestException e) when (e.HttpRequestError == HttpRequestError.SecureConnectionError && e.StatusCode == null)
        {
            // Mesmo transporte alternativo já validado no atualizador da Ilhota.
            // Não contorna recusas HTTP, erros de verificação ou políticas do PC.
            Dados.Log("codex instalação: TLS HTTP; tentando BITS");
            if (File.Exists(destino)) File.Delete(destino);
            progresso("Baixando Codex pelo serviço do Windows…");
            await AtualizacaoBits.Baixar(Url, destino, 720);
        }
    }

    // Extração somente após a conferência integral do pacote. Diretório novo e
    // exclusivo; rejeitar saída da raiz, links, ADS e arquivos duplicados.
    internal static void Extrair(string arquivo, string destino)
    {
        var raiz = Path.GetFullPath(destino).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(raiz);
        using var f = File.OpenRead(arquivo);
        using var gz = new GZipStream(f, CompressionMode.Decompress);
        using var tar = new TarReader(gz);
        long total = 0; int arquivos = 0;
        TarEntry e;
        while ((e = tar.GetNextEntry()) != null)
        {
            string nome = e.Name.Replace('/', Path.DirectorySeparatorChar);
            if (e.Name.Contains('\\') || e.Name.Contains(':') || Path.IsPathRooted(nome)) throw new InvalidDataException("Caminho inválido no pacote");
            string caminho = Path.GetFullPath(Path.Combine(raiz, nome));
            if (caminho.Equals(raiz.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase) && e.EntryType == TarEntryType.Directory) continue;
            if (!caminho.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Caminho fora do pacote");
            if (++arquivos > 20000) throw new InvalidDataException("Muitos arquivos no pacote");
            if (e.EntryType == TarEntryType.Directory) { Directory.CreateDirectory(caminho); continue; }
            if (e.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile)) throw new InvalidDataException("Tipo de entrada não permitido");
            total += e.Length;
            if (total > 2L * 1024 * 1024 * 1024) throw new InvalidDataException("Pacote descompactado muito grande");
            Directory.CreateDirectory(Path.GetDirectoryName(caminho));
            using var saida = new FileStream(caminho, FileMode.CreateNew);
            e.DataStream?.CopyTo(saida);
            if (saida.Length != e.Length) throw new InvalidDataException("Arquivo incompleto");
        }
    }

    internal static async Task<bool> Verificar(string exe, string home)
    {
        var p = new ProcessStartInfo(exe, "--version") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        p.Environment["CODEX_HOME"] = home;
        p.Environment.Remove("OPENAI_API_KEY");
        using var processo = Process.Start(p);
        if (processo == null) return false;
        var saida = processo.StandardOutput.ReadToEndAsync(); var erro = processo.StandardError.ReadToEndAsync();
        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try { await processo.WaitForExitAsync(limite.Token); }
        catch (OperationCanceledException) { try { processo.Kill(true); } catch { } return false; }
        await erro;
        return processo.ExitCode == 0 && (await saida).Trim().EndsWith(" " + Versao, StringComparison.Ordinal);
    }

    public static async Task<(bool ok, string erro)> Instalar(string home, Action<string> progresso)
    {
        await trava.WaitAsync();
        string etapa = "preparar a instalação", temporario = null;
        bool publicado = false;
        try
        {
            string raiz = Raiz(home);
            if (Completo(raiz))
            {
                try { if (await Verificar(Executavel(raiz), home)) return (true, ""); }
                catch (Exception e) { Dados.Log("codex instalação: runtime anterior indisponível: " + AtualizacaoBits.Detalhe(e)); }
            }
            temporario = RuntimeAssistente.NovaPasta(home, Versao);
            string arquivo = Path.Combine(temporario, Asset), pacote = Path.Combine(temporario, "pacote");
            etapa = "baixar o pacote oficial";
            Dados.Log("codex instalação: baixando " + Versao);
            progresso("Baixando o Codex oficial…");
            await Baixar(arquivo, progresso);
            etapa = "verificar a integridade";
            progresso("Verificando o pacote…");
            if (!Integridade(arquivo, Tamanho, Sha256)) throw new InvalidDataException("SHA-256/tamanho divergente");
            etapa = "descompactar o pacote";
            progresso("Preparando o Codex…");
            await Task.Run(() => Extrair(arquivo, pacote));
            pacote = ResolverPacote(pacote) ?? throw new InvalidDataException("Estrutura do pacote incompleta");
            etapa = "verificar o executável";
            if (!await Verificar(Executavel(pacote), home)) throw new InvalidDataException("Codex não respondeu com a versão esperada");
            etapa = "finalizar a instalação";
            // Sem Directory.Move após executar o Codex. O pacote validado
            // permanece no próprio slot; o marcador libera sua descoberta.
            RuntimeAssistente.Concluir(temporario, Versao);
            publicado = true;
            try { File.Delete(arquivo); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            Dados.Log("codex instalação: concluída " + Versao);
            return (true, "");
        }
        catch (Exception e)
        {
            Dados.Log("codex instalação (" + etapa + "): " + AtualizacaoBits.Detalhe(e));
            string detalhe = e is HttpRequestException h && h.StatusCode is not null ? " (HTTP " + (int)h.StatusCode.Value + ")" : " (0x" + e.HResult.ToString("X8") + ")";
            return (false, "Não consegui " + etapa + detalhe + ". Tente novamente.");
        }
        finally
        {
            if (!publicado) RuntimeAssistente.LimparIncompleta(temporario, Versao);
            trava.Release();
        }
    }
}
