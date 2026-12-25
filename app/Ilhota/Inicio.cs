// Abrir junto com o Windows MAIS CEDO.
// O registro "Run" (o jeito normal) é aberto pelo Windows só depois de uma espera dele:
// a Ilhota podia abrir ~60 s depois da área de trabalho, com a barra do Windows à vista.
// Uma tarefa do Agendador ao entrar na conta abre logo no login, sem essa espera. É criada só para o próprio
// usuário (sem administrador). O "Run" continua como reserva: se as duas abrirem, a segunda fecha sozinha (Mutex).
using System.Diagnostics;
using System.Security.Principal;

namespace Ilhota;

static class Inicio
{
    const string NOME = "Ilhota (início rápido)";

    static int Schtasks(string args, out string saida)
    {
        var psi = new ProcessStartInfo("schtasks.exe", args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        using var p = Process.Start(psi)!;
        saida = (p.StandardOutput.ReadToEnd() + " " + p.StandardError.ReadToEnd()).Trim();
        p.WaitForExit(10000);
        return p.ExitCode;
    }

    // Cria (ou refaz, se o caminho do programa mudou) a tarefa. Chamado ao abrir, em segundo plano.
    public static void Garantir()
    {
        try
        {
            string exe = Application.ExecutablePath;
            string marca = Path.Combine(Dados.Pasta, "inicio-rapido.txt");
            if (File.Exists(marca) && File.ReadAllText(marca).Trim() == exe && Schtasks("/query /tn \"" + NOME + "\"", out _) == 0) return;
            string usuario = WindowsIdentity.GetCurrent().Name;
            string esc(string t) => System.Security.SecurityElement.Escape(t);
            string xml = $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo><Description>Abre a Ilhota logo ao entrar no Windows.</Description></RegistrationInfo>
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{esc(usuario)}</UserId></LogonTrigger></Triggers>
  <Principals><Principal id=""Author""><UserId>{esc(usuario)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>4</Priority>
    <StartWhenAvailable>false</StartWhenAvailable><AllowHardTerminate>false</AllowHardTerminate>
  </Settings>
  <Actions Context=""Author""><Exec><Command>{esc(exe)}</Command><Arguments>--logon</Arguments></Exec></Actions>
</Task>";
            string arq = Path.Combine(Path.GetTempPath(), "ilhota-inicio.xml");
            File.WriteAllText(arq, xml, System.Text.Encoding.Unicode);
            int r = Schtasks("/create /f /tn \"" + NOME + "\" /xml \"" + arq + "\"", out var saida);
            try { File.Delete(arq); } catch { }
            if (r == 0) { File.WriteAllText(marca, exe); Dados.Log("início rápido: tarefa criada"); }
            else Dados.Log("início rápido: o Windows não deixou criar a tarefa (" + r + "): " + saida);
        }
        catch (Exception e) { Dados.Log("início rápido: " + e.Message); }
    }

    public static void Tirar()
    {
        try
        {
            Schtasks("/delete /f /tn \"" + NOME + "\"", out _);
            File.Delete(Path.Combine(Dados.Pasta, "inicio-rapido.txt"));
            Dados.Log("início rápido: tarefa removida");
        }
        catch (Exception e) { Dados.Log("início rápido (tirar): " + e.Message); }
    }
}
