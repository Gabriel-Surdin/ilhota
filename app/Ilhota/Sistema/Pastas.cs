// "Pastas também abrem nele": registra a Ilhota como o jeito de abrir pastas só para este usuário (sem administrador).
// Desligar tira o registro e volta ao Explorador do Windows. Se a Ilhota não estiver aberta, a pasta abre no do Windows.
using System.IO.Pipes;
using Microsoft.Win32;

namespace Ilhota.Sistema;

static class Pastas
{
    const string VERBO = "ilhota"; static readonly string[] ONDE = { "Directory", "Drive" };
    static string Tubo => "Ilhota.Pasta." + System.Diagnostics.Process.GetCurrentProcess().SessionId;

    public static void Abrir(bool nossa)
    {
        try
        {
            string exe = Environment.ProcessPath; bool mudou = false;
            foreach (var t in ONDE)
            {
                string raiz = @"Software\Classes\" + t + @"\shell"; using var k = Registry.CurrentUser.CreateSubKey(raiz); string cmd = $"\"{exe}\" --pasta \"%V\"";
                if (nossa)
                {
                    using var c = k.CreateSubKey(VERBO + @"\command"); if (c.GetValue("") as string == cmd && k.GetValue("") as string == VERBO) continue;
                    using (var v = k.CreateSubKey(VERBO)) { v.SetValue("", "Abrir na Ilhota"); if (k.GetValue("") is string antes && antes != VERBO) v.SetValue("antes", antes); }
                    c.SetValue("", cmd); k.SetValue("", VERBO); mudou = true;
                }
                else
                {
                    if (k.OpenSubKey(VERBO) == null) continue; string antes; using (var v = k.OpenSubKey(VERBO)) antes = v!.GetValue("antes") as string;
                    if (k.GetValue("") as string == VERBO) { if (antes != null) k.SetValue("", antes); else k.DeleteValue("", false); }
                    k.DeleteSubKeyTree(VERBO, false); mudou = true;
                }
            }
            if (mudou) { SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); Dados.Log("pastas: abrem " + (nossa ? "na Ilhota" : "no Windows")); }
        }
        catch (Exception e) { Dados.Log("pastas: " + e.Message); }
    }
    [System.Runtime.InteropServices.DllImport("shell32.dll")] static extern void SHChangeNotify(int ev, uint f, IntPtr a, IntPtr b);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);

    // a Ilhota aberta ouve os pedidos do "Ilhota.exe --pasta caminho"
    public static void Ouvir(Action<string> abrir) => Task.Run(async () =>
    {
        while (true)
            try { using var s = new NamedPipeServerStream(Tubo, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly); await s.WaitForConnectionAsync(); using var r = new StreamReader(s); string p = await r.ReadToEndAsync(); if (p == "" || Directory.Exists(p)) abrir(p); }
            catch { await Task.Delay(500); }
    });
    public static void Pedir(string p)
    {
        // "C:\" chega como C:" por causa da barra antes das aspas
        p = p.Trim().TrimEnd('"'); if (p == "inicio") p = ""; // o atalho "Arquivos" do menu Iniciar if (p.Length == 2 && p[1] == ':') p += "\\";
        try { AllowSetForegroundWindow(-1); using var c = new NamedPipeClientStream(".", Tubo, PipeDirection.Out, PipeOptions.CurrentUserOnly); c.Connect(700); using var w = new StreamWriter(c); w.Write(p); return; } catch { }
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + p + "\"") { UseShellExecute = false }); } catch { }
    }
}
