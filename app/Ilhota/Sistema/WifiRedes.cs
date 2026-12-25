// Wi-Fi: as redes por perto, qual está conectada, conectar (redes já salvas ou abertas) e desconectar.
// Rede nova com senha: a senha é digitada no painel de Wi-Fi do Windows (a ilha só abre ele).
// Blindado com o que aprendemos no Bluetooth: tudo com tempo limite (consultas do Windows podem travar),
// sempre diz o resultado (nunca fica "Conectando…" para sempre) e explica quando a lista vem vazia.
using Windows.Devices.WiFi;
using Windows.Networking.Connectivity;

namespace Ilhota.Sistema;

static class WifiRedes
{
    static WiFiAdapter adaptador;
    static string motivoAdaptador = "";
    static List<WiFiAvailableNetwork> ultimas = new();

    // o PC tem placa de Wi-Fi? (rápido, sem perguntar ao Windows Runtime)
    public static bool TemPlaca()
    {
        try
        {
            return System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
                .Any(n => n.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211);
        }
        catch { return false; }
    }

    static async Task<WiFiAdapter> Adaptador()
    {
        if (adaptador != null) return adaptador;
        var acesso = await WiFiAdapter.RequestAccessAsync();
        if (acesso != WiFiAccessStatus.Allowed) { motivoAdaptador = "acesso"; Dados.Log("wi-fi: acesso " + acesso); return null; }
        var l = await WiFiAdapter.FindAllAdaptersAsync();
        adaptador = l.FirstOrDefault();
        motivoAdaptador = adaptador == null ? "semWifi" : "";
        return adaptador;
    }

    static async Task<T> ComLimite<T>(Task<T> t, int ms, T seNao)
    {
        return await Task.WhenAny(t, Task.Delay(ms)) == t ? await t : seNao;
    }

    public static async Task<Dictionary<string, object>> Lista()
    {
        var t0 = Environment.TickCount64;
        var r = await ComLimite(ListaSemLimite(), 10000, null);
        if (r == null) { Dados.Log("wi-fi: a lista do Windows não respondeu em 10 s"); return new() { ["ok"] = false, ["motivo"] = "travou", ["redes"] = new List<object>() }; }
        Dados.Log($"wi-fi: lista em {Environment.TickCount64 - t0} ms ({((List<object>)r["redes"]).Count} redes{(r.TryGetValue("motivo", out var m) ? ", " + m : "")})");
        return r;
    }

    static async Task<Dictionary<string, object>> ListaSemLimite()
    {
        var r = new Dictionary<string, object> { ["ok"] = false, ["redes"] = new List<object>() };
        try
        {
            var a = await Adaptador();
            if (a == null) { r["motivo"] = motivoAdaptador == "" ? "semWifi" : motivoAdaptador; return r; }
            string conectada = await Conectada(a);
            var salvas = new HashSet<string>(NetworkInformation.GetConnectionProfiles().Where(p => p.IsWlanConnectionProfile).Select(p => p.ProfileName));
            try { await a.ScanAsync(); } catch (Exception e) { Dados.Log("wi-fi (procurar): " + e.Message); }
            ultimas = a.NetworkReport.AvailableNetworks.Where(n => !string.IsNullOrWhiteSpace(n.Ssid))
                .GroupBy(n => n.Ssid).Select(g => g.OrderByDescending(n => n.SignalBars).First()).ToList();
            var redes = ultimas.Select(n => new Dictionary<string, object>
            {
                ["id"] = n.Ssid, ["nome"] = n.Ssid, ["sinal"] = (int)n.SignalBars, ["conectada"] = n.Ssid == conectada,
                ["senha"] = !Aberta(n), ["salva"] = salvas.Contains(n.Ssid),
            }).OrderByDescending(d => (bool)d["conectada"]).ThenByDescending(d => (bool)d["salva"]).ThenByDescending(d => (int)d["sinal"]).ToList();
            r["redes"] = redes.Cast<object>().ToList();
            r["ok"] = true;
            // Windows 11 só mostra as redes se a Localização estiver ligada: lista vazia quase sempre é isso
            if (redes.Count == 0) r["motivo"] = "vazia";
        }
        catch (Exception e) { Dados.Log("wi-fi (lista): " + e.Message); r["motivo"] = "erro"; }
        return r;
    }

    static async Task<string> Conectada(WiFiAdapter a)
    {
        try { var p = await ComLimite(a.NetworkAdapter.GetConnectedProfileAsync().AsTask(), 3000, null); return p?.WlanConnectionProfileDetails?.GetConnectedSsid() ?? ""; }
        catch { return ""; }
    }

    static bool Aberta(WiFiAvailableNetwork n) => n.SecuritySettings.NetworkAuthenticationType is NetworkAuthenticationType.Open80211 or NetworkAuthenticationType.None;

    // "ok" | "senha" (rede nova com senha: a tela abre o painel do Windows) | "falhou"
    public static async Task<string> Conectar(string ssid, bool conectar)
    {
        var r = await ComLimite(ConectarSemLimite(ssid, conectar), 20000, "falhou");
        Dados.Log($"wi-fi: {(conectar ? "conectar" : "desconectar")} {ssid}: {r}");
        return r;
    }

    static async Task<string> ConectarSemLimite(string ssid, bool conectar)
    {
        try
        {
            var a = await Adaptador(); if (a == null) return "falhou";
            if (!conectar) { a.Disconnect(); return "ok"; }
            var n = ultimas.FirstOrDefault(x => x.Ssid == ssid);
            if (n == null) return "senha"; // a lista ficou velha: deixa o Windows resolver
            bool salva = NetworkInformation.GetConnectionProfiles().Any(p => p.IsWlanConnectionProfile && p.ProfileName == ssid);
            if (!salva && !Aberta(n)) return "senha";
            var res = await a.ConnectAsync(n, WiFiReconnectionKind.Automatic);
            if (res.ConnectionStatus == WiFiConnectionStatus.Success) return "ok";
            Dados.Log("wi-fi: o Windows respondeu " + res.ConnectionStatus);
            return res.ConnectionStatus == WiFiConnectionStatus.InvalidCredential ? "senha" : "falhou"; // senha mudou: o Windows pede de novo
        }
        catch (Exception e) { Dados.Log("wi-fi (conectar): " + e.Message); return "falhou"; }
    }
}
