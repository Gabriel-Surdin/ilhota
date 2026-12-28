// 0.27: a limpeza não segue atalhos, respeita a idade e só chama de resto o que tem o nome do programa.
using System.Diagnostics;
using Ilhota.Sistema;

static class LimpezaTestes
{
    static void Ok(bool x, string m) { if (!x) throw new Exception("limpeza: " + m); }
    public static void Rodar()
    {
        string r = Path.Combine(Path.GetTempPath(), "ilhota-limpeza-" + Guid.NewGuid().ToString("N")), a = Path.Combine(r, "alvo"), fora = Path.Combine(r, "fora");
        try
        {
            Directory.CreateDirectory(Path.Combine(a, "sub", "fundo")); Directory.CreateDirectory(fora);
            void Arq(string c, int n, bool velho) { File.WriteAllBytes(c, new byte[n]); if (velho) { var d = DateTime.UtcNow.AddDays(-3); File.SetCreationTimeUtc(c, d); File.SetLastWriteTimeUtc(c, d); } }
            Arq(Path.Combine(fora, "precioso.txt"), 500, true); Arq(Path.Combine(a, "velho.tmp"), 1000, true); Arq(Path.Combine(a, "novo.tmp"), 200, false); Arq(Path.Combine(a, "sub", "fundo", "leitura.tmp"), 300, true);
            File.SetAttributes(Path.Combine(a, "sub", "fundo", "leitura.tmp"), FileAttributes.ReadOnly);
            using (var p = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{Path.Combine(a, "atalho")}\" \"{fora}\"") { CreateNoWindow = true })) p.WaitForExit();
            Ok(Directory.Exists(Path.Combine(a, "atalho")), "não criou o atalho do teste");
            Ok(Limpeza.Tamanho(a) == 1500, "tamanho contou o atalho: " + Limpeza.Tamanho(a));
            var lim = DateTime.UtcNow.AddDays(-1);
            Ok(Limpeza.Esvaziar(a, f => f.LastWriteTimeUtc < lim) == 1300, "não liberou o que devia"); Ok(File.Exists(Path.Combine(a, "novo.tmp")), "apagou um arquivo novo");
            using (File.Open(Path.Combine(a, "novo.tmp"), FileMode.Open, FileAccess.Read, FileShare.None)) Ok(Limpeza.Esvaziar(a) == 0, "contou um arquivo em uso");
            Ok(Limpeza.Esvaziar(a) == 200 && Directory.Exists(a), "não esvaziou"); Ok(File.Exists(Path.Combine(fora, "precioso.txt")), "seguiu o atalho e apagou o que estava fora");
        }
        finally { try { Directory.Delete(Path.Combine(a, "atalho")); } catch { } try { Directory.Delete(r, true); } catch { } }

        Ok(Limpeza.Separar("\"C:\\a b\\un.exe\" /S") == ("C:\\a b\\un.exe", "/S"), "comando com aspas"); Ok(Limpeza.Separar("C:\\a b\\un.exe /S") == ("C:\\a b\\un.exe", "/S"), "comando sem aspas");
        Ok(Limpeza.Separar("MsiExec.exe /I{ABC}").args == "/X{ABC}", "msi abria a instalação em vez de desinstalar");

        var n = Limpeza.NomesDe("Alfa Editor 2.4.1 (x64)", @"C:\Program Files\Alfa Editor"); Ok(n.Contains("alfaeditor"), "nome sem a versão");
        foreach (var comum in new[] { "Google", "Steam", "Java 8.1", "Microsoft" }) Ok(!Limpeza.NomesDe(comum, "").Any(x => x is "google" or "steam" or "java" or "microsoft"), "nome de muita gente virou resto: " + comum);
        Ok(!Limpeza.NomesDe("Alfa Editor", @"C:\Program Files\Common Files").Contains("commonfiles"), "pasta compartilhada virou resto");

        var hoje = DateTime.Now; Dictionary<string, double> D(double x, double y) => new() { ["x"] = x, ["y"] = y };
        Ok(Limpeza.Cresceu(new() { (hoje.AddDays(-6), D(100, 9000)), (hoje.AddDays(-1), D(6000, 9000)) }, D(7000, 9100), hoje) is ("x", 6900), "não viu a pasta que cresceu");
        Ok(Cuidados.Venceu(hoje.AddDays(-8), hoje, "semana") && !Cuidados.Venceu(hoje.AddDays(-6), hoje, "semana") && !Cuidados.Venceu(hoje.AddDays(-8), hoje, "mes") && Cuidados.Venceu(hoje.AddDays(-31), hoje, "mes") && Cuidados.Venceu(hoje.AddDays(40), hoje, "mes"), "limpeza na hora marcada");
        Ok(Limpeza.Cresceu(new() { (hoje.AddDays(-20), D(100, 9000)) }, D(7000, 9100), hoje).caminho == null, "comparou com mais de uma semana"); Ok(Limpeza.Cresceu(new(), D(7000, 1), hoje).caminho == null, "avisou na primeira vez");

        // ajustes do Windows: muda e volta exatamente ao que era (inclusive quando o valor nem existia)
        const string C = @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo";
        object Ler() { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(C); return k?.GetValue("Enabled"); }
        var antes = Ler(); AjustesWindows.Mudar("anuncio", false); Ok(Ler() is 0, "não desligou"); AjustesWindows.Mudar("anuncio", true); Ok(Ler() is 1, "não ligou"); AjustesWindows.Voltar(); Ok(Equals(Ler(), antes), "não voltou como estava");
    }
}
