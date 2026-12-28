// O que a Ilhota faz sozinha pelo PC, só se a pessoa ligar: limpar na hora marcada e liberar memória quando enche.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Ilhota.Sistema;

static class Cuidados
{
    [StructLayout(LayoutKind.Sequential)] struct MEM { public uint tam, uso; public ulong total, livre, a, b, c, d, e; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);
    [DllImport("kernel32.dll")] static extern bool K32EmptyWorkingSet(IntPtr h);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool h, int id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref ENTRADA i);
    [StructLayout(LayoutKind.Sequential)] struct ENTRADA { public uint tam, quando; }
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    static MEM Ler() { var m = new MEM { tam = (uint)Marshal.SizeOf<MEM>() }; GlobalMemoryStatusEx(ref m); return m; }

    static int ramAuto, cheias; static string quando = ""; static Dictionary<string, bool> marcas = new();
    static double menor = double.MaxValue, maior, soma; static long vezes, ultimaRam; static int trabalhando; static double soltou; static DateTime soltouQuando;

    public static void Config(JsonElement c)
    {
        ramAuto = c.TryGetProperty("ramAuto", out var r) && r.ValueKind == JsonValueKind.Number && r.TryGetInt32(out int n) && n is >= 50 and <= 95 ? n : 0;
        quando = c.TryGetProperty("limpezaAuto", out var q) && q.ValueKind == JsonValueKind.String ? q.GetString() : "";
        var m = new Dictionary<string, bool>(); if (c.TryGetProperty("limpezaItens", out var i) && i.ValueKind == JsonValueKind.Object) foreach (var x in i.EnumerateObject()) if (x.Value.ValueKind is JsonValueKind.True or JsonValueKind.False) m[x.Name] = x.Value.GetBoolean();
        marcas = m;
    }

    // a cada 5 segundos, na linha da interface: só lê um número
    public static void Tique(bool telaCheia, Action<string> todas, Func<Task> limparNavegador)
    {
        var m = Ler(); if (m.total == 0) return; double usada = (m.total - m.livre) / 1073741824.0; menor = Math.Min(menor, usada); maior = Math.Max(maior, usada); soma += usada; vezes++;
        cheias = ramAuto > 0 && m.uso >= ramAuto ? cheias + 1 : 0;
        if (cheias >= 3 && !telaCheia && (ultimaRam == 0 || Environment.TickCount64 - ultimaRam > 15 * 60000)) { cheias = 0; Task.Run(() => Liberar("sozinha")); }
        if (vezes % 60 == 12 && quando != "" && !telaCheia && Parado() > 3 * 60000 && Venceu()) Task.Run(() => LimparSozinha(todas, limparNavegador));
    }
    public static object Ram() => vezes == 0 ? null : new { menor = Math.Round(menor, 1), maior = Math.Round(maior, 1), media = Math.Round(soma / vezes, 1), soltou = soltouQuando == default ? (double?)null : Math.Round(soltou), quando = soltouQuando == default ? "" : soltouQuando.ToString("HH:mm") };

    // Devolve quantos MB ficaram livres. Sem o ajudante, só alcança os programas da própria pessoa.
    public static double Liberar(string quem)
    {
        if (Interlocked.Exchange(ref trabalhando, 1) == 1) return 0;
        try
        {
            ulong antes = Ler().livre; ultimaRam = Environment.TickCount64; string r = Ajudante.Pedir("memoria", 30000);
            if (r == null)
            {
                GetWindowThreadProcessId(Nativo.GetForegroundWindow(), out uint frente);
                foreach (var p in Process.GetProcesses())
                {
                    int id = p.Id; string nome = p.ProcessName; p.Dispose(); if (id < 8 || id == frente || nome is "dwm" or "audiodg") continue;
                    var h = OpenProcess(0x1100, false, id); if (h == IntPtr.Zero) continue; K32EmptyWorkingSet(h); CloseHandle(h);
                }
                Thread.Sleep(400);
            }
            double mb = Math.Max(0, ((double)Ler().livre - antes) / 1048576); soltou = mb; soltouQuando = DateTime.Now; menor = Math.Min(menor, (Ler().total - Ler().livre) / 1073741824.0);
            Dados.Log($"memória: liberei {mb:0} MB ({quem}{(r == null ? "" : ", com o ajudante")})"); return mb;
        }
        catch (Exception e) { Dados.Log("memória: " + e.Message); return 0; }
        finally { Volatile.Write(ref trabalhando, 0); }
    }

    static long Parado() { var i = new ENTRADA { tam = 8 }; return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.quando) : 0; }
    static string Marca => Path.Combine(Dados.PastaLocal, "limpeza-ultima.txt");
    public static bool Venceu(DateTime? ultima, DateTime agora, string q) => ultima == null || agora - ultima >= TimeSpan.FromDays(q switch { "dia" => 1, "mes" => 30, _ => 7 }) || ultima > agora.AddDays(1);
    // quando será a próxima, para a tela; ligar agora começa a contar de agora
    public static long Proxima(string q)
    {
        if (!File.Exists(Marca)) File.WriteAllText(Marca, DateTime.UtcNow.ToString("o"));
        return new DateTimeOffset(File.GetLastWriteTimeUtc(Marca).AddDays(q == "mes" ? 30 : q == "dia" ? 1 : 7)).ToUnixTimeMilliseconds();
    }
    static bool Venceu()
    {
        try
        {
            // ligou agora: a primeira vez conta a partir de já, sem apagar nada de surpresa
            if (!File.Exists(Marca)) { File.WriteAllText(Marca, DateTime.UtcNow.ToString("o")); return false; }
            return Venceu(File.GetLastWriteTimeUtc(Marca), DateTime.UtcNow, quando);
        }
        catch { return false; }
    }
    static async Task LimparSozinha(Action<string> todas, Func<Task> limparNavegador)
    {
        try { File.WriteAllText(Marca, DateTime.UtcNow.ToString("o")); } catch { return; }
        double mb = await Limpeza.LimparMarcados(marcas, limparNavegador); Dados.Log($"limpeza na hora marcada: {mb:0} MB");
        if (mb >= 50) todas("window.ilhota && ilhota.limpeza('sozinha'," + JsonSerializer.Serialize(new { mb = Math.Round(mb) }) + ")");
    }

    // Sensor de Armazenamento: a faxina do próprio Windows (a mesma chave de Configurações > Sistema > Armazenamento)
    const string SENSOR = @"Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy";
    public static bool Sensor { get { try { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(SENSOR); return k?.GetValue("01") is 1; } catch { return false; } } }
    public static void MudarSensor(bool on)
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(SENSOR); k.SetValue("01", on ? 1 : 0, Microsoft.Win32.RegistryValueKind.DWord);
        if (on && k.GetValue("04") == null) k.SetValue("04", 1, Microsoft.Win32.RegistryValueKind.DWord); // os temporários; Lixeira e Downloads ficam como a pessoa deixou no Windows
    }
}
