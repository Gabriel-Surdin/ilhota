// Uso da placa de vídeo por programa: o mesmo número que o Gerenciador de Tarefas mostra (contador "GPU Engine" do Windows).
// A consulta fica aberta enquanto a aba PC está sendo vista; cada leitura compara com a anterior.
using System.Runtime.InteropServices;

namespace Ilhota.Sistema;

static class Gpu
{
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string fonte, IntPtr dado, out IntPtr consulta);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounter(IntPtr consulta, string caminho, IntPtr dado, out IntPtr contador);
    [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr consulta);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhGetFormattedCounterArray(IntPtr contador, uint formato, ref uint tamanho, out uint quantos, IntPtr itens);
    [DllImport("pdh.dll")] static extern int PdhCloseQuery(IntPtr consulta);

    [StructLayout(LayoutKind.Sequential)]
    struct ITEM { public IntPtr nome; public uint status; public uint pad; public double valor; } // PDH_FMT_COUNTERVALUE_ITEM_W com double

    const uint PDH_FMT_DOUBLE = 0x200, PDH_FMT_NOCAP100 = 0x8000, PDH_MORE_DATA = 0x800007D2;
    static IntPtr consulta, contador; static readonly object trava = new();
    static DateTime ultima = DateTime.MinValue;

    // pid → % (o maior entre os motores da placa, como o Gerenciador de Tarefas)
    public static Dictionary<int, double> PorProcesso()
    {
        var r = new Dictionary<int, double>();
        lock (trava) try
        {
            if (consulta == IntPtr.Zero || (DateTime.UtcNow - ultima).TotalSeconds > 30)
            {
                if (consulta != IntPtr.Zero) PdhCloseQuery(consulta);
                if (PdhOpenQuery(null, IntPtr.Zero, out consulta) != 0) { consulta = IntPtr.Zero; return r; }
                PdhAddEnglishCounter(consulta, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out contador);
                PdhCollectQueryData(consulta);
                Thread.Sleep(250); // primeira leitura precisa de duas amostras
            }
            ultima = DateTime.UtcNow;
            PdhCollectQueryData(consulta);
            uint tam = 0;
            int st = PdhGetFormattedCounterArray(contador, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, ref tam, out uint n, IntPtr.Zero);
            if ((uint)st != PDH_MORE_DATA || tam == 0) return r;
            IntPtr buf = Marshal.AllocHGlobal((int)tam);
            try
            {
                if (PdhGetFormattedCounterArray(contador, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, ref tam, out n, buf) != 0) return r;
                int passo = Marshal.SizeOf<ITEM>();
                var soma = new Dictionary<(int, string), double>(); // (pid, tipo de motor) → soma
                for (int i = 0; i < n; i++)
                {
                    var it = Marshal.PtrToStructure<ITEM>(buf + i * passo);
                    string nome = Marshal.PtrToStringUni(it.nome) ?? ""; // pid_1234_luid_..._phys_0_eng_0_engtype_3D
                    if (!nome.StartsWith("pid_")) continue;
                    int fim = nome.IndexOf('_', 4);
                    if (fim < 0 || !int.TryParse(nome[4..fim], out int pid)) continue;
                    int t = nome.IndexOf("engtype_", StringComparison.Ordinal);
                    string tipo = t >= 0 ? nome[(t + 8)..] : "";
                    soma[(pid, tipo)] = soma.GetValueOrDefault((pid, tipo)) + it.valor;
                }
                foreach (var kv in soma) r[kv.Key.Item1] = Math.Max(r.GetValueOrDefault(kv.Key.Item1), kv.Value);
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        catch (Exception e) { Dados.Log("gpu por app: " + e.Message); }
        return r;
    }
}
