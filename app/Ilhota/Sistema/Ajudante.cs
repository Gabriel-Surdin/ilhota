// Conversa com o ajudante (AjudanteNativo/Ajudante.cpp), a única parte que roda como administrador, e só se a pessoa ligar.
// Ele mora em Arquivos de Programas, onde nenhum programa comum consegue trocá-lo, e só atende pedidos de uma lista fechada.
using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;

namespace Ilhota.Sistema;

static class Ajudante
{
    const int VERSAO = 1; // a mesma do Ajudante.cpp
    const string TAREFA = "Ilhota (ajudante)";
    static string Instalado => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Ilhota", "IlhotaAjudante.exe");
    static string Daqui => Path.Combine(AppContext.BaseDirectory, "IlhotaAjudante.exe");
    static readonly SemaphoreSlim vez = new(1, 1); static int versao; static bool ocupado, falhou;
    public static bool Tem => File.Exists(Instalado);
    public static object Estado() => new { tem = Tem, velho = Tem && versao != 0 && versao < VERSAO, ocupado, falhou };

    // null = não respondeu (não está instalado, a pessoa tirou a tarefa…)
    public static string Pedir(string pedido, int esperar = 120000)
    {
        if (!Tem) return null;
        vez.Wait();
        try
        {
            for (int i = 0; i < 2; i++)
            {
                try
                {
                    using var c = new NamedPipeClientStream(".", "Ilhota.Ajudante." + Process.GetCurrentProcess().SessionId, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
                    c.Connect(i == 0 ? 250 : 5000); using var fim = new CancellationTokenSource(esperar);
                    c.WriteAsync(Encoding.ASCII.GetBytes(pedido + "\n"), fim.Token).AsTask().GetAwaiter().GetResult();
                    using var r = new StreamReader(c, Encoding.ASCII); string s = r.ReadLineAsync(fim.Token).AsTask().GetAwaiter().GetResult();
                    if (s == "ok") return ""; if (s != null && s.StartsWith("ok ")) return s[3..]; Dados.Log("ajudante: " + pedido + " -> " + s); return null;
                }
                catch (Exception e) when (e is TimeoutException or IOException or FileNotFoundException) { if (i == 1 || !Abrir()) { Dados.Log("ajudante: não respondeu (" + e.Message + ")"); return null; } }
                catch (Exception e) { Dados.Log("ajudante: " + e.Message); return null; }
            }
            return null;
        }
        finally { vez.Release(); }
    }
    static bool Abrir()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), "/run /tn \"" + TAREFA + "\"") { UseShellExecute = false, CreateNoWindow = true });
            p.WaitForExit(10000); return p.HasExited && p.ExitCode == 0;
        }
        catch { return false; }
    }

    // ao abrir a Ilhota: já deixa ele de pé, para a tecla Windows
    public static void Comecar(bool tecla) { if (!Tem) return; Task.Run(() => { if (int.TryParse(Pedir("ola"), out int v)) versao = v; Pedir("tecla " + (tecla ? 1 : 0)); }); }
    public static void Tecla(bool on) { if (Tem) Task.Run(() => Pedir("tecla " + (on ? 1 : 0))); }

    static string MeuSid() { using var i = WindowsIdentity.GetCurrent(); return i.User!.Value; }
    // 0 = deu certo; -1 = a pessoa disse não no aviso do Windows
    static int ComoAdministrador(params string[] a)
    {
        try
        {
            var i = new ProcessStartInfo(Daqui) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }; foreach (var x in a) i.ArgumentList.Add(x);
            using var p = Process.Start(i); if (!p.WaitForExit(60000)) return -2; return p.ExitCode;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return -1; }
        catch (Exception e) { Dados.Log("ajudante: " + e.Message); return -3; }
    }
    public static void Ligar(bool on, bool tecla, Action mudou)
    {
        if (ocupado) return; ocupado = true; falhou = false; mudou();
        int r = on ? ComoAdministrador("--instalar", MeuSid()) : ComoAdministrador("--remover");
        Dados.Log($"ajudante: {(on ? "ligar" : "desligar")} -> {r}"); versao = 0;
        if (on && r == 0) { if (int.TryParse(Pedir("ola"), out int v)) { versao = v; Pedir("tecla " + (tecla ? 1 : 0)); } else falhou = true; }
        else if (r != 0 && r != -1) falhou = true;
        ocupado = false; mudou();
    }
    public static object LiberarPasta(string pasta)
    {
        if (!Directory.Exists(pasta) && !File.GetAttributes(pasta).HasFlag(FileAttributes.Directory)) return new { ok = false };
        int r = ComoAdministrador("--liberar", MeuSid(), Path.TrimEndingDirectorySeparator(Path.GetFullPath(pasta))); Dados.Log("ajudante: liberar uma pasta -> " + r);
        return new { ok = r == 0, desistiu = r == -1 };
    }
}
