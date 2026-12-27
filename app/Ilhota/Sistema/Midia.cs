// O que está tocando agora no PC (qualquer app: Spotify, YouTube no navegador, YouTube Music...),
// pelos controles de mídia do Windows. Usado no cartão de música do Início.
using Windows.Media.Control;
using System.Net.Http;

namespace Ilhota.Sistema;

static class Midia
{
    static GlobalSystemMediaTransportControlsSessionManager mgr;
    static string capaChave = "", capaDados = "";
    static readonly SemaphoreSlim uma = new(1, 1);
    static IReadOnlyList<MidiaDoSite> ultimosSites = Array.Empty<MidiaDoSite>();
    static DateTime ultimaLeituraSites = DateTime.MinValue;
    static string ultimoSite = "", chaveCapaSite = "", dadosCapaSite = "";
    static DateTime tentarCapaSiteAte = DateTime.MinValue;
    // Só a imagem pública de capa indicada pelo site oficial, sem cookies, credenciais ou redirecionamentos.
    static readonly HttpClient capas = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        { Timeout = TimeSpan.FromMilliseconds(1200), MaxResponseContentBufferSize = 2000000 };

    static async Task<string> CapaDoSite(MidiaDoSite site)
    {
        var chave = site.Site + "|" + site.Titulo + "|" + site.Artista + "|" + site.CapaUrl;
        if (chave != chaveCapaSite) { chaveCapaSite = chave; dadosCapaSite = ""; tentarCapaSiteAte = DateTime.MinValue; }
        if (dadosCapaSite != "" || DateTime.UtcNow < tentarCapaSiteAte) return dadosCapaSite;
        tentarCapaSiteAte = DateTime.UtcNow.AddSeconds(15);
        if (!Uri.TryCreate(site.CapaUrl, UriKind.Absolute, out var u) || u.Scheme != "https" || !u.IsDefaultPort || u.UserInfo != "") return "";
        var h = u.IdnHost;
        bool permitido = site.Site == "spotify" ? (h == "i.scdn.co" || h.EndsWith(".spotifycdn.com", StringComparison.OrdinalIgnoreCase)) :
            (h == "i.ytimg.com" || h == "i9.ytimg.com" || h == "lh3.googleusercontent.com" || h == "yt3.googleusercontent.com" || h == "yt3.ggpht.com");
        if (!permitido) return "";
        try
        {
            using var r = await capas.GetAsync(u);
            string tipo = r.Content.Headers.ContentType?.MediaType ?? "";
            if (!r.IsSuccessStatusCode || (tipo != "image/jpeg" && tipo != "image/png" && tipo != "image/webp")) return "";
            var bytes = await r.Content.ReadAsByteArrayAsync();
            if (bytes.Length > 0 && bytes.Length < 2000000) dadosCapaSite = "data:" + tipo + ";base64," + Convert.ToBase64String(bytes);
        }
        catch { }
        return dadosCapaSite;
    }

    static bool Igual(string a, string b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) &&
        string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
    static bool WebView(string app) => app.Contains("Ilhota", StringComparison.OrdinalIgnoreCase) || app.Contains("msedgewebview2", StringComparison.OrdinalIgnoreCase);

    static async Task<Dictionary<string, object>> AmostraSite(MidiaDoSite site)
    {
        ultimoSite = site.Site;
        return new()
        {
            ["tem"] = true, ["titulo"] = site.Titulo, ["artista"] = site.Artista,
            ["fonte"] = site.Site == "spotify" ? "Spotify" : "YouTube Music",
            ["siteInterno"] = site.Site, ["sessao"] = "site:" + site.Site, ["amostra"] = site.Amostra,
            ["capa"] = await CapaDoSite(site), ["icone"] = "", ["tocando"] = site.Tocando,
            ["pos"] = Math.Round(site.Duracao > 0 ? Math.Clamp(site.Posicao, 0, site.Duracao) : 0, 2), ["dur"] = (int)site.Duracao,
        };
    }

    // Qual player mostrar: o que está TOCANDO (antes pegava a "sessão atual" do Windows, que às vezes é uma aba do
    // Edge com um vídeo parado). Fica com o mesmo player enquanto ele existir, até outro começar a tocar.
    static string ultimaSessao;
    // 0.27: de qual programa é a sessão "Edge" (chave = sessão + título); vale também depois de pausar
    static string externa = ""; static readonly Dictionary<string, string> donos = new();
    static string DonoDe(string app, string titulo, bool tocando)
    {
        if (!WebView(app) && !app.Contains("Edge", StringComparison.OrdinalIgnoreCase)) return "";
        string chave = app + "|" + titulo;
        if (donos.TryGetValue(chave, out var ja)) return ja;
        if (!tocando) return "";
        var (quem, edge) = Som.SomDeNavegador();
        // o Edge de verdade também com som: só dá para ter certeza se a sessão disser que é do navegador interno
        if (quem.Count != 1 || (edge && !WebView(app))) return "";
        if (donos.Count > 50) donos.Clear();
        donos[chave] = quem[0];
        Dados.Log("mídia: a sessão " + app + " é do " + Path.GetFileNameWithoutExtension(quem[0]));
        return quem[0];
    }
    // sessão do navegador interno que não é de nenhum site da ilha: é de outro programa e pode aparecer
    static async Task<bool> DeOutro(GlobalSystemMediaTransportControlsSession x, IReadOnlyList<MidiaDoSite> internas)
    {
        try
        {
            string app = x.SourceAppUserModelId ?? ""; var p = await x.TryGetMediaPropertiesAsync();
            if (string.IsNullOrEmpty(p?.Title) || internas.Any(i => Igual(i.Titulo, p.Title))) return false;
            return app + "|" + p.Title == externa || (x.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing && DonoDe(app, p.Title, true) != "");
        }
        catch { return false; }
    }

    static async Task<GlobalSystemMediaTransportControlsSession> Sessao(IReadOnlyList<MidiaDoSite> internas = null)
    {
        mgr ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        var todas = mgr.GetSessions().ToList(); bool conferir = internas?.Count > 0;
        if (conferir) foreach (var x in todas.Where(x => WebView(x.SourceAppUserModelId ?? "")).ToList()) if (!await DeOutro(x, internas)) todas.Remove(x);
        if (todas.Count == 0) return null;
        bool Tocando(GlobalSystemMediaTransportControlsSession x) { try { return x.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; } catch { return false; } }
        var atual = mgr.GetCurrentSession();
        if (conferir && atual != null && WebView(atual.SourceAppUserModelId ?? "")) atual = null;
        var tocando = todas.Where(Tocando).ToList();
        GlobalSystemMediaTransportControlsSession escolhida;
        if (tocando.Count > 0)
            escolhida = atual != null && Tocando(atual) ? atual : tocando.FirstOrDefault(x => x.SourceAppUserModelId == ultimaSessao) ?? tocando[0];
        else
            escolhida = todas.FirstOrDefault(x => x.SourceAppUserModelId == ultimaSessao) ?? atual ?? todas[0];
        ultimaSessao = escolhida?.SourceAppUserModelId;
        return escolhida;
    }

    public static async Task<Dictionary<string, object>> Agora(IReadOnlyList<MidiaDoSite> sites = null)
    {
        await uma.WaitAsync();
        try
        {
            if (sites != null) { ultimosSites = sites; ultimaLeituraSites = DateTime.UtcNow; }
            else if ((DateTime.UtcNow - ultimaLeituraSites).TotalSeconds < 3) sites = ultimosSites; // letra/assistente
            // Prioridade para o player musical interno efetivamente ativo, mesmo quando o
            // Windows escolheu outra aba do Edge. As ilhas recebem esta única amostra.
            var internas = (sites ?? Array.Empty<MidiaDoSite>()).Where(x => x != null && !string.IsNullOrWhiteSpace(x.Titulo)).ToList();
            var ativas = internas.Where(x => x.Tocando).ToList();
            var ativa = ativas.FirstOrDefault(x => x.Site == ultimoSite) ?? ativas.FirstOrDefault();
            if (ativa != null) return await AmostraSite(ativa);
            var s = await Sessao(internas);
            var ultimaInterna = internas.FirstOrDefault(x => x.Site == ultimoSite);
            if (s == null) { var pausada = ultimaInterna ?? internas.FirstOrDefault(); return pausada != null ? await AmostraSite(pausada) : new() { ["tem"] = false }; }
            var p = await s.TryGetMediaPropertiesAsync();
            var info = s.GetPlaybackInfo();
            var tl = s.GetTimelineProperties();
            string app = s.SourceAppUserModelId ?? "";
            bool tocando = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            // Uma sessão explicitamente interna pode estar atrasada após a pausa/troca de faixa.
            // Se a metadata coincidir com um único WebView, usa o estado desse WebView, nunca a capa antiga.
            string site = SiteInterno(app, p?.Title, p?.Artist, tocando, internas);
            var interna = internas.FirstOrDefault(x => x.Site == site);
            if (interna != null) return await AmostraSite(interna);
            string dono = DonoDe(app, p?.Title ?? "", tocando);
            if (ultimaInterna != null && ((WebView(app) && dono == "") || !tocando)) return await AmostraSite(ultimaInterna);
            ultimoSite = ""; externa = app + "|" + (p?.Title ?? "");
            string chave = (s.SourceAppUserModelId ?? "") + "|" + (p?.Title ?? "") + "|" + (p?.Artist ?? "");
            if (chave != capaChave)
            {
                capaChave = chave; capaDados = "";
                try
                {
                    if (p?.Thumbnail != null)
                    {
                        using var ws = await p.Thumbnail.OpenReadAsync();
                        using var st = ws.AsStreamForRead();
                        using var ms = new MemoryStream();
                        await st.CopyToAsync(ms);
                        if (ms.Length > 0 && ms.Length < 2_000_000) capaDados = "data:" + (string.IsNullOrEmpty(ws.ContentType) ? "image/png" : ws.ContentType) + ";base64," + Convert.ToBase64String(ms.ToArray());
                    }
                }
                catch { }
            }
            string fonte = dono != "" ? (Processos.Descricao(dono) is { Length: > 0 } nd ? nd : Path.GetFileNameWithoutExtension(dono)) : app.Contains("Spotify", StringComparison.OrdinalIgnoreCase) ? "Spotify"
                : app.Contains("chrome", StringComparison.OrdinalIgnoreCase) ? "Chrome"
                : app.Contains("Edge", StringComparison.OrdinalIgnoreCase) ? "Edge"
                : app.Contains("Netflix", StringComparison.OrdinalIgnoreCase) ? "Netflix"
                : app.Contains("Ilhota", StringComparison.OrdinalIgnoreCase) || app.Contains("msedgewebview2", StringComparison.OrdinalIgnoreCase) ? "Ilhota" : "";
            // Nenhuma fonte interna compatível: esta amostra pertence ao player externo.
            // O Windows só atualiza a posição de vez em quando: calcula a de agora a partir da última atualização
            double pos = tl.Position.TotalSeconds, dur = (tl.EndTime - tl.StartTime).TotalSeconds;
            if (tocando && tl.LastUpdatedTime.Year > 2000) pos += (DateTimeOffset.Now - tl.LastUpdatedTime).TotalSeconds;
            if (dur > 0) pos = Math.Clamp(pos, 0, dur);
            return new()
            {
                ["tem"] = !string.IsNullOrEmpty(p?.Title),
                ["icone"] = capaDados != "" ? "" : dono != "" ? Som.Icone(dono) : IconeDoApp(app),
                ["titulo"] = p?.Title ?? "",
                ["artista"] = p?.Artist ?? "",
                ["fonte"] = fonte,
                ["siteInterno"] = "",
                ["sessao"] = app,
                ["amostra"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                ["capa"] = capaDados,
                ["tocando"] = tocando,
                ["pos"] = Math.Round(pos, 2),
                ["dur"] = (int)dur,
            };
        }
        catch (Exception e) { Dados.Log("mídia: " + e.Message); return new() { ["tem"] = false }; }
        finally { uma.Release(); }
    }

    // Edge pode ser também um navegador externo. Só considera interno se a metadata e o estado
    // de um único WebView da Ilhota coincidirem; um Spotify.exe/Chrome externo nunca entra aqui.
    static string SiteInterno(string app, string titulo, string artista, bool tocando, IReadOnlyList<MidiaDoSite> sites)
    {
        if (sites == null || sites.Count == 0) return null;
        bool webview = WebView(app);
        bool edge = app.Contains("Edge", StringComparison.OrdinalIgnoreCase);
        if (!webview && !edge) return null;
        var compativeis = sites.Where(x => x != null && (webview || x.Tocando == tocando) && Igual(x.Titulo, titulo) &&
            (Igual(x.Artista, artista) || (webview && (string.IsNullOrWhiteSpace(x.Artista) || string.IsNullOrWhiteSpace(artista))))).ToList();
        if (compativeis.Count == 1) return compativeis[0].Site;
        // Se o ID da sessão é explicitamente WebView2/Ilhota, só um site com áudio ativo também basta.
        if (webview && tocando && compativeis.Count == 0)
        {
            var ativos = sites.Where(x => x != null && x.Tocando).ToList();
            if (ativos.Count == 1) return ativos[0].Site;
        }
        return null;
    }

    // Sem capa (Netflix, alguns sites): mostra o ícone do app que está tocando
    static readonly Dictionary<string, string> icones = new();
    static string IconeDoApp(string aumid)
    {
        if (string.IsNullOrEmpty(aumid)) return "";
        if (icones.TryGetValue(aumid, out var r)) return r;
        r = "";
        try
        {
            string nome = Path.GetFileNameWithoutExtension(aumid.Split('!')[0]);
            if (aumid.Contains('_') && aumid.Contains('!')) nome = aumid.Split('_')[0].Split('.').Last(); // app da Microsoft Store (ex.: Netflix)
            foreach (var p in System.Diagnostics.Process.GetProcessesByName(nome))
            {
                using (p) { string c = Processos.Caminho(p.Id); if (c != "") { r = Som.Icone(c); break; } }
            }
        }
        catch { }
        icones[aumid] = r;
        return r;
    }

    // Manda o comando para a sessão de mídia de um app específico (ex.: "Spotify"). Devolve false se o app não está tocando nada.
    public static async Task<bool> ComandoNoApp(string app, string c)
    {
        try
        {
            mgr ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var s = mgr.GetSessions().FirstOrDefault(x => (x.SourceAppUserModelId ?? "").Contains(app, StringComparison.OrdinalIgnoreCase));
            if (s == null) return false;
            return c switch
            {
                "tocar" => await s.TryTogglePlayPauseAsync(),
                "proxima" => await s.TrySkipNextAsync(),
                "anterior" => await s.TrySkipPreviousAsync(),
                "inicio" => await s.TryChangePlaybackPositionAsync(0),
                "pausar" => await s.TryPauseAsync(),
                _ => false,
            };
        }
        catch (Exception e) { Dados.Log("mídia no app: " + e.Message); return false; }
    }

    public static async Task<bool> TocandoNoApp(string app)
    {
        try
        {
            mgr ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var s = mgr.GetSessions().FirstOrDefault(x => (x.SourceAppUserModelId ?? "").Contains(app, StringComparison.OrdinalIgnoreCase));
            return s != null && s.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        }
        catch { return false; }
    }

    public static async Task Comando(string c, double pos = 0, string sessaoAlvo = "", string tituloAlvo = "", string artistaAlvo = "", bool somenteWebView = false)
    {
        await uma.WaitAsync();
        try
        {
            GlobalSystemMediaTransportControlsSession s = null;
            if (sessaoAlvo == "" && !somenteWebView) s = await Sessao(); // Assistente legado
            else
            {
                mgr ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var candidatas = mgr.GetSessions().Where(x => somenteWebView ? WebView(x.SourceAppUserModelId ?? "") : string.Equals(x.SourceAppUserModelId, sessaoAlvo, StringComparison.OrdinalIgnoreCase)).ToList();
                // Mais de uma sessão pode vir do mesmo navegador. Não comanda arbitrariamente outra aba.
                var exatas = new List<GlobalSystemMediaTransportControlsSession>();
                foreach (var x in candidatas)
                {
                    try { var p = await x.TryGetMediaPropertiesAsync(); if (Igual(p?.Title, tituloAlvo) && (string.IsNullOrEmpty(artistaAlvo) || Igual(p?.Artist, artistaAlvo))) exatas.Add(x); }
                    catch { }
                }
                if (exatas.Count == 1) s = exatas[0];
                else if (!somenteWebView && candidatas.Count == 1 && tituloAlvo == "") s = candidatas[0];
            }
            if (s == null) return;
            if (c == "anterior" && pos > 3) { if (await s.TryChangePlaybackPositionAsync(0)) return; }
            if (c == "posicao") { await s.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(Math.Max(0, pos)).Ticks); return; } // barra de avanço
            if (c == "tocar") await s.TryTogglePlayPauseAsync();
            else if (c == "proxima") await s.TrySkipNextAsync();
            else if (c == "anterior") await s.TrySkipPreviousAsync();
        }
        catch (Exception e) { Dados.Log("mídia (" + c + "): " + e.Message); }
        finally { uma.Release(); }
    }
}
