// O PC: processador, memória, discos, placa de vídeo (NVIDIA) e o que mais está gastando.
// Só é lido com a aba PC aberta (a página pede a cada 2 s).
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Ilhota.Sistema;

static class Processos
{
    [StructLayout(LayoutKind.Sequential)] struct FILETIME { public uint lo, hi; public readonly ulong V => ((ulong)hi << 32) | lo; }
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);
    [StructLayout(LayoutKind.Sequential)]
    sealed class MEMSTATUS { public uint len = 64; public uint carga; public ulong total, livre, totalPage, livrePage, totalVirt, livreVirt, ext; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MEMSTATUS m);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int f, StringBuilder s, ref int n);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int acesso, bool herdar, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    static ulong idleAntes, totalAntes;
    static DateTime procAntesEm = DateTime.MinValue;
    static Dictionary<int, TimeSpan> procAntes = new();
    static readonly Dictionary<string, (string nome, string caminho)> conhecidos = new();
    static string cpuNome, smi;
    static readonly object trava = new();

    // Ordem da lista: 0 = memória, 1 = processador, 2 = vídeo (o usuário escolhe clicando no título da coluna).
    public static int Ordem = 0;

    public static Dictionary<string, object> Ler()
    {
        lock (trava)
        {
            var d = new Dictionary<string, object>();
            if (GetSystemTimes(out var fi, out var fk, out var fu))
            {
                ulong idle = fi.V, total = fk.V + fu.V;
                if (totalAntes > 0 && total > totalAntes) d["cpu"] = Math.Round(100.0 * (1 - (double)(idle - idleAntes) / (total - totalAntes)));
                idleAntes = idle; totalAntes = total;
            }
            if (cpuNome == null)
            {
                try { using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"); cpuNome = Convert.ToString(k?.GetValue("ProcessorNameString"))?.Trim() ?? ""; }
                catch { cpuNome = ""; }
            }
            d["cpuNome"] = cpuNome.Replace("Intel(R) Core(TM) ", "").Replace(" CPU", "").Replace("AMD ", "");
            var m = new MEMSTATUS();
            d["ram"] = Cuidados.Ram();
            if (GlobalMemoryStatusEx(m)) { d["ramTotal"] = Math.Round(m.total / 1073741824.0, 1); d["ramUsada"] = Math.Round((m.total - m.livre) / 1073741824.0, 1); }
            var discos = new List<object>();
            foreach (var di in DriveInfo.GetDrives())
            {
                try
                {
                    if (di.DriveType != DriveType.Fixed || !di.IsReady) continue;
                    discos.Add(new Dictionary<string, object> { ["letra"] = di.Name.TrimEnd('\\'), ["nome"] = di.VolumeLabel, ["total"] = Math.Round(di.TotalSize / 1073741824.0), ["usado"] = Math.Round((di.TotalSize - di.TotalFreeSpace) / 1073741824.0) });
                }
                catch { }
            }
            d["discos"] = discos;
            var gpu = Gpu(); if (gpu != null) d["gpu"] = gpu;
            d["apps"] = Apps();
            return d;
        }
    }

    static Dictionary<string, object> Gpu()
    {
        if (smi == null)
        {
            smi = "";
            foreach (var c in new[] { Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe"), @"C:\Program Files\NVIDIA Corporation\NVSMI\nvidia-smi.exe" })
                if (File.Exists(c)) { smi = c; break; }
        }
        if (smi == "") return null;
        try
        {
            var psi = new ProcessStartInfo(smi, "--query-gpu=name,utilization.gpu,temperature.gpu,memory.used,memory.total --format=csv,noheader,nounits")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using var p = Process.Start(psi)!;
            string s = p.StandardOutput.ReadLine(); p.WaitForExit(3000);
            if (string.IsNullOrEmpty(s)) return null;
            var c = s.Split(',');
            if (c.Length < 5) return null;
            static double Num(string x) { double.TryParse(x.Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double v); return v; }
            return new() { ["nome"] = c[0].Trim().Replace("NVIDIA GeForce ", ""), ["uso"] = Num(c[1]), ["temp"] = Num(c[2]), ["memUsada"] = Math.Round(Num(c[3]) / 1024, 1), ["memTotal"] = Math.Round(Num(c[4]) / 1024, 1) };
        }
        catch { return null; }
    }

    // 0.22.1: o navegador interno (msedgewebview2) da Ilhota conta como "Ilhota"; o dos outros programas fica separado.
    public static volatile uint[] Navegadores = Array.Empty<uint>();
    internal const string WebView = "msedgewebview2";
    internal static HashSet<uint> Nossos() { var n = Navegadores; return n.Length > 0 ? AltTab.ComFilhos(n) : new(); }

    // 0.28: a memória que é só de cada processo, como o Gerenciador de Tarefas mostra. A conta antiga somava, em cada
    // pedaço do navegador, as partes que eles dividem, e a Ilhota (e o Edge) pareciam gastar bem mais do que gastam.
    [System.Runtime.InteropServices.DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int classe, IntPtr buf, int tam, out int precisa);
    public static Dictionary<int, long> MemoriaPropria()
    {
        var r = new Dictionary<int, long>(); int tam = 1 << 20; IntPtr b = IntPtr.Zero;
        try
        {
            for (int i = 0; i < 6; i++)
            {
                b = System.Runtime.InteropServices.Marshal.AllocHGlobal(tam); int st = NtQuerySystemInformation(5, b, tam, out int precisa);
                if (st == 0) break; System.Runtime.InteropServices.Marshal.FreeHGlobal(b); b = IntPtr.Zero; if (st != unchecked((int)0xC0000004)) return r; tam = Math.Max(precisa, tam) + (1 << 18);
            }
            if (b == IntPtr.Zero) return r;
            for (var p = b; ;) { long m = System.Runtime.InteropServices.Marshal.ReadInt64(p, 8); int id = (int)System.Runtime.InteropServices.Marshal.ReadInt64(p, 80); if (id > 0 && m > 0) r[id] = m; int d = System.Runtime.InteropServices.Marshal.ReadInt32(p); if (d == 0) break; p += d; }
        }
        catch { r.Clear(); }
        finally { if (b != IntPtr.Zero) System.Runtime.InteropServices.Marshal.FreeHGlobal(b); }
        return r;
    }

    static List<object> Apps()
    {
        var nossos = Nossos();
        var agora = DateTime.UtcNow;
        double seg = (agora - procAntesEm).TotalSeconds;
        var novos = new Dictionary<int, TimeSpan>();
        var grupo = new Dictionary<string, double[]>(); // nome -> [cpu %, memória MB, vídeo %]
        var gpu = Ilhota.Sistema.Gpu.PorProcesso();
        var so = MemoriaPropria();
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id is 0 or 4) continue;
                string n = p.ProcessName;
                if (n is "Idle" or "System" or "Registry" or "Memory Compression" or "Secure System") continue;
                if (n.Equals(WebView, StringComparison.OrdinalIgnoreCase) && nossos.Contains((uint)p.Id)) n = "Ilhota";
                double cpu = 0;
                try
                {
                    var t = p.TotalProcessorTime; novos[p.Id] = t;
                    if (seg > 0.5 && seg < 30 && procAntes.TryGetValue(p.Id, out var a)) cpu = (t - a).TotalSeconds / seg / Environment.ProcessorCount * 100;
                }
                catch { }
                if (!grupo.TryGetValue(n, out var g)) { g = new double[3]; grupo[n] = g; }
                g[0] += cpu; g[1] += (so.TryGetValue(p.Id, out long prop) ? prop : p.WorkingSet64) / 1048576.0;
                if (gpu.TryGetValue(p.Id, out double gv)) g[2] = Math.Max(g[2], gv);
                if (!conhecidos.ContainsKey(n)) { string c = n == "Ilhota" ? Environment.ProcessPath ?? "" : Caminho(p.Id); conhecidos[n] = (c == "" ? "" : Descricao(c), c); }
            }
            catch { }
            finally { p.Dispose(); }
        }
        procAntes = novos; procAntesEm = agora;
        return grupo.OrderByDescending(x => x.Value[Ordem == 1 ? 0 : Ordem == 2 ? 2 : 1]).ThenByDescending(x => x.Value[1]).Take(8).Select(x =>
        {
            conhecidos.TryGetValue(x.Key, out var k);
            return (object)new Dictionary<string, object>
            {
                ["id"] = x.Key,
                ["nome"] = string.IsNullOrEmpty(k.nome) ? x.Key : k.nome,
                ["icone"] = Som.Icone(k.caminho),
                ["cpu"] = Math.Round(x.Value[0], 1),
                ["ram"] = Math.Round(x.Value[1]),
                ["gpu"] = Math.Round(Math.Min(100, x.Value[2]), 1)
            };
        }).ToList();
    }

    // Fecha um app (todas as janelas/processos com esse nome): primeiro pede com educação, depois força.
    // Devolve o caminho do programa (para reiniciar) ou null se não conseguiu.
    public static string Fechar(string nome)
    {
        if (string.IsNullOrEmpty(nome) || nome.Equals("Ilhota", StringComparison.OrdinalIgnoreCase) || nome.Equals("explorer", StringComparison.OrdinalIgnoreCase)) return null;
        string caminho = null; bool algum = false;
        // nunca derruba o navegador interno da própria Ilhota junto com o dos outros programas
        var nossos = nome.Equals(WebView, StringComparison.OrdinalIgnoreCase) ? Nossos() : new HashSet<uint>();
        Process[] DosOutros() => Process.GetProcessesByName(nome).Where(p => !nossos.Contains((uint)p.Id)).ToArray();
        var lista = DosOutros();
        foreach (var p in lista) { try { caminho ??= Caminho(p.Id); if (p.MainWindowHandle != IntPtr.Zero) p.CloseMainWindow(); algum = true; } catch { } }
        if (!algum) return null;
        var limite = DateTime.Now.AddSeconds(4);
        while (DateTime.Now < limite && DosOutros().Length > 0) Thread.Sleep(200);
        foreach (var p in DosOutros()) { try { p.Kill(true); } catch (Exception e) { Dados.Log("fechar " + nome + ": " + e.Message); } finally { p.Dispose(); } }
        foreach (var p in lista) p.Dispose();
        Thread.Sleep(300);
        return DosOutros().Length == 0 ? (caminho ?? "") : null;
    }

    public static bool Reiniciar(string nome)
    {
        string caminho = Fechar(nome);
        if (string.IsNullOrEmpty(caminho)) return false;
        try { Process.Start(new ProcessStartInfo(caminho) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(caminho) }); return true; }
        catch (Exception e) { Dados.Log("reiniciar " + nome + ": " + e.Message); return false; }
    }

    public static string Caminho(int pid)
    {
        IntPtr h = OpenProcess(0x1000, false, pid); // consulta limitada
        if (h == IntPtr.Zero) return "";
        try { var sb = new StringBuilder(1024); int n = sb.Capacity; return QueryFullProcessImageName(h, 0, sb, ref n) ? sb.ToString() : ""; }
        catch { return ""; }
        finally { CloseHandle(h); }
    }

    // Nome bonito ("Google Chrome" em vez de "chrome")
    public static string Descricao(string caminho)
    {
        try { string d = (FileVersionInfo.GetVersionInfo(caminho).FileDescription ?? "").Trim(); return d.Length is > 0 and < 40 ? d : ""; }
        catch { return ""; }
    }
}
