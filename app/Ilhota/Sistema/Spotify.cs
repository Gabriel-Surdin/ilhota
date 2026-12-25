// Spotify pela API oficial (Web API). Login pelo navegador (OAuth com PKCE: sem senha nem segredo guardados aqui).
// A chave de acesso fica em %APPDATA%\Ilhota\spotify.dat, protegida pelo Windows (só o seu usuário consegue ler).
// O som sai pelo app do Spotify do PC; a Ilhota só manda os comandos.
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Ilhota.Sistema;

static class Spotify
{
    const string ClientId = "d1bf157b194c4246811fba0bf1934deb";
    const int Porta = 43219;
    static readonly string Redirect = $"http://127.0.0.1:{Porta}/spotify";
    const string Escopos = "user-read-playback-state user-modify-playback-state user-read-currently-playing playlist-read-private playlist-read-collaborative user-library-read playlist-modify-private playlist-modify-public";

    static string Arquivo => Path.Combine(Dados.Pasta, "spotify.dat");
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(20) };
    static readonly SemaphoreSlim travaToken = new(1, 1);
    static string acesso, renovar, usuario;
    static DateTime venceEm = DateTime.MinValue;
    static bool conectando;

    public static bool Conectado { get { Carregar(); return !string.IsNullOrEmpty(renovar); } }

    // ---------------------------------------------------------------- login
    public static async Task<bool> Conectar()
    {
        if (conectando) return false;
        conectando = true;
        TcpListener ouvinte = null;
        try
        {
            string verificador = B64(RandomNumberGenerator.GetBytes(48));
            string desafio = B64(SHA256.HashData(Encoding.ASCII.GetBytes(verificador)));
            string estado = B64(RandomNumberGenerator.GetBytes(16));
            ouvinte = new TcpListener(IPAddress.Loopback, Porta);
            ouvinte.Start();
            string url = "https://accounts.spotify.com/authorize?response_type=code&client_id=" + ClientId +
                "&scope=" + Uri.EscapeDataString(Escopos) + "&redirect_uri=" + Uri.EscapeDataString(Redirect) +
                "&code_challenge_method=S256&code_challenge=" + desafio + "&state=" + estado;
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

            using var limite = new CancellationTokenSource(TimeSpan.FromMinutes(4));
            string codigo = null;
            while (codigo == null)
            {
                using var cliente = await ouvinte.AcceptTcpClientAsync(limite.Token);
                using var fluxo = cliente.GetStream();
                var buf = new byte[8192]; int n = await fluxo.ReadAsync(buf, limite.Token);
                string linha = Encoding.ASCII.GetString(buf, 0, n).Split('\n')[0];
                var partes = linha.Split(' ');
                if (partes.Length < 2 || !partes[1].StartsWith("/spotify")) { await Responder(fluxo, 404, ""); continue; }
                var q = System.Web.HttpUtility.ParseQueryString(new Uri("http://x" + partes[1]).Query);
                bool ok = q["state"] == estado && !string.IsNullOrEmpty(q["code"]);
                await Responder(fluxo, 200, ok ? "Pronto! O Spotify está ligado à Ilhota. Pode fechar esta aba." : "Não deu certo. Volte para a Ilhota e tente de novo.");
                if (!ok) return false;
                codigo = q["code"];
            }

            var resp = await http.PostAsync("https://accounts.spotify.com/api/token", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code", ["code"] = codigo, ["redirect_uri"] = Redirect,
                ["client_id"] = ClientId, ["code_verifier"] = verificador,
            }));
            if (!resp.IsSuccessStatusCode) { Dados.Log("spotify (token): " + (int)resp.StatusCode + " " + await resp.Content.ReadAsStringAsync()); return false; }
            GuardarToken(JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement);
            Dados.Log("spotify conectado");
            return true;
        }
        catch (Exception e) { Dados.Log("spotify (conectar): " + e.Message); return false; }
        finally { try { ouvinte?.Stop(); } catch { } conectando = false; }
    }

    static async Task Responder(NetworkStream f, int codigo, string texto)
    {
        string html = "<!doctype html><meta charset=utf-8><title>Ilhota</title><body style=\"margin:0;height:100vh;display:flex;align-items:center;justify-content:center;background:#000;color:#fff;font:600 20px system-ui\">" + WebUtility.HtmlEncode(texto) + "</body>";
        var b = Encoding.UTF8.GetBytes(html);
        var cab = Encoding.ASCII.GetBytes($"HTTP/1.1 {codigo} OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {b.Length}\r\nConnection: close\r\n\r\n");
        await f.WriteAsync(cab); await f.WriteAsync(b);
    }

    public static void Desconectar()
    {
        acesso = renovar = usuario = null; venceEm = DateTime.MinValue;
        try { File.Delete(Arquivo); } catch { }
    }

    static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    static void GuardarToken(JsonElement j)
    {
        acesso = j.GetProperty("access_token").GetString();
        if (j.TryGetProperty("refresh_token", out var r) && r.ValueKind == JsonValueKind.String) renovar = r.GetString();
        venceEm = DateTime.UtcNow.AddSeconds(j.GetProperty("expires_in").GetInt32() - 60);
        try { File.WriteAllBytes(Arquivo, ProtectedData.Protect(Encoding.UTF8.GetBytes(renovar ?? ""), null, DataProtectionScope.CurrentUser)); }
        catch (Exception e) { Dados.Log("spotify (guardar): " + e.Message); }
    }

    static void Carregar()
    {
        if (renovar != null || !File.Exists(Arquivo)) return;
        try { renovar = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(Arquivo), null, DataProtectionScope.CurrentUser)); }
        catch { renovar = null; }
    }

    static async Task<string> Token()
    {
        await travaToken.WaitAsync();
        try { return await TokenSemTrava(); }
        finally { travaToken.Release(); }
    }

    static async Task<string> TokenSemTrava()
    {
        Carregar();
        if (string.IsNullOrEmpty(renovar)) return null;
        if (acesso != null && DateTime.UtcNow < venceEm) return acesso;
        var resp = await http.PostAsync("https://accounts.spotify.com/api/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token", ["refresh_token"] = renovar, ["client_id"] = ClientId,
        }));
        if (!resp.IsSuccessStatusCode)
        {
            Dados.Log("spotify (renovar): " + (int)resp.StatusCode);
            if (resp.StatusCode == HttpStatusCode.BadRequest) Desconectar(); // acesso revogado: pede login de novo
            return null;
        }
        GuardarToken(JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement);
        return acesso;
    }

    // ---------------------------------------------------------------- chamadas da API
    static async Task<(int codigo, JsonElement? json)> Api(HttpMethod metodo, string caminho, object corpo = null)
    {
        {
            for (int tentativa = 0; tentativa < 2; tentativa++)
            {
                string t = await Token(); if (t == null) return (401, null);
                var req = new HttpRequestMessage(metodo, "https://api.spotify.com/v1" + caminho);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", t);
                if (corpo != null) req.Content = new StringContent(JsonSerializer.Serialize(corpo), Encoding.UTF8, "application/json");
                else if (metodo != HttpMethod.Get) req.Content = new StringContent("");
                using var resp = await http.SendAsync(req);
                if (resp.StatusCode == HttpStatusCode.Unauthorized && tentativa == 0) { acesso = null; continue; }
                string txt = await resp.Content.ReadAsStringAsync();
                JsonElement? j = null;
                if (!string.IsNullOrWhiteSpace(txt)) { try { j = JsonDocument.Parse(txt).RootElement; } catch { } }
                return ((int)resp.StatusCode, j);
            }
            return (401, null);
        }
    }

    static string Img(JsonElement o)
    {
        if (o.TryGetProperty("images", out var im) && im.ValueKind == JsonValueKind.Array && im.GetArrayLength() > 0)
        {
            // a menor que tiver pelo menos 160 px
            string melhor = im[0].GetProperty("url").GetString();
            foreach (var i in im.EnumerateArray())
                if (i.TryGetProperty("width", out var w) && w.ValueKind == JsonValueKind.Number && w.GetInt32() >= 160) melhor = i.GetProperty("url").GetString();
            return melhor;
        }
        return "";
    }

    static string Artistas(JsonElement t) =>
        t.TryGetProperty("artists", out var a) ? string.Join(", ", a.EnumerateArray().Select(x => x.GetProperty("name").GetString())) : "";

    public static async Task<Dictionary<string, object>> Estado()
    {
        var (c, j) = await Api(HttpMethod.Get, "/me/player");
        var d = new Dictionary<string, object> { ["conectado"] = Conectado };
        if (c != 200 || j == null || !j.Value.TryGetProperty("item", out var item) || item.ValueKind != JsonValueKind.Object) { d["tem"] = false; return d; }
        d["tem"] = true;
        d["tocando"] = j.Value.GetProperty("is_playing").GetBoolean();
        d["titulo"] = item.GetProperty("name").GetString();
        d["artista"] = Artistas(item);
        d["album"] = item.TryGetProperty("album", out var al) ? al.GetProperty("name").GetString() : "";
        d["capa"] = item.TryGetProperty("album", out var al2) ? Img(al2) : "";
        d["pos"] = j.Value.TryGetProperty("progress_ms", out var p) && p.ValueKind == JsonValueKind.Number ? p.GetInt32() / 1000 : 0;
        d["dur"] = item.GetProperty("duration_ms").GetInt32() / 1000;
        if (j.Value.TryGetProperty("device", out var dev)) d["aparelho"] = dev.GetProperty("name").GetString();
        d["uri"] = item.TryGetProperty("uri", out var iu) ? iu.GetString() : "";
        return d;
    }

    public static async Task<List<Dictionary<string, object>>> Playlists()
    {
        var l = new List<Dictionary<string, object>>();
        if (usuario == null) { var (_, me) = await Api(HttpMethod.Get, "/me"); if (me != null && me.Value.TryGetProperty("id", out var id)) usuario = id.GetString(); }
        var (_, curtidas) = await Api(HttpMethod.Get, "/me/tracks?limit=1");
        int nCurtidas = curtidas != null && curtidas.Value.TryGetProperty("total", out var tt) ? tt.GetInt32() : 0;
        if (usuario != null) l.Add(new() { ["nome"] = "Músicas curtidas", ["uri"] = $"spotify:user:{usuario}:collection", ["capa"] = "", ["total"] = nCurtidas, ["curtidas"] = true });
        var (c, j) = await Api(HttpMethod.Get, "/me/playlists?limit=40");
        if (c == 200 && j != null)
            foreach (var p in j.Value.GetProperty("items").EnumerateArray())
            {
                if (p.ValueKind != JsonValueKind.Object) continue;
                int total = p.TryGetProperty("tracks", out var tr) && tr.TryGetProperty("total", out var n) ? n.GetInt32() : 0;
                l.Add(new() { ["nome"] = p.GetProperty("name").GetString(), ["uri"] = p.GetProperty("uri").GetString(), ["capa"] = Img(p), ["total"] = total });
            }
        return l;
    }

    public static async Task<List<Dictionary<string, object>>> Buscar(string texto)
    {
        var l = new List<Dictionary<string, object>>();
        var (c, j) = await Api(HttpMethod.Get, "/search?type=track,playlist,artist&limit=6&q=" + Uri.EscapeDataString(texto));
        if (c != 200 || j == null) return l;
        if (j.Value.TryGetProperty("tracks", out var ts))
            foreach (var t in ts.GetProperty("items").EnumerateArray())
                if (t.ValueKind == JsonValueKind.Object)
                    l.Add(new() { ["tipo"] = "musica", ["nome"] = t.GetProperty("name").GetString(), ["sub"] = Artistas(t), ["uri"] = t.GetProperty("uri").GetString(), ["capa"] = t.TryGetProperty("album", out var al) ? Img(al) : "" });
        if (j.Value.TryGetProperty("artists", out var ar))
            foreach (var a in ar.GetProperty("items").EnumerateArray().Take(3))
                if (a.ValueKind == JsonValueKind.Object)
                    l.Add(new() { ["tipo"] = "artista", ["nome"] = a.GetProperty("name").GetString(), ["sub"] = "Artista", ["uri"] = a.GetProperty("uri").GetString(), ["capa"] = Img(a) });
        if (j.Value.TryGetProperty("playlists", out var ps))
            foreach (var p in ps.GetProperty("items").EnumerateArray().Take(4))
                if (p.ValueKind == JsonValueKind.Object)
                    l.Add(new() { ["tipo"] = "playlist", ["nome"] = p.GetProperty("name").GetString(), ["sub"] = "Playlist", ["uri"] = p.GetProperty("uri").GetString(), ["capa"] = Img(p) });
        return l;
    }

    // Toca uma música (spotify:track:...) ou uma lista/artista/álbum. Se nenhum aparelho estiver ativo, abre o Spotify do PC.
    public static async Task<bool> Tocar(string uri)
    {
        object corpo = uri.StartsWith("spotify:track:") ? new { uris = new[] { uri } } : new { context_uri = uri };
        var (c, _) = await Api(HttpMethod.Put, "/me/player/play", corpo);
        if (c is 200 or 202 or 204) return true;
        if (c == 404)
        {
            string id = await AparelhoDoPc();
            if (id == null) return false;
            (c, _) = await Api(HttpMethod.Put, "/me/player/play?device_id=" + Uri.EscapeDataString(id), corpo);
            return c is 200 or 202 or 204;
        }
        Dados.Log("spotify (tocar): " + c);
        return false;
    }

    static async Task<string> AparelhoDoPc()
    {
        for (int i = 0; i < 8; i++)
        {
            var (c, j) = await Api(HttpMethod.Get, "/me/player/devices");
            if (c == 200 && j != null)
            {
                string qualquer = null;
                foreach (var d in j.Value.GetProperty("devices").EnumerateArray())
                {
                    string id = d.GetProperty("id").GetString();
                    if (d.GetProperty("type").GetString() == "Computer" && d.GetProperty("name").GetString() == Environment.MachineName) return id;
                    qualquer ??= id;
                }
                if (qualquer != null) return qualquer;
            }
            if (i == 0) AbrirSpotifyEscondido();
            await Task.Delay(1500);
        }
        return null;
    }

    // Abre o app do Spotify sem tirar a Ilhota da frente: abre, espera a janela dele aparecer e minimiza.
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    static void AbrirSpotifyEscondido()
    {
        Janela.IgnorarFocoAte = DateTime.Now.AddSeconds(10);
        try
        {
            string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Spotify", "Spotify.exe");
            if (File.Exists(exe)) Process.Start(new ProcessStartInfo(exe, "--minimized") { UseShellExecute = false });
            else Process.Start(new ProcessStartInfo("spotify:") { UseShellExecute = true });
        }
        catch (Exception e) { Dados.Log("spotify (abrir app): " + e.Message); return; }
        _ = Task.Run(async () =>
        {
            for (int i = 0; i < 40; i++) // até 10 s
            {
                await Task.Delay(250);
                foreach (var p in Process.GetProcessesByName("Spotify"))
                {
                    using (p)
                    {
                        var h = p.MainWindowHandle;
                        if (h != IntPtr.Zero && !IsIconic(h)) { ShowWindow(h, 7); return; } // SW_SHOWMINNOACTIVE
                    }
                }
            }
        });
    }

    // Próximas músicas da fila
    public static async Task<List<Dictionary<string, object>>> Fila()
    {
        var l = new List<Dictionary<string, object>>();
        var (c, j) = await Api(HttpMethod.Get, "/me/player/queue");
        if (c != 200 || j == null || !j.Value.TryGetProperty("queue", out var q)) return l;
        foreach (var t in q.EnumerateArray().Take(20))
        {
            if (t.ValueKind != JsonValueKind.Object || !t.TryGetProperty("uri", out var u)) continue;
            l.Add(new() { ["nome"] = t.GetProperty("name").GetString(), ["sub"] = Artistas(t), ["uri"] = u.GetString(), ["capa"] = t.TryGetProperty("album", out var al) ? Img(al) : "" });
        }
        return l;
    }

    // Letra pelo LRCLIB (lrclib.net: grátis, sem cadastro), com o tempo de cada linha quando tem; senão, a do próprio
    // YouTube Music (doSite). Quem compara os títulos é o LetraBusca.
    static readonly Dictionary<string, (Dictionary<string, object> R, DateTime Em)> letras = new();
    public static async Task<Dictionary<string, object>> Letra(string titulo, string artista, string album, int dur, Func<Task<string>> doSite = null)
    {
        string chave = titulo + "|" + artista, guarda = chave + "|" + dur / 8;
        // "não achei" vale por 5 minutos; letra achada, até fechar
        lock (letras) if (letras.TryGetValue(guarda, out var ja) && (ja.R.ContainsKey("fonte") || DateTime.UtcNow - ja.Em < TimeSpan.FromMinutes(5))) return ja.R;
        var r = new Dictionary<string, object> { ["chave"] = chave, ["linhas"] = new List<object>(), ["texto"] = "" };
        try
        {
            var achado = await LetraBusca.Achar(titulo, artista, dur, async c => (await Lrclib(c)).json, doSite);
            Dados.Log("letra: " + artista + " - " + titulo + " (" + dur + " s): " + (achado == null ? "não achei" : achado.Nome + (achado.Sincronizada != "" ? ", com tempo" : ", só o texto")));
            if (achado != null)
            {
                r["fonte"] = achado.Nome; r["texto"] = achado.Texto;
                var linhas = (List<object>)r["linhas"];
                foreach (var linha in achado.Sincronizada.Split('\n'))
                {
                    var m = System.Text.RegularExpressions.Regex.Match(linha.TrimEnd('\r'), @"^\[(\d+):(\d+(?:\.\d+)?)\](.*)$");
                    if (!m.Success) continue;
                    double t = int.Parse(m.Groups[1].Value) * 60 + double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                    linhas.Add(new Dictionary<string, object> { ["t"] = Math.Round(t * achado.Fator, 2), ["texto"] = m.Groups[3].Value.Trim() });
                }
            }
            await Traduzir(r);
            lock (letras) letras[guarda] = (r, DateTime.UtcNow);
        }
        catch (Exception e) { r["erro"] = true; Dados.Log("letra: " + e.Message); } // erro de rede: não guarda, tenta de novo depois
        return r;
    }

    // Tradução para português (o mesmo tradutor que o Google usa no navegador; não é um serviço oficial com contrato,
    // então pode parar de funcionar um dia — aí a letra só aparece sem tradução).
    static async Task Traduzir(Dictionary<string, object> r)
    {
        try
        {
            var linhas = ((List<object>)r["linhas"]).Select(x => (string)((Dictionary<string, object>)x)["texto"]).ToList();
            bool sinc = linhas.Count > 0;
            if (!sinc) linhas = ((string)r["texto"]).Split('\n').ToList();
            if (linhas.Count == 0 || linhas.All(string.IsNullOrWhiteSpace)) return;
            string texto = string.Join("\n", linhas.Select(l => string.IsNullOrWhiteSpace(l) ? "♪" : l));
            var resp = await http.PostAsync("https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=pt&dt=t",
                new FormUrlEncodedContent(new Dictionary<string, string> { ["q"] = texto }));
            if (!resp.IsSuccessStatusCode) return;
            var j = JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement;
            string idioma = j.GetArrayLength() > 2 && j[2].ValueKind == JsonValueKind.String ? j[2].GetString() : "";
            r["idioma"] = idioma;
            if (idioma.StartsWith("pt")) return;
            var sb = new StringBuilder();
            foreach (var seg in j[0].EnumerateArray()) if (seg[0].ValueKind == JsonValueKind.String) sb.Append(seg[0].GetString());
            var trad = sb.ToString().Split('\n').Select(x => x.Trim() == "♪" ? "" : x.Trim()).ToList();
            if (trad.Count == linhas.Count) r["traducao"] = trad; // só usa se casou linha por linha
        }
        catch (Exception e) { Dados.Log("tradução: " + e.Message); }
    }

    static async Task<(bool ok, JsonElement? json)> Lrclib(string caminho)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, "https://lrclib.net" + caminho);
        req.Headers.UserAgent.ParseAdd("Ilhota/1.0 (github.com/Gabriel-Surdin/ilhota)");
        using var resp = await http.SendAsync(req);
        if (resp.StatusCode == HttpStatusCode.NotFound) return (true, null);
        if (!resp.IsSuccessStatusCode) throw new Exception("lrclib " + (int)resp.StatusCode);
        return (true, JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement);
    }

    // Tocar/pausar/avançar/voltar: pelos controles de mídia do Windows quando o app do Spotify está aberto (resposta na hora);
    // senão, pela API. "Voltar" com mais de 3 s de música volta ao começo dela, como nos players de verdade.
    public static async Task Comando(string c, bool tocando, double pos)
    {
        if (c == "anterior" && pos > 3)
        {
            if (!await Midia.ComandoNoApp("Spotify", "inicio")) await Api(HttpMethod.Put, "/me/player/seek?position_ms=0");
            return;
        }
        if (await Midia.ComandoNoApp("Spotify", c)) return;
        if (c == "tocar") await Api(HttpMethod.Put, tocando ? "/me/player/pause" : "/me/player/play");
        else if (c == "proxima") await Api(HttpMethod.Post, "/me/player/next");
        else if (c == "anterior") await Api(HttpMethod.Post, "/me/player/previous");
    }

    // Vai direto para uma música da fila. Se ela é da playlist/álbum que está tocando, toca a partir dela
    // (a fila continua igual). Senão, pula até ela com o som zerado, para não tocar pedacinhos das do meio.
    public static async Task IrParaDaFila(string uri, int n)
    {
        var (c, j) = await Api(HttpMethod.Get, "/me/player");
        string contexto = null; int volume = -1;
        if (c == 200 && j != null)
        {
            if (j.Value.TryGetProperty("context", out var ctx) && ctx.ValueKind == JsonValueKind.Object && ctx.TryGetProperty("uri", out var cu)) contexto = cu.GetString();
            if (j.Value.TryGetProperty("device", out var dev) && dev.TryGetProperty("volume_percent", out var vp) && vp.ValueKind == JsonValueKind.Number) volume = vp.GetInt32();
        }
        if (contexto != null && uri != null && !contexto.Contains(":artist:"))
        {
            var (c2, _) = await Api(HttpMethod.Put, "/me/player/play", new { context_uri = contexto, offset = new { uri } });
            if (c2 is 200 or 202 or 204) return;
        }
        if (volume > 0) await Api(HttpMethod.Put, "/me/player/volume?volume_percent=0");
        for (int i = 0; i < Math.Clamp(n, 1, 30); i++) { await Api(HttpMethod.Post, "/me/player/next"); await Task.Delay(120); }
        if (volume > 0) { await Task.Delay(250); await Api(HttpMethod.Put, "/me/player/volume?volume_percent=" + volume); }
    }
}
