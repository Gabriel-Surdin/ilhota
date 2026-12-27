// Sites dentro da ilha (WhatsApp Web, YouTube Music): uma janelinha com navegador, encaixada em cima da área
// que a página reserva. Fica logado (o navegador interno guarda a sessão). Só existe um de cada site,
// mesmo com dois monitores (o WhatsApp Web não aceita duas abas abertas).
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Ilhota;

// Metadados lidos exclusivamente dos dois WebViews internos; não dependem do nome que o Windows dá ao player.
sealed record MidiaDoSite(string Site, string Titulo, string Artista, bool Tocando, string CapaUrl, double Posicao, double Duracao, long Amostra);

sealed class Site : Form
{
    public static readonly Dictionary<string, string> Enderecos = new()
    {
        ["whatsapp"] = "https://web.whatsapp.com/",
        ["ytmusic"] = "https://music.youtube.com/",
        ["spotify"] = "https://open.spotify.com/",
        ["discord"] = "https://discord.com/app",
        ["teams"] = "https://teams.cloud.microsoft/",
        ["slack"] = "https://app.slack.com/client",
    };
    static readonly HashSet<string> Musica = new() { "ytmusic", "spotify" };
    public bool EhMusica => Musica.Contains(nome);
    public string Nome => nome switch { "whatsapp" => "WhatsApp", "discord" => "Discord", "teams" => "Teams", "slack" => "Slack", "ytmusic" => "YouTube Music", "spotify" => "Spotify", _ => nome };

    // Abre o site escondido (mensageiro com notificações: fica ligado para as mensagens chegarem)
    public void CarregarEscondido()
    {
        if (wv != null) return;
        Location = new Point(-32000, -32000); Size = new Size(1000, 700);
        CreateControl();
        Criar();
    }
    // Entrar com a conta (Microsoft, Google, Apple, Slack) abre uma janelinha; ela precisa ficar aqui dentro para o login voltar ao site
    static readonly string[] LOGIN = { "login.microsoftonline.com", "login.live.com", "login.microsoft.com", "accounts.google.com", "appleid.apple.com", "slack.com", "discord.com" };

    readonly Gerente gerente;
    readonly string nome, inicio;
    WebView2 wv;
    Janela dona;
    public Janela Dona => dona;
    readonly System.Windows.Forms.Timer descarregar = new() { Interval = 10 * 60 * 1000 };

    public Site(Gerente gerente, string nome)
    {
        this.gerente = gerente; this.nome = nome; inicio = Enderecos[nome];
        FormBorderStyle = FormBorderStyle.None; MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false; TopMost = true;
        StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(20, 20, 20);
        conferirConta.Tick += (s, e) => { conferirConta.Stop(); ConferirConta(); };
        economia.Tick += (s, e) => { economia.Stop(); Economizar(!Visible && !Flutuando); };
        descarregar.Tick += (s, e) => { descarregar.Stop(); if (!Visible) Descarregar(); };
    }

    // 0.28: escondido há 20 s, o site devolve a memória que não está usando. Continua ligado: som e mensagens não param.
    readonly System.Windows.Forms.Timer economia = new() { Interval = 20000 }; bool economizando;
    void Economizar(bool sim)
    {
        if (sim == economizando || wv?.CoreWebView2 == null) return;
        try { wv.CoreWebView2.MemoryUsageTargetLevel = sim ? CoreWebView2MemoryUsageTargetLevel.Low : CoreWebView2MemoryUsageTargetLevel.Normal; economizando = sim; } catch { }
    }

    // 0.22.5: mensageiro sem conta não fica ligado escondido. Só vale depois de 20 s parado no mesmo lugar, porque
    // o Teams passa pela página de entrar por um instante mesmo com a conta aberta.
    readonly System.Windows.Forms.Timer conferirConta = new() { Interval = 20000 };
    bool paginaOk, semConta;
    void MarcarConta() { conferirConta.Stop(); if (paginaOk && !IsDisposed) conferirConta.Start(); }
    void ConferirConta()
    {
        try
        {
            var c = wv?.CoreWebView2; if (c == null || IsDisposed) return;
            bool? dentro = Sistema.ContaDoSite.Dentro(nome, c.Source);
            if (dentro == null) return;
            if (dentro == true)
            {
                semConta = false; if (!Visible) descarregar.Stop();
                Sistema.Avisos.SiteAtivo(nome, true); Sistema.Avisos.Conta(nome, true);
                return;
            }
            if (semConta) return;
            semConta = true;
            bool saiu = Sistema.Avisos.TemConta(nome);
            Sistema.Avisos.SiteAtivo(nome, false); Sistema.Avisos.Conta(nome, false);
            Dados.Log("site " + nome + ": na tela de entrar" + (saiu ? " (a conta saiu)" : "") + "; não abre mais escondido até entrar");
            if (Visible) return; // está na frente da pessoa; fecha depois, se ela sair sem entrar
            descarregar.Start();
            if (saiu) Sistema.Avisos.DoSite(nome, Nome, "Entre de novo no " + Nome, "A conta saiu. Até você entrar, as mensagens dele não chegam na ilha.", "");
        }
        catch (Exception x) { Dados.Log("site " + nome + " (conta): " + x.Message); }
    }

    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x80; return c; } } // fora do Alt+Tab
    protected override bool ShowWithoutActivation => true;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Nativo.SoFerramenta(Handle);
        try { int semCanto = 1; Nativo.DwmSetWindowAttribute(Handle, 33, ref semCanto, 4); } catch { } // sem o canto do Windows: o recorte é o nosso
    }

    public bool TocandoSom => wv?.CoreWebView2 != null && wv.CoreWebView2.IsDocumentPlayingAudio;

    // 0.22.7: o YouTube Music emenda as músicas no mesmo vídeo; o tempo do vídeo vira a soma delas (9:13 / 9:29 numa
    // música de 3:16). Vale o tempo da faixa: o escrito na barra do site ou o do player dele. "escrito" = veio do texto
    // da tela, que pode parar de andar com o site escondido.
    const string TempoDaFaixa = """
        function tempoDaFaixa(v){
          var t={pos:v?v.currentTime:0,dur:v?v.duration:0,escrito:false,player:false},vd=t.dur;
          if(location.hostname!=='music.youtube.com')return t;
          function seg(x){return x.split(':').reduce((n,y)=>n*60+Number(y),0);}
          var b=null,e=document.querySelector('ytmusic-player-bar .time-info'),m=e&&/(\d+(?::\d+)+)\s*\/\s*(\d+(?::\d+)+)/.exec(e.textContent);
          if(m)b={pos:seg(m[1]),dur:seg(m[2])};
          else{var s=document.querySelector('ytmusic-player-bar #progress-bar');if(s&&Number(s.max)>0&&Number.isFinite(Number(s.value)))b={pos:Number(s.value),dur:Number(s.max)};}
          if(b&&!(b.dur>0))b=null;
          var p=null,mp=document.getElementById('movie_player');
          try{if(mp&&mp.getDuration&&mp.getCurrentTime){p={pos:Number(mp.getCurrentTime()),dur:Number(mp.getDuration())};if(!(p.dur>0)||!(p.pos>=0)||p.pos>p.dur+1)p=null;}}catch(x){p=null;}
          t.debug=[b,p,{pos:t.pos,dur:vd}].map(x=>x?Math.round(x.pos)+'/'+Math.round(x.dur):'-').join(' ');
          if(b&&vd>0&&vd<=b.dur+2)return t;
          if(p&&(!b||(document.hidden&&p.dur<vd-2))){t.pos=p.pos;t.dur=p.dur;t.player=true;return t;}
          if(b){t.pos=b.pos;t.dur=b.dur;t.escrito=true;t.player=!!p&&Math.abs(p.dur-b.dur)<=2;if(t.player&&Math.abs(p.pos-b.pos)<=2){t.pos=p.pos;t.escrito=false;}}
          return t;
        }
        """;

    // Lê a fonte real, não uma sessão do Chrome/Edge escolhida pelo Windows. A capa,
    // posição e estado pertencem à mesma leitura de mediaSession/elemento do próprio site.
    public async Task<MidiaDoSite> LerMidia()
    {
        if (!EhMusica || IsDisposed) return null;
        try
        {
            var c = wv?.CoreWebView2;
            if (c == null) return null;
            string json = await c.ExecuteScriptAsync("(function(){" + TempoDaFaixa + """
                  if(location.hostname!=='open.spotify.com'&&location.hostname!=='music.youtube.com')return null;
                  var ms=navigator.mediaSession,m=ms&&ms.metadata;
                  if(!m||!m.title)return null;
                  var vs=Array.from(document.querySelectorAll('video,audio')).filter(v=>Number.isFinite(v.duration)&&v.duration>0);
                  var v=vs.find(v=>!v.paused&&!v.ended)||vs.sort((a,b)=>b.duration-a.duration)[0];
                  function segundos(sel){var e=document.querySelector(sel),t=e&&e.textContent.trim();if(!t||!/^\d+(?::\d+)+$/.test(t))return 0;return t.split(':').reduce((n,x)=>n*60+Number(x),0);}
                  var faixa=tempoDaFaixa(v),pos=faixa.pos,dur=faixa.dur;
                  if(location.hostname==='open.spotify.com'){
                    var d=segundos('[data-testid="playback-duration"]');
                    if(d>0){dur=d;pos=segundos('[data-testid="playback-position"]');}
                  }
                  var capas=Array.from(m.artwork||[]).filter(a=>a.src),art=capas[capas.length-1];
                  var estado=ms.playbackState;
                  return {titulo:m.title||'',artista:m.artist||'',capa:art?art.src:'',pos:pos,dur:dur,escrito:faixa.escrito,debug:v&&Math.abs(v.duration-dur)>2?faixa.debug||'':'',
                    tocando:location.hostname==='music.youtube.com'&&v?!v.paused&&!v.ended:estado==='playing'?true:estado==='paused'?false:v?!v.paused&&!v.ended:null};
                })()
                """).WaitAsync(TimeSpan.FromMilliseconds(650));
            if (IsDisposed || wv?.CoreWebView2 != c) return null;
            using var d = JsonDocument.Parse(json);
            var v = d.RootElement;
            if (v.ValueKind != JsonValueKind.Object) return null;
            string Texto(string k) => v.TryGetProperty(k, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() ?? "" : "";
            double Numero(string k) => v.TryGetProperty(k, out var x) && x.ValueKind == JsonValueKind.Number && x.TryGetDouble(out var n) && double.IsFinite(n) ? Math.Clamp(n, 0, 86400) : 0;
            bool tocando = v.TryGetProperty("tocando", out var estado) && (estado.ValueKind is JsonValueKind.True or JsonValueKind.False) ? estado.GetBoolean() : c.IsDocumentPlayingAudio;
            tempoTocando = tocando;
            bool contar = !Visible && (nome == "spotify" || v.TryGetProperty("escrito", out var esc) && esc.ValueKind == JsonValueKind.True);
            if (Texto("debug") != "" && Texto("titulo") != tempoAnotado && anotados++ < 20)
            { tempoAnotado = Texto("titulo"); Dados.Log("tempo da música (" + nome + "): barra, player, vídeo = " + Texto("debug") + "; usando " + (int)Numero("pos") + "/" + (int)Numero("dur") + (Visible ? "" : " (escondido)")); }
            return new MidiaDoSite(nome, Texto("titulo"), Texto("artista"), tocando, Texto("capa"), contar ? Contar(Texto("titulo"), Numero("pos"), Numero("dur"), tocando) : Guardar(Texto("titulo"), Numero("pos")), Numero("dur"), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        }
        catch { return null; }
    }

    // 0.24: a letra que o próprio YouTube Music mostra na aba Letra, pedida pela página dele (a mesma consulta que o
    // site faz). Só texto, sem tempo. Se o site mudar por dentro, devolve vazio e a ilha segue sem ela.
    public const string JsLetra = """
        (function(titulo,pedido){
          var g=window.__ilhotaLetra;
          if(g&&g.pedido===pedido)return g.fim?{fim:true,texto:g.texto,motivo:g.motivo}:{fim:false};
          g=window.__ilhotaLetra={pedido:pedido,fim:false,texto:'',motivo:''};
          function acabou(t,m){g.texto=t||'';g.motivo=m||'';g.fim=true;}
          function norm(s){return String(s||'').toLowerCase().replace(/[^\p{L}\p{N}]+/gu,'');}
          try{
            if(location.hostname!=='music.youtube.com'){acabou('','outro site');return {fim:true,texto:'',motivo:g.motivo};}
            var mp=document.getElementById('movie_player'),d=mp&&mp.getVideoData&&mp.getVideoData(),ctx=window.ytcfg&&window.ytcfg.get&&window.ytcfg.get('INNERTUBE_CONTEXT');
            if(!d||!d.video_id||!ctx){acabou('','sem dados do player');return {fim:true,texto:'',motivo:g.motivo};}
            var a=norm(d.title),b=norm(titulo);
            if(a&&b&&a.indexOf(b)<0&&b.indexOf(a)<0){acabou('','o player está em outra música');return {fim:true,texto:'',motivo:g.motivo};}
            var pedir=function(c,x){return fetch('/youtubei/v1/'+c+'?prettyPrint=false',{method:'POST',credentials:'same-origin',headers:{'Content-Type':'application/json'},body:JSON.stringify(Object.assign({context:ctx},x))}).then(function(r){if(!r.ok)throw new Error(c+' '+r.status);return r.json();});};
            var achar=function(o,f,n){if(!o||typeof o!=='object'||n>30)return null;var r=f(o);if(r)return r;for(var k in o){r=achar(o[k],f,n+1);if(r)return r;}return null;};
            pedir('next',{videoId:d.video_id,isAudioOnly:true}).then(function(j){
              var id=achar(j,function(o){return typeof o.browseId==='string'&&o.browseId.indexOf('MPLYt')===0?o.browseId:null;},0);
              if(!id)return acabou('','o site não tem a letra');
              return pedir('browse',{browseId:id}).then(function(b){
                var s=achar(b,function(o){return o.musicDescriptionShelfRenderer||null;},0),runs=s&&s.description&&s.description.runs;
                acabou(runs?runs.map(function(x){return x.text||'';}).join(''):'',runs?'':'letra em outro formato');
              });
            }).catch(function(e){acabou('',String(e&&e.message||e));});
          }catch(e){acabou('',String(e&&e.message||e));}
          return {fim:false};
        })(TITULO,PEDIDO)
        """;
    static int pedidoLetra;
    public async Task<string> LerLetra(string titulo)
    {
        try
        {
            var c = wv?.CoreWebView2; if (c == null || IsDisposed || nome != "ytmusic") return "";
            string js = JsLetra.Replace("PEDIDO)", ++pedidoLetra + ")").Replace("TITULO,", JsonSerializer.Serialize(titulo) + ",");
            for (int i = 0; i < 24; i++) // até uns 7 s
            {
                string r = await c.ExecuteScriptAsync(js).WaitAsync(TimeSpan.FromSeconds(2));
                if (IsDisposed || wv?.CoreWebView2 != c) return "";
                using var d = JsonDocument.Parse(r);
                if (d.RootElement.ValueKind != JsonValueKind.Object) return "";
                if (d.RootElement.GetProperty("fim").GetBoolean())
                {
                    string t = d.RootElement.GetProperty("texto").GetString() ?? "", m = d.RootElement.GetProperty("motivo").GetString() ?? "";
                    if (t == "") Dados.Log("letra do YouTube Music: " + m);
                    return t;
                }
                await Task.Delay(300);
            }
            Dados.Log("letra do YouTube Music: demorou demais");
        }
        catch (Exception e) { Dados.Log("letra do YouTube Music: " + e.Message); }
        return "";
    }

    // Os controles da ilha comandam o WebView que ela efetivamente exibe.
    // Não envia a ação a outro navegador/player se o controle do site não estiver disponível.
    public async Task<bool?> ComandarMidia(string comando, double posicao)
    {
        if (!EhMusica || IsDisposed) return null;
        try
        {
            var c = wv?.CoreWebView2;
            if (c == null) return null;
            string args = JsonSerializer.Serialize(new { comando, posicao, atual = tempoContado + (tempoTocando ? Math.Clamp((Environment.TickCount64 - tempoEm) / 1000.0, 0, 10) : 0) });
            string js = "(function(a){" + TempoDaFaixa + """
                  var spotify=location.hostname==='open.spotify.com';
                  var yt=location.hostname==='music.youtube.com';
                  if(!spotify&&!yt)return false;
                  var vs=Array.from(document.querySelectorAll('video,audio')).filter(v=>Number.isFinite(v.duration)&&v.duration>0);
                  var v=vs.find(v=>!v.paused&&!v.ended)||vs.sort((a,b)=>b.duration-a.duration)[0];
                  if(a.comando==='posicao'||(a.comando==='anterior'&&a.posicao>3)){
                    if(v){
                      var alvo=a.comando==='anterior'?0:a.posicao,faixa=tempoDaFaixa(v);
                      if(faixa.player){document.getElementById('movie_player').seekTo(Math.max(0,Math.min(faixa.dur,alvo)),true);return true;}
                      if(faixa.escrito)alvo=v.currentTime-(document.hidden?a.atual:faixa.pos)+Math.min(faixa.dur,alvo);
                      v.currentTime=Math.max(0,Math.min(v.duration,alvo));return true;
                    }
                    return false;
                  }
                  var sel=spotify?{tocar:'[data-testid="control-button-playpause"]',proxima:'[data-testid="control-button-skip-forward"]',anterior:'[data-testid="control-button-skip-back"]'}:
                    {tocar:'ytmusic-player-bar #play-pause-button',proxima:'ytmusic-player-bar .next-button,ytmusic-player-bar #next-button',anterior:'ytmusic-player-bar .previous-button,ytmusic-player-bar #previous-button'};
                  var b=sel[a.comando]&&document.querySelector(sel[a.comando]);
                  if(b&&!b.disabled&&b.getAttribute('aria-disabled')!=='true'){b.click();return true;}
                  if(a.comando==='tocar'&&v){if(v.paused)v.play().catch(()=>{});else v.pause();return true;}
                  return false;
                })(ARGS)
                """.Replace("ARGS", args);
            string r = await c.ExecuteScriptAsync(js).WaitAsync(TimeSpan.FromMilliseconds(1000));
            if (IsDisposed || wv?.CoreWebView2 != c) return null;
            if (r == "true")
            {
                if (comando == "posicao" || (comando == "anterior" && posicao > 3)) { tempoContado = comando == "posicao" ? posicao : 0; tempoEm = Environment.TickCount64; }
                return true;
            }
            if (r == "false") return false;
            return null;
        }
        // Timeout não significa que o site NÃO executou o clique. Não replica o comando incerto.
        catch (Exception e) { Dados.Log("mídia (site " + nome + "): " + e.Message); return null; }
    }

    public void PausarSom()
    {
        // Spotify: aperta o botão de pausa dele (pausar o áudio "por fora" deixa a tela dele confusa).
        // YouTube Music e outros: pausa o vídeo/áudio da página (a tela deles acompanha).
        string js = nome == "spotify"
            ? "(function(){var b=document.querySelector('[data-testid=\"control-button-playpause\"]');if(b)b.click();})()"
            : "document.querySelectorAll('video,audio').forEach(function(v){ if(!v.paused) v.pause(); })";
        try { wv?.CoreWebView2?.ExecuteScriptAsync(js); } catch { }
    }

    async void Criar()
    {
        wv = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(20, 20, 20) };
        Controls.Add(wv);
        if (IsHandleCreated) wv.CreateControl(); // escondido também (mensageiro ligado em segundo plano)
        try
        {
            await wv.EnsureCoreWebView2Async(await gerente.Ambiente());
            var c = wv.CoreWebView2;
            // O Gerente lê a metadata deste WebView ao fazer a amostra global de mídia; não confunde Edge/Spotify externo com o site.
            c.Settings.IsStatusBarEnabled = false;
            // 0.10: barra da janela flutuante (só aparece quando o site está solto da ilha)
            try
            {
                string barra = Path.Combine(Dados.Programa, "interface", "barra-flutuante.js");
                if (File.Exists(barra)) await c.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(barra));
            }
            catch (Exception x) { Dados.Log("site " + nome + " (barra): " + x.Message); }
            if (!EhMusica)
                try
                {
                    string leitor = Path.Combine(Dados.Programa, "interface", "avisos-site.js");
                    if (File.Exists(leitor)) await c.AddScriptToExecuteOnDocumentCreatedAsync(File.ReadAllText(leitor));
                }
                catch (Exception x) { Dados.Log("site " + nome + " (leitor de avisos): " + x.Message); }
            c.WebMessageReceived += (s, e) => { try { if (!EhMusica && AvisoDoSite(e.WebMessageAsJson, e.Source)) return; Barra(e.WebMessageAsJson); } catch { } };
            c.NavigationCompleted += (s, e) =>
            {
                if (Flutuando) AtualizarBarra();
                if (!EhMusica) { naoLidas = -1; listaLida = false; try { Dados.Log("site " + nome + ": abriu em " + new Uri(c.Source).Host + (e.IsSuccess ? "" : " (erro " + e.WebErrorStatus + ")")); } catch { } }
            };
            c.Settings.AreDevToolsEnabled = false;
            var origem = new Uri(inicio).Host;
            // Mensageiros: notificações já liberadas (o site não pede de novo) e elas chegam na ilha, não no canto do Windows.
            if (!EhMusica)
            {
                try
                {
                    await c.Profile.SetPermissionStateAsync(CoreWebView2PermissionKind.Notifications, "https://" + origem, CoreWebView2PermissionState.Allow);
                    if (nome == "teams") await c.Profile.SetPermissionStateAsync(CoreWebView2PermissionKind.Notifications, "https://teams.microsoft.com", CoreWebView2PermissionState.Allow);
                }
                catch (Exception x) { Dados.Log("site " + nome + " (liberar notificações): " + x.Message); }
                c.NotificationReceived += (s, e) =>
                {
                    try
                    {
                        var n = e.Notification;
                        e.Handled = true; // a ilha mostra (sem o balão do Windows)
                        n.ReportShown();
                        long id = Avisar(n.Title ?? "", n.Body ?? "", n.IconUri ?? "");
                        if (id != 0) { abertas[id] = n; foreach (var k in abertas.Keys.OrderBy(k => k).Take(Math.Max(0, abertas.Count - 40)).ToList()) abertas.Remove(k); }
                    }
                    catch (Exception x) { Dados.Log("site " + nome + " (notificação): " + x.Message); }
                };
                if (IsDisposed) return; // desligado nos Ajustes enquanto abria: não volta para a lista
                // Passa a abrir junto com a Ilhota para não perder mensagem. O WhatsApp logo que é usado; os outros, com a conta aberta.
                if (nome == "whatsapp") Sistema.Avisos.SiteAtivo(nome, true);
                else
                {
                    c.NavigationStarting += (s, e) => conferirConta.Stop();
                    c.NavigationCompleted += (s, e) => { economizando = false; if (!Visible) { economia.Stop(); economia.Start(); } paginaOk = e.IsSuccess; MarcarConta(); };
                    c.SourceChanged += (s, e) => MarcarConta(); // o Discord troca de tela sem recarregar
                }
                // Plano B: o número de não lidas no título ("(3) Discord"). Se subiu e o site não avisou, a ilha avisa.
                // No WhatsApp a lista de conversas (avisos-site.js) faz isso melhor, com o nome; aqui só se ela não puder ser lida.
                c.DocumentTitleChanged += (s, e) =>
                {
                    try
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(c.DocumentTitle ?? "", @"^\((\d+)\)");
                        int n = m.Success ? int.Parse(m.Groups[1].Value) : 0;
                        if (naoLidas < 0) { naoLidas = n; Dados.Log("site " + nome + ": " + n + " não lidas ao abrir"); return; }
                        if (n == naoLidas) return;
                        int antes = naoLidas; naoLidas = n;
                        if (n > antes && !listaLida)
                            Daqui(nome == "whatsapp" ? 5000 : 2500, () => // espera um pouco: se o aviso do próprio site chegar, não repete
                            {
                                int novas = naoLidas - antes;
                                if (novas <= 0 || listaLida || (DateTime.Now - ultimoAviso).TotalMilliseconds < 6500 || (nome == "whatsapp" && Sistema.Avisos.WhatsAppAvisou(10))) return; // já lida, ou já avisada
                                Sistema.Avisos.DoSite(nome, Nome, novas == 1 ? "Mensagem nova" : novas + " mensagens novas", "Clique para abrir", "");
                            });
                        // zerou e ficou zerado: tudo lido (aqui ou no celular). O título do WhatsApp pisca, por isso a espera.
                        if (n == 0) Daqui(4000, () => { if (naoLidas == 0) Sistema.Avisos.Lida(nome, ""); });
                    }
                    catch { }
                };
            }
            // Microfone e área de transferência só para o próprio site.
            c.PermissionRequested += (s, e) =>
            {
                bool doSite = Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) && (u.Host == origem || (nome == "teams" && u.Host == "teams.microsoft.com")); // o Teams mudou de endereço (teams.cloud.microsoft)
                e.State = e.PermissionKind switch
                {
                    CoreWebView2PermissionKind.Microphone or CoreWebView2PermissionKind.ClipboardRead when doSite => CoreWebView2PermissionState.Allow,
                    CoreWebView2PermissionKind.Camera when doSite && !EhMusica => CoreWebView2PermissionState.Allow, // chamadas de vídeo
                    CoreWebView2PermissionKind.Notifications when doSite && !EhMusica => CoreWebView2PermissionState.Allow,
                    _ => CoreWebView2PermissionState.Deny,
                };
            };
            // Links para fora abrem no navegador normal
            c.NewWindowRequested += (s, e) =>
            {
                if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) && LOGIN.Any(h => u.Host == h || u.Host.EndsWith("." + h))) { JanelaDeLogin(e); return; }
                e.Handled = true; Abrir(e.Uri);
            };
            c.IsDocumentPlayingAudioChanged += (s, e) => { if (EhMusica) { if (c.IsDocumentPlayingAudio) gerente.ComecouATocar(nome); gerente.PedirMidia(); } }; // só música corta música (uma chamada no Discord não para)
            c.Navigate(inicio);
        }
        catch (Exception e) { Dados.Log("site " + nome + ": " + e.Message); }
    }

    // Janelinha de login (por cima da ilha, ligada ao site que pediu, para o login voltar para ele)
    async void JanelaDeLogin(CoreWebView2NewWindowRequestedEventArgs e)
    {
        var adiar = e.GetDeferral();
        try
        {
            var f = new Form { Text = "Entrar", Width = 520, Height = 680, StartPosition = FormStartPosition.CenterScreen, TopMost = true, ShowInTaskbar = false, Owner = this };
            var w = new WebView2 { Dock = DockStyle.Fill };
            f.Controls.Add(w);
            f.Show();
            await w.EnsureCoreWebView2Async(await gerente.Ambiente());
            w.CoreWebView2.WindowCloseRequested += (s, a) => { try { f.Close(); } catch { } };
            e.NewWindow = w.CoreWebView2;
            e.Handled = true;
        }
        catch (Exception x) { Dados.Log("login " + nome + ": " + x.Message); }
        finally { adiar.Complete(); }
    }

    static void Abrir(string url)
    {
        if (!url.StartsWith("https://") && !url.StartsWith("http://")) return;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    public void Mostrar(Janela j, Rectangle tela)
    {
        if (Flutuando) Voltar(); // abriu a aba na ilha: a janela flutuante volta para cá
        descarregar.Stop();
        if (dona != j || Owner == null) { dona = j; if (Visible) Hide(); Owner = j; }
        if (wv == null) Criar();
        economia.Stop(); Economizar(false); Desenhar(true);
        Bounds = tela;
        RecortarNaIlha();
        if (!Visible) Show(j);
    }

    // 0.22.6: menu do botão direito e dica da ilha por cima do site. Esta janela fica sempre na frente da ilha, então o
    // pedaço onde eles estão (em pixels de tela) sai do recorte dela: a ilha aparece e recebe o clique ali.
    List<(Rectangle r, int raio)> furos = new();
    public void Furar(Janela j, List<(Rectangle r, int raio)> partes)
    {
        if (dona != j || (partes.Count == 0 && furos.Count == 0)) return;
        furos = partes;
        if (Visible && !Flutuando) RecortarNaIlha();
    }

    void RecortarNaIlha()
    {
        // Cantos no mesmo arredondado da ilha (e não no canto do Windows)
        using var p = Arredondado(new Rectangle(0, 0, Width, Height), 18 * DeviceDpi / 96);
        var nova = new Region(p);
        foreach (var (r, raio) in furos)
        {
            using var f = Arredondado(new Rectangle(r.X - Left, r.Y - Top, r.Width, r.Height), raio);
            nova.Exclude(f);
        }
        var velha = Region; Region = nova; velha?.Dispose();
    }

    static System.Drawing.Drawing2D.GraphicsPath Arredondado(Rectangle r, int raio)
    {
        var p = new System.Drawing.Drawing2D.GraphicsPath();
        int d = Math.Max(1, Math.Min(raio * 2, Math.Min(r.Width, r.Height)));
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
        return p;
    }

    public void Esconder()
    {
        if (Flutuando) return; // solta da ilha: fica na tela
        furos.Clear();
        if (!Visible) return;
        Desenhar(false);
        Hide();
        descarregar.Start(); economia.Start();
    }

    // 0.22.1: esconder só a janela não avisa o navegador (o WinForms não conta aos filhos que o pai sumiu), e o player
    // continuava desenhando escondido. O som não para. Mensageiros ficam como estavam: leem mensagens escondidos.
    void Desenhar(bool sim)
    {
        if (!EhMusica || wv == null) return;
        try { wv.Visible = sim; } catch (Exception x) { Dados.Log("site " + nome + " (desenhar): " + x.Message); }
    }

    // Escondido, o Spotify para de atualizar o relógio escrito na tela dele: o tempo segue contado aqui.
    double Guardar(string titulo, double lido) { tempoTitulo = titulo; tempoLido = tempoContado = lido; tempoEm = Environment.TickCount64; return lido; }
    string tempoTitulo, tempoAnotado; double tempoLido = -1, tempoContado; long tempoEm; bool tempoTocando; int anotados;
    double Contar(string titulo, double lido, double dur, bool tocando)
    {
        long agora = Environment.TickCount64;
        if (titulo != tempoTitulo) tempoContado = lido == tempoLido ? 0 : lido;
        else if (lido != tempoLido) tempoContado = lido;
        else if (tocando) tempoContado += (agora - tempoEm) / 1000.0;
        tempoTitulo = titulo; tempoLido = lido; tempoEm = agora;
        if (dur > 0) tempoContado = Math.Min(tempoContado, dur);
        return tempoContado;
    }

    // ---------------------------------------------------------------- 0.10: janela flutuante
    public bool Flutuando { get; private set; }
    int naoLidas = -1; DateTime ultimoAviso = DateTime.MinValue; bool listaLida;
    bool cheia; Rectangle antesDaCheia, inicioArrasto; string tipoArrasto;

    public void Flutuar(Screen tela)
    {
        if (wv == null) Criar();
        economia.Stop(); Economizar(false); Desenhar(true);
        descarregar.Stop();
        var area = tela.WorkingArea; float k = DeviceDpi / 96f;
        int w = (int)((EhMusica ? 420 : 520) * k), h = (int)((EhMusica ? 320 : 340) * k), m = (int)(16 * k);
        Hide(); Owner = null; Flutuando = true; cheia = false;
        Bounds = new Rectangle(area.Right - w - m, area.Bottom - h - m, w, h);
        Recortar();
        Show();
        AtualizarBarra();
        Dados.Log("flutuante: " + nome);
    }

    public void Voltar()
    {
        if (!Flutuando) return;
        Flutuando = false; cheia = false;
        AtualizarBarra();
        Desenhar(false);
        Hide(); economia.Start();
        descarregar.Start(); // player que voltou da janela solta também fecha depois de 10 min parado
        Dados.Log("flutuante voltou: " + nome);
    }

    void AtualizarBarra()
    {
        try { wv?.CoreWebView2?.ExecuteScriptAsync("window.__ilhotaBarra && __ilhotaBarra(" + (Flutuando ? "true" : "false") + "," + System.Text.Json.JsonSerializer.Serialize(Nome) + "," + (EhMusica ? "true" : "false") + "," + (cheia ? "true" : "false") + ")"); } catch { }
    }

    void Recortar()
    {
        if (cheia) { var v = Region; Region = null; v?.Dispose(); return; }
        int raio = 20 * DeviceDpi / 96, d = raio * 2;
        using var p = new System.Drawing.Drawing2D.GraphicsPath();
        var r = new Rectangle(0, 0, Width, Height);
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
        var velha = Region; Region = new Region(p); velha?.Dispose();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); if (Flutuando) Recortar(); }

    // mensagens da barra (o site não tem como pedir nada além disso)
    // ---------------------------------------------------------------- 0.22: avisos dos mensageiros
    readonly Dictionary<string, DateTime> avisouConversa = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<long, CoreWebView2Notification> abertas = new(); // para o clique abrir a conversa certa
    static void Daqui(int ms, Action fazer)
    {
        var t = new System.Windows.Forms.Timer { Interval = ms };
        t.Tick += (_, _) => { t.Stop(); t.Dispose(); try { fazer(); } catch (Exception e) { Dados.Log("avisos do site: " + e.Message); } };
        t.Start();
    }
    long Avisar(string titulo, string texto, string icone)
    {
        ultimoAviso = DateTime.Now; avisouConversa[titulo.Trim()] = DateTime.Now;
        if (avisouConversa.Count > 300) avisouConversa.Clear();
        return Sistema.Avisos.DoSite(nome, Nome, titulo, texto, icone);
    }
    bool AvisoDoSite(string json, string origem)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var r = doc.RootElement;
        if (r.ValueKind != System.Text.Json.JsonValueKind.Object || !r.TryGetProperty("ilhotaAviso", out var tipo)) return false;
        // só o próprio mensageiro pode avisar (uma página de login aberta aqui não)
        if (!Uri.TryCreate(origem, UriKind.Absolute, out var u) || (u.Host != new Uri(inicio).Host && !(nome == "teams" && u.Host == "teams.microsoft.com"))) return true;
        string Ler(System.Text.Json.JsonElement e, string k, int max) { string v = e.TryGetProperty(k, out var x) && x.ValueKind == System.Text.Json.JsonValueKind.String ? x.GetString() : ""; return v.Length > max ? v[..max] : v; }
        if (tipo.GetString() == "persistente") { Avisar(Ler(r, "titulo", 200), Ler(r, "texto", 1000), Ler(r, "icone", 600000)); return true; }
        if (tipo.GetString() != "whats" || nome != "whatsapp") return true;
        if (!listaLida) { listaLida = true; Dados.Log("site whatsapp: lista de conversas lida (" + (r.TryGetProperty("conversas", out var qc) ? qc.ToString() : "?") + " à vista)"); }
        foreach (var x in r.GetProperty("lidas").EnumerateArray()) if (x.GetString() is { Length: > 0 } lida) Sistema.Avisos.Lida(nome, lida);
        foreach (var x in r.GetProperty("novas").EnumerateArray())
        {
            string conversa = Ler(x, "nome", 200), previa = Ler(x, "previa", 1000); int n = x.TryGetProperty("n", out var qn) && qn.TryGetInt32(out int q0) ? q0 : 1;
            var visto = DateTime.Now;
            // dá tempo do aviso do próprio WhatsApp (site ou app do Windows) chegar; se não vier, a ilha avisa com o que leu na lista
            Daqui(1500, () =>
            {
                if (avisouConversa.TryGetValue(conversa, out var h) && h > visto.AddSeconds(-4)) return;
                if (Sistema.Avisos.WhatsAppDisse(conversa, 8)) return;
                Dados.Log("site whatsapp: o site não avisou; avisando pela lista");
                Avisar(conversa, previa != "" ? previa : n + (n == 1 ? " mensagem não lida" : " mensagens não lidas"), "");
            });
        }
        return true;
    }
    public void AbrirConversa(long id, string titulo)
    {
        if (abertas.Remove(id, out var n)) try { n.ReportClicked(); } catch { }
        if (nome != "whatsapp" || titulo == "") return;
        string js = "window.__ilhotaAbrir ? window.__ilhotaAbrir(" + System.Text.Json.JsonSerializer.Serialize(titulo) + ") : 'sem leitor'";
        Daqui(500, async () => { try { var c = wv?.CoreWebView2; if (c != null) Dados.Log("site whatsapp: abrir conversa do aviso: " + await c.ExecuteScriptAsync(js)); } catch { } });
    }

    void Barra(string json)
    {
        if (!Flutuando) return;
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var r = doc.RootElement;
        if (r.ValueKind != System.Text.Json.JsonValueKind.Object || !r.TryGetProperty("ilhotaBarra", out var o)) return;
        switch (o.GetString())
        {
            case "inicio": inicioArrasto = Bounds; tipoArrasto = r.TryGetProperty("tipo", out var t) ? t.GetString() : "mover"; break;
            case "passo":
                {
                    int dx = r.GetProperty("dx").GetInt32(), dy = r.GetProperty("dy").GetInt32(); float k = DeviceDpi / 96f;
                    if (tipoArrasto == "tamanho")
                        Size = new Size(Math.Max((int)(240 * k), inicioArrasto.Width + dx), Math.Max((int)(150 * k), inicioArrasto.Height + dy));
                    else Location = new Point(inicioArrasto.X + dx, inicioArrasto.Y + dy);
                    break;
                }
            case "soltou": if (tipoArrasto == "mover") Grudar(); break;
            case "cheia": TelaCheia(); break;
            case "voltar": gerente.VoltarSite(nome, true); break;
            case "fechar": gerente.VoltarSite(nome, false); break;
            case "letra": gerente.AlternarLetra(); break;
        }
    }

    void TelaCheia()
    {
        if (!cheia) { antesDaCheia = Bounds; cheia = true; Bounds = Screen.FromHandle(Handle).Bounds; }
        else { cheia = false; Bounds = antesDaCheia; }
        Recortar(); AtualizarBarra();
    }

    // perto de um canto da tela: gruda nele (com uma mola curtinha)
    void Grudar()
    {
        var a = Screen.FromHandle(Handle).WorkingArea; int m = 16 * DeviceDpi / 96;
        var cantos = new[] { new Point(a.Left + m, a.Top + m), new Point(a.Right - Width - m, a.Top + m), new Point(a.Left + m, a.Bottom - Height - m), new Point(a.Right - Width - m, a.Bottom - Height - m) };
        var perto = cantos.OrderBy(c => Math.Pow(c.X - Left, 2) + Math.Pow(c.Y - Top, 2)).First();
        if (Math.Sqrt(Math.Pow(perto.X - Left, 2) + Math.Pow(perto.Y - Top, 2)) > 140 * DeviceDpi / 96) return;
        var de = Location; int passo = 0;
        var tm = new System.Windows.Forms.Timer { Interval = 15 };
        tm.Tick += (s, e) =>
        {
            passo++; double q = Math.Min(1, passo / 14.0), f = 1 - Math.Pow(1 - q, 3);
            Location = new Point((int)(de.X + (perto.X - de.X) * f), (int)(de.Y + (perto.Y - de.Y) * f));
            if (q >= 1) { tm.Stop(); tm.Dispose(); }
        };
        tm.Start();
    }

    public bool Dela(IntPtr h) => IsHandleCreated && (h == Handle || (wv != null && wv.IsHandleCreated && h == wv.Handle));

    // Libera memória depois de 10 min escondido, a não ser que esteja tocando som (YouTube Music)
    void Descarregar()
    {
        try
        {
            if (wv?.CoreWebView2 != null && wv.CoreWebView2.IsDocumentPlayingAudio) { descarregar.Start(); return; }
            if (!EhMusica && !semConta) return; // mensageiro fica ligado (senão as mensagens não chegam), a não ser sem conta
            conferirConta.Stop(); semConta = false; paginaOk = false;
            if (wv != null) { Controls.Remove(wv); wv.Dispose(); wv = null; }
        }
        catch { }
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (Flutuando) return; // solta: perder o foco não fecha a ilha
        var t = new System.Windows.Forms.Timer { Interval = 80 };
        t.Tick += (s, a) => { t.Stop(); t.Dispose(); if (dona != null && !dona.EhNosso(Nativo.GetForegroundWindow())) dona.ForaDeFoco(); };
        t.Start();
    }
}
