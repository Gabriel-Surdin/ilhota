// Ilhota: a ilha no topo da tela que substitui a barra de tarefas do Windows.
//
// Modos do Ilhota.exe:
//   (sem nada) ou --logon   abre a ilha (o --logon vem do início com o Windows)
//   --guardiao <pid>        o vigia da barra (ver Guardiao.cs)
//   --devolver              devolve a barra do Windows e sai
//   --fechar                fecha a Ilhota que estiver aberta e devolve a barra (instalador e desinstalador usam)
using System.Diagnostics;

namespace Ilhota;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "--pasta") { Sistema.Pastas.Pedir(args[1]); return 0; }
        Dados.Preparar();

        if (args.Contains("--devolver")) { Barra.Devolver(); return 0; }
        if (args.Length >= 2 && args[0] == "--guardiao" && int.TryParse(args[1], out int pid))
        {
            ApplicationConfiguration.Initialize();
            return Guardiao.Rodar(pid);
        }
        if (args.Contains("--fechar")) { FecharAberta(); return 0; }

        using var unica = new Mutex(true, @"Local\Ilhota.Unica", out bool primeira);
        if (!primeira) return 0;

        // Uma atualização já baixada é instalada antes de abrir (o instalador fecha, instala e abre de novo).
        if (Atualizacao.AplicarPendente()) return 0;

        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) => Dados.Log("erro: " + e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (s, e) => { Dados.Log("erro fatal: " + e.ExceptionObject); Barra.Devolver(); };
        Microsoft.Win32.SystemEvents.SessionEnding += (s, e) => Barra.ParaDesligar();

        Dados.Log("abrindo a Ilhota " + Dados.Versao + (args.Contains("--logon") ? " (início com o Windows, PC ligado há " + Environment.TickCount64 / 1000 + " s)" : ""));
        Sistema.Baloes.Conferir(File.Exists(Dados.Config), Path.Combine(Dados.Pasta, "baloes-originais.txt"));
        Dados.PrimeiraVez();
        Guardiao.Iniciar();
        // Abrindo com o Windows: garante a tarefa de início rápido (em segundo plano, não atrasa a ilha)
        Task.Run(() => { try { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"); if (k?.GetValue("Ilhota") != null) Inicio.Garantir(); } catch { } });
        try { Application.Run(new Gerente()); }
        catch (Exception e)
        {
            Dados.Log("erro ao abrir: " + e);
            MessageBox.Show("A Ilhota não conseguiu abrir. A barra do Windows continua normal.\n\n" + e.Message, "Ilhota");
        }
        finally { Barra.Devolver(); }
        return 0;
    }

    // Pede para a Ilhota aberta fechar direitinho; se não fechar em 5 s, força. Depois garante a barra.
    static void FecharAberta()
    {
        var eu = Environment.ProcessId;
        // o que a Ilhota troca no Windows volta ao jeito dele; ao abrir de novo, ela religa o que estava ligado
        Sistema.Pastas.Abrir(false); Sistema.Encaixe.BarraDoWindows(true);
        var janela = Nativo.FindWindow(null, Janela.Titulo);
        if (janela != IntPtr.Zero) Nativo.PostMessage(janela, Nativo.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        var limite = DateTime.Now.AddSeconds(5);
        while (DateTime.Now < limite && Process.GetProcessesByName("Ilhota").Any(p => p.Id != eu)) Thread.Sleep(200);
        foreach (var p in Process.GetProcessesByName("Ilhota"))
            if (p.Id != eu) { try { p.Kill(); p.WaitForExit(3000); } catch { } }
        Sistema.Mesa.Icones(true);
        Barra.Devolver();
    }
}
