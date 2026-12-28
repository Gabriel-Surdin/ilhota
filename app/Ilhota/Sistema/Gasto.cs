// 0.22.1: anota no registro quanto cada site e parte do navegador interno está gastando do processador.
// Mede a cada minuto (a média do minuto) e escreve se passar de 15%, no máximo a cada 2 min; senão, um resumo a cada 30 min.
// Só o endereço principal do site vai para o registro (nunca a página ou a conversa).
using System.Diagnostics;
using Microsoft.Web.WebView2.Core;

namespace Ilhota.Sistema;

static class Gasto
{
    static Dictionary<int, (DateTime inicio, TimeSpan cpu)> antes = new();
    static DateTime antesEm = DateTime.MinValue, ultimaLinha = DateTime.MinValue;
    static bool ocupado; static TimeSpan euAntes;

    public static async Task Conferir(CoreWebView2Environment env)
    {
        if (ocupado) return;
        ocupado = true;
        try
        {
            var infos = await env.GetProcessExtendedInfosAsync();
            var agora = DateTime.UtcNow; double seg = (agora - antesEm).TotalSeconds;
            var novo = new Dictionary<int, (DateTime, TimeSpan)>();
            var partes = new Dictionary<string, double>();
            foreach (var x in infos)
            {
                int pid = x.ProcessInfo.ProcessId;
                try
                {
                    using var p = Process.GetProcessById(pid);
                    var t = p.TotalProcessorTime; var ini = p.StartTime;
                    novo[pid] = (ini, t);
                    // aberto dentro deste minuto: conta desde que abriu
                    var de = antes.TryGetValue(pid, out var a) && a.inicio == ini ? a.cpu : TimeSpan.Zero;
                    if (de == TimeSpan.Zero && ini.ToUniversalTime() < antesEm) continue;
                    if (seg is < 20 or > 200) continue;
                    string nome = Nome(x);
                    partes[nome] = partes.GetValueOrDefault(nome) + (t - de).TotalSeconds / seg / Environment.ProcessorCount * 100;
                }
                catch { } // o processo fechou no meio
            }
            antes = novo; antesEm = agora;
            if (partes.Count == 0) return;
            using (var eu = Process.GetCurrentProcess()) { var t = eu.TotalProcessorTime; if (euAntes != TimeSpan.Zero && seg is >= 20 and <= 200) partes["programa"] = (t - euAntes).TotalSeconds / seg / Environment.ProcessorCount * 100; euAntes = t; }
            double total = partes.Values.Sum(), min = (agora - ultimaLinha).TotalMinutes;
            if (min < 2 || (total < 15 && min < 30)) return;
            ultimaLinha = agora;
            // placa de vídeo: a mesma conta do Gerenciador de Tarefas, numa janela de 2 s
            var nossos = infos.Select(x => x.ProcessInfo.ProcessId).Append(Environment.ProcessId).ToHashSet(); Gpu.PorProcesso(); await Task.Delay(2000);
            double placa = Gpu.PorProcesso().Where(k => nossos.Contains(k.Key)).Sum(k => k.Value);
            Dados.Log("gasto: " + total.ToString("0.0") + "% do processador no último minuto, " + placa.ToString("0.0") + "% da placa de vídeo — " +
                string.Join(", ", partes.Where(k => k.Value >= 0.1).OrderByDescending(k => k.Value).Take(6).Select(k => k.Key + " " + k.Value.ToString("0.0") + "%")));
        }
        catch (Exception e) { Dados.Log("gasto: " + e.Message); }
        finally { ocupado = false; }
    }

    // PC > Uso: quem gasta memória dentro da Ilhota, em MB, do maior para o menor
    public static async Task<List<object>> Memoria(CoreWebView2Environment env)
    {
        var so = Processos.MemoriaPropria(); var l = new Dictionary<string, double>();
        foreach (var x in await env.GetProcessExtendedInfosAsync()) if (so.TryGetValue(x.ProcessInfo.ProcessId, out long b)) { string n = Nome(x); if (x.ProcessInfo.Kind != CoreWebView2ProcessKind.Renderer) n = "motor"; l[n] = l.GetValueOrDefault(n) + b / 1048576.0; }
        if (so.TryGetValue(Environment.ProcessId, out long eu)) l["motor"] = l.GetValueOrDefault("motor") + eu / 1048576.0;
        return l.OrderByDescending(k => k.Value).Select(k => (object)new { nome = k.Key, mb = Math.Round(k.Value) }).ToList();
    }

    static string Nome(CoreWebView2ProcessExtendedInfo x)
    {
        if (x.ProcessInfo.Kind != CoreWebView2ProcessKind.Renderer) return x.ProcessInfo.Kind.ToString();
        foreach (var f in x.AssociatedFrameInfos)
            if (Uri.TryCreate(f.Source, UriKind.Absolute, out var u) && u.Host != "") return u.Host;
        return "página";
    }
}
