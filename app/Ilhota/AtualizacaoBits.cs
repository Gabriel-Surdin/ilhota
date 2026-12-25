// Alternativa de transferência usando o BITS do Windows com o proxy e a política TLS do sistema.
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Ilhota;

static class AtualizacaoBits
{
    // Script fixo; dados são repassados por variáveis de ambiente, nunca concatenados como comandos.
    // Cada transferência tem nome único, prazo e limpeza do próprio job.
    const string Script = """
        $ErrorActionPreference = 'Stop'
        $ProgressPreference = 'SilentlyContinue'
        $job = $null
        try {
            Import-Module BitsTransfer -ErrorAction Stop
            $relogio = [System.Diagnostics.Stopwatch]::StartNew()
            $job = Start-BitsTransfer -Source $env:ILHOTA_BITS_URL -Destination $env:ILHOTA_BITS_DESTINO -DisplayName $env:ILHOTA_BITS_JOB -TransferType Download -Asynchronous -ErrorAction Stop
            $id = $job.JobId
            while ($true) {
                $job = Get-BitsTransfer -JobId $id -ErrorAction Stop
                $estado = [string]$job.JobState
                if ($estado -eq 'Transferred') {
                    Complete-BitsTransfer -BitsJob $job -ErrorAction Stop
                    $job = $null
                    exit 0
                }
                if ($estado -in @('Error','Cancelled','Acknowledged','Suspended')) {
                    throw "BITS: $estado; $($job.ErrorCode); $($job.ErrorDescription)"
                }
                if ($relogio.Elapsed.TotalSeconds -ge [int]$env:ILHOTA_BITS_SEGUNDOS) {
                    throw "BITS: tempo limite; $estado; $($job.ErrorCode); $($job.ErrorDescription)"
                }
                Start-Sleep -Milliseconds 400
            }
        } catch {
            [Console]::Error.WriteLine($_.Exception.Message)
            exit 1
        } finally {
            if ($null -ne $job) {
                Remove-BitsTransfer -BitsJob $job -Confirm:$false -ErrorAction SilentlyContinue
            }
        }
        """;

    const string Limpeza = """
        Import-Module BitsTransfer -ErrorAction Stop
        Get-BitsTransfer -Name $env:ILHOTA_BITS_JOB -ErrorAction SilentlyContinue |
            Where-Object { $_.DisplayName -eq $env:ILHOTA_BITS_JOB } |
            Remove-BitsTransfer -Confirm:$false -ErrorAction SilentlyContinue
        """;

    public static async Task Baixar(string url, string destino, int segundos)
    {
        string nome = "Ilhota-Atualizacao-" + Guid.NewGuid().ToString("N");
        try
        {
            await Executar(Script, nome, url, destino, segundos, segundos + 20);
            if (!File.Exists(destino)) throw new IOException("BITS não disponibilizou o arquivo");
        }
        catch
        {
            // Também cobre a interrupção forçada do PowerShell; não toca jobs de outros apps.
            try { await Executar(Limpeza, nome, url, destino, segundos, 15); }
            catch (Exception e) { Dados.Log("atualização (limpeza BITS): " + Detalhe(e)); }
            throw;
        }
    }

    static async Task Executar(string script, string nome, string url, string destino, int segundos, int prazo)
    {
        string ps = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var info = new ProcessStartInfo(ps)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardError = true, RedirectStandardOutput = true
        };
        foreach (string arg in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", script })
            info.ArgumentList.Add(arg);
        info.Environment["ILHOTA_BITS_URL"] = url;
        info.Environment["ILHOTA_BITS_DESTINO"] = destino;
        info.Environment["ILHOTA_BITS_JOB"] = nome;
        info.Environment["ILHOTA_BITS_SEGUNDOS"] = segundos.ToString(CultureInfo.InvariantCulture);

        using var processo = Process.Start(info) ?? throw new IOException("Windows PowerShell indisponível");
        var erro = processo.StandardError.ReadToEndAsync();
        var saida = processo.StandardOutput.ReadToEndAsync();
        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(prazo));
        try { await processo.WaitForExitAsync(limite.Token); }
        catch (OperationCanceledException)
        {
            try { if (!processo.HasExited) processo.Kill(true); } catch { }
            throw new TimeoutException("BITS: PowerShell não concluiu dentro do prazo");
        }
        await saida;
        string mensagem = await erro;
        if (processo.ExitCode != 0)
            throw new IOException("BITS: saída " + processo.ExitCode + " — " + Sanear(mensagem));
    }

    // Registra a causa útil, sem incluir URLs assinadas de redirecionamento ou mensagens enormes.
    static string Sanear(string mensagem)
    {
        var s = Regex.Replace(mensagem ?? "", @"https?://[^\s""<>]+", "[URL]", RegexOptions.IgnoreCase);
        s = s.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return s.Length > 500 ? s[..500] : s;
    }

    public static string Detalhe(Exception ex)
    {
        var partes = new List<string>();
        for (var e = ex; e != null && partes.Count < 4; e = e.InnerException)
            partes.Add(e.GetType().Name + " (0x" + e.HResult.ToString("X8") + "): " + Sanear(e.Message));
        return string.Join(" | ", partes);
    }
}
