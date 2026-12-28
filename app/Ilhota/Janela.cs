// A janela da ilha: sem borda, sempre no topo, fora do Alt+Tab, no topo de um monitor (o Gerente cria uma por monitor).
// O desenho é HTML (pasta interface\) num WebView2 ligado direto na composição do Windows (DirectComposition),
// então os cantos ficam lisos e o fundo é transparente de verdade. Só a forma da ilha recebe clique:
// a página manda a forma e a janela recorta a região (o resto da tela continua clicável).
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace Ilhota;

sealed class Janela : Form
{
    public const string Titulo = "Ilhota";
    const int MSG_APPBAR = 0x0400 + 0x101;

    readonly Gerente gerente;
    readonly Screen tela;
    CoreWebView2CompositionController ctl;
    CoreWebView2 web;
    IDCompositionDevice dcomp; IDCompositionTarget alvo; IDCompositionVisual visual;
    bool pronta, rastreando, painelAberto, appbar, perto;
    IntPtr cursorAtual = IntPtr.Zero;
    int reserva, reservaDock; // a da ilha e a da dock (sempre embaixo), em pixels de tela
    int EmCima => Embaixo ? 0 : Math.Max(0, reserva);
    int EmBaixo => (Embaixo ? Math.Max(0, reserva) : 0) + reservaDock;
    BarraDaDock barraDock;
    FundoBarraBlur fundoBlur;
    FundoBarraBlur fundoVidro; // 0.19: visual Vidro — desfoque atrás do painel aberto
    // 0.28.1: a faixa do papel de parede em volta da ilha e da dock (espaço reservado) borrada quando há app maximizado
    readonly PapelBorrado[] papeis = new PapelBorrado[2]; readonly FundoBarraBlur[] faixas = new FundoBarraBlur[2]; bool faixaFalhou; int faixaBlur;
    public bool QuerFaixa => faixaBlur > 0;
    void SoltarFaixas() { for (int i = 0; i < 2; i++) { faixas[i]?.Dispose(); faixas[i] = null; } }
    void SoltarPapeis() { for (int i = 0; i < 2; i++) { papeis[i]?.Dispose(); papeis[i] = null; } }
    // Sem placa de vídeo o Windows entrega preto no lugar do desfoque: melhor o papel de parede nítido do que uma tarja preta.
    static bool Preto(Rectangle r)
    {
        try
        {
            int w = Math.Min(160, r.Width / 4); using var f = new Bitmap(w, 1); using var g = Graphics.FromImage(f); int y = r.Top + r.Height / 2;
            foreach (int x in new[] { r.Left + 4, r.Right - w - 4 })
            {
                g.CopyFromScreen(x, y, 0, 0, f.Size);
                for (int i = 0; i < w; i += 3) { var c = f.GetPixel(i, 0); if (c.R + c.G + c.B > 0) return false; }
            }
            return true;
        }
        catch { return true; } // sem poder olhar, não conclui nada
    }
    async void ConferirPreto(Rectangle r)
    {
        foreach (int ms in new[] { 250, 900 })
        {
            await Task.Delay(ms); if (IsDisposed || faixaFalhou || !faixas.Any(x => x != null)) return;
            if (!Preto(r)) return;
        }
        faixaFalhou = true; SoltarFaixas(); Dados.Log("faixa borrada: o Windows entregou preto; desliguei");
        Js("window.ilhota && ilhota.faixaFalhou && ilhota.faixaFalhou()");
    }
    public void Faixas(bool maximizado)
    {
        if (faixaBlur <= 0) { SoltarPapeis(); SoltarFaixas(); return; }
        try
        {
            bool on = maximizado && Visible && IsHandleCreated && !escondendo, doWindows = FundoBarraBlur.Disponivel && !faixaFalhou;
            var b = tela.Bounds; var bw = Barra.Espessura(b); int ilhaAlt = Math.Max(0, reserva);
            var topo = new Rectangle(b.Left, b.Top + bw.cima, b.Width, Embaixo ? 0 : ilhaAlt);
            int alt = EmBaixo; var baixo = new Rectangle(b.Left, b.Bottom - bw.baixo - alt, b.Width, alt);
            for (int i = 0; i < 2; i++)
            {
                var r = i == 0 ? topo : baixo;
                if (!on || r.Height <= 0) { faixas[i]?.Esconder(); papeis[i]?.Esconder(); continue; }
                papeis[i] ??= new PapelBorrado(); papeis[i].Mostrar(r, b, faixaBlur);
                if (papeis[i].Serve) { faixas[i]?.Esconder(); continue; }
                if (!doWindows) continue;
                if (faixas[i] == null) { faixas[i] = new FundoBarraBlur(faixaBlur); if (!Preto(r)) ConferirPreto(r); }
                faixas[i].MostrarAtras(r, faixaBlur);
            }
        }
        catch (Exception e) { faixaFalhou = true; SoltarFaixas(); Dados.Log("faixa borrada: " + e.Message); }
    }
    void EsconderBlur() { fundoBlur?.Esconder(); fundoVidro?.Esconder(); }
    bool blurFalhou;
    bool BlurDisponivel => FundoBarraBlur.Disponivel && !blurFalhou;
    readonly uint msgBarraRecriada = Nativo.RegisterWindowMessage("TaskbarCreated");

    public Janela(Gerente gerente, Screen tela)
    {
        this.gerente = gerente;
        this.tela = tela;
        Text = Titulo;
        FormBorderStyle = FormBorderStyle.None; MinimizeBox = false; MaximizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black;
        Region = new Region(new Rectangle(0, 0, 1, 1)); // nada clicável até a página dizer a forma
        Posicionar();
    }

    // 0.8: a ilha pode ficar em qualquer lugar do monitor, então a janela cobre o monitor todo menos 1 pixel
    // (do tamanho exato, o Windows acharia que é um app em tela cheia). Ilha embaixo: o pixel que falta é o de cima.
    // O que não é ilha é transparente e não recebe clique (a forma vem da página).
    public bool Embaixo { get; private set; }
    void Posicionar()
    {
        EsconderBlur();
        var b = tela.Bounds;
        Bounds = Embaixo ? new Rectangle(b.Left, b.Top + 1, b.Width, b.Height - 1) : new Rectangle(b.Left, b.Top, b.Width, b.Height - 1);
    }

    // o monitor desta ilha ainda existe, no mesmo lugar e do mesmo tamanho?
    public bool NoLugar() => Screen.AllScreens.Any(t => t.DeviceName == tela.DeviceName && t.Bounds == tela.Bounds);
    // os monitores piscaram e voltaram iguais: só volta ao lugar se o Windows tiver empurrado a janela
    public void Recolocar()
    {
        var b = tela.Bounds;
        if (Bounds != new Rectangle(b.Left, b.Top + (Embaixo ? 1 : 0), b.Width, b.Height - 1)) Posicionar();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80;        // WS_EX_TOOLWINDOW: fora do Alt+Tab
            cp.ExStyle |= 0x00200000;  // WS_EX_NOREDIRECTIONBITMAP: só a composição desenha
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Nativo.SoFerramenta(Handle);
        try
        {
            int um = 1; Nativo.DwmSetWindowAttribute(Handle, 20, ref um, 4); // modo escuro
            int semCanto = 1; Nativo.DwmSetWindowAttribute(Handle, 33, ref semCanto, 4); // sem o canto arredondado do Windows
        }
        catch { }
        RegistrarAppBar();
        try { LigarSoltar(); } catch (Exception x) { Dados.Log("soltar arquivos: " + x.Message); }
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        await IniciarWeb();
    }

    async Task IniciarWeb()
    {
        try
        {
            var env = await gerente.Ambiente();
            ctl = await env.CreateCoreWebView2CompositionControllerAsync(Handle);
            dcomp = Composicao.NovoDispositivo();
            alvo = dcomp.CreateTargetForHwnd(Handle, true);
            visual = dcomp.CreateVisual();
            alvo.SetRoot(visual);
            ctl.RootVisualTarget = visual;
            dcomp.Commit();
            ctl.DefaultBackgroundColor = Color.Transparent;
            ctl.Bounds = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
            ctl.IsVisible = true;
            ctl.CursorChanged += (s, a) => { try { cursorAtual = ctl.Cursor; Nativo.SetCursor(cursorAtual); } catch { } };
            web = ctl.CoreWebView2;
        }
        catch (Exception ex)
        {
            Dados.Log("WebView2: " + ex);
            MessageBox.Show("A Ilhota não conseguiu abrir (WebView2). A barra do Windows vai voltar.\n\n" + ex.Message, "Ilhota");
            Close();
            return;
        }

        web.Settings.IsStatusBarEnabled = false;
        web.Settings.IsZoomControlEnabled = false;
        web.Settings.AreDefaultContextMenusEnabled = false;
        web.Settings.AreDevToolsEnabled = File.Exists(Path.Combine(Dados.Pasta, "dev.txt"));
        web.SetVirtualHostNameToFolderMapping("ilhota.app", Path.Combine(Dados.Programa, "interface"), CoreWebView2HostResourceAccessKind.DenyCors);
        Directory.CreateDirectory(Gerente.PastaPrint); web.SetVirtualHostNameToFolderMapping("print.ilhota.app", Gerente.PastaPrint, CoreWebView2HostResourceAccessKind.Allow);
        // A página da ilha só pode ser a nossa: qualquer outro endereço abre no navegador normal.
        web.NavigationStarting += (s, a) => { if (!a.Uri.StartsWith("https://ilhota.app/")) { a.Cancel = true; Abrir(a.Uri); } else EsconderBlur(); };
        web.ProcessFailed += (s, a) => EsconderBlur();
        web.NewWindowRequested += (s, a) => { a.Handled = true; Abrir(a.Uri); };
        web.WebMessageReceived += (s, a) =>
        {
            if (!a.Source.StartsWith("https://ilhota.app/")) return;
            string m; try { m = a.TryGetWebMessageAsString(); } catch { return; }
            Mensagem(m);
        };
        web.NavigationCompleted += (s, a) =>
        {
            pronta = true;
            var info = new Dictionary<string, object> { ["versao"] = Dados.Versao, ["principal"] = tela.Primary, ["comWindows"] = ComWindows(), ["blurDisponivel"] = BlurDisponivel, ["telas"] = Screen.AllScreens.OrderBy(t => t.Primary ? 0 : 1).ThenBy(t => t.Bounds.Left).Select(t => t.Bounds.Left + ":" + t.Bounds.Width) };
            Js($"window.ilhota && ilhota.iniciar({Dados.LerConfig()}, {JsonSerializer.Serialize(info)})");
            barraWinMandada = ""; // página nova: manda de novo a barra do Windows na próxima conferida
            Js($"window.ilhota && ilhota.atualizacao({JsonSerializer.Serialize(Atualizacao.Estado())})");
            gerente.JanelaPronta(this);
        };
        web.Navigate("https://ilhota.app/index.html");
    }

    static int procuraVez; // cada busca de Bluetooth nova cancela a anterior

    static void Abrir(string url)
    {
        string[] ok = { "http://", "https://", "ms-settings:", "ms-settings-connectabledevices:", "ms-availablenetworks:", "ms-actioncenter:" };
        if (!ok.Any(url.StartsWith)) { Dados.Log("abrir: recusado " + url); return; }
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception e) { Dados.Log("abrir: " + e.Message); }
    }

    public void Js(string s) { try { if (pronta) web.ExecuteScriptAsync(s); } catch { } }
    public void JsDeFora(string s) { try { if (IsHandleCreated) BeginInvoke(() => Js(s)); } catch { } }
    // PC > Limpeza: esvazia o cache dos sites (nunca cookies nem os dados deles: as contas continuam conectadas)
    public Task LimparNavegador()
    {
        var t = new TaskCompletionSource();
        try
        {
            BeginInvoke(async () =>
            {
                try { if (web != null) await web.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.DiskCache | CoreWebView2BrowsingDataKinds.CacheStorage); t.TrySetResult(); }
                catch (Exception e) { t.TrySetException(e); }
            });
        }
        catch (Exception e) { t.TrySetException(e); }
        return t.Task;
    }
    // roda JS e devolve o resultado (JSON) — o assistente usa para ler agenda e clima da página
    public Task<string> Avaliar(string s)
    {
        var t = new TaskCompletionSource<string>();
        try { BeginInvoke(async () => { try { t.TrySetResult(pronta ? await web.ExecuteScriptAsync(s) : ""); } catch (Exception e) { t.TrySetException(e); } }); }
        catch (Exception e) { t.TrySetException(e); }
        return t.Task;
    }

    // ---------------------------------------------------------------- mensagens da página
    void Mensagem(string texto)
    {
        JsonElement m;
        try { m = JsonDocument.Parse(texto).RootElement; } catch { return; }
        if (!m.TryGetProperty("tipo", out var t)) return;
        string ia = m.TryGetProperty("ia", out var prov) && prov.ValueKind == JsonValueKind.String && prov.GetString() == "chatgpt" ? "chatgpt" : "claude";
        bool gpt = ia == "chatgpt";
        switch (t.GetString())
        {
            case "forma": Forma(m); break;
            case "jogos": { var pedido = m.Clone(); _ = Task.Run(() => Sistema.Jogos.Pedir(pedido, JsDeFora)); break; }
            case "limpeza": { var pedido = m.Clone(); EmSegundoPlano(() => Sistema.Limpeza.Pedir(pedido, JsDeFora, LimparNavegador)); break; }
            case "traduzir": { string tq = m.GetProperty("q").GetString(), tx = m.GetProperty("texto").GetString(), tp = m.GetProperty("para").GetString(); EmSegundoPlano(async () => Js_("ilhota.traducao", await Sistema.Traducao.Pedir(tq, tx, tp))); break; }
            // 0.28: lixeira da dock. O que foi solto em cima dela vai para a Lixeira do Windows (dá para restaurar de lá)
            case "lixeira": { bool esv = m.TryGetProperty("esvaziar", out var ev) && ev.ValueKind == JsonValueKind.True; EmSegundoPlano(() => { if (esv) Sistema.Limpeza.EsvaziarLixeira(); Js_("ilhota.lixeira", Sistema.Limpeza.ItensLixeira()); return Task.CompletedTask; }); break; }
            case "lixeiraJogar": { var soltos = ultimosSoltos; ultimosSoltos = Array.Empty<string>(); EmSegundoPlano(() => { var ficou = Sistema.Limpeza.ParaLixeira(soltos); Dados.Log($"lixeira: {soltos.Length - ficou.Count} de {soltos.Length} pela dock"); Js_("ilhota.lixeira", Sistema.Limpeza.ItensLixeira()); return Task.CompletedTask; }); break; }
            case "blurBarra": AtualizarBlurBarra(m); break;
            case "blurPainel": AtualizarBlurPainel(m); break;
            case "contraste": MedirFundo(m); break;
            case "mostrarDesktop": // 0.16: igual ao cantinho da barra do Windows (Win+D): minimiza tudo / volta tudo
                try { var tp = Type.GetTypeFromProgID("Shell.Application"); var sh = Activator.CreateInstance(tp!); tp!.InvokeMember("ToggleDesktop", System.Reflection.BindingFlags.InvokeMethod, null, sh, null); }
                catch (Exception e) { Dados.Log("mostrar área de trabalho: " + e.Message); }
                break;
            case "barraWin":
                Barra.TrocarManter(m.GetProperty("manter").GetBoolean());
                gerente.BarraWindowsMudou();
                break;
            // Aviso descendo: garante a ilha por cima de tudo (um app maximizado na frente não pode cobrir o aviso)
            // 0.28: no lugar do Windows (GerenteTrocas.cs)
            case "print": painelAberto = false; gerente.Print(this, m.Clone()); break;
            case "colar": painelAberto = false; if (m.TryGetProperty("id", out var cid) && cid.ValueKind == JsonValueKind.String) gerente.Colar(cid.GetString()); else gerente.VoltarFoco(); break;
            case "anotar": if (anotadas++ < 40) Dados.Log("ilha: " + m.GetProperty("texto").GetString()); break;
            case "mesaEditar": gerente.EditarMesa(); break;
            case "completar": painelAberto = false; Sistema.Encaixe.Completou(this, m.TryGetProperty("id", out var cpi) && cpi.ValueKind == JsonValueKind.String && long.TryParse(cpi.GetString(), out long cph) ? (IntPtr)cph : IntPtr.Zero); break;
            case "encaixe": if (!m.TryGetProperty("zonas", out _)) painelAberto = false; Sistema.Encaixe.Mensagem(this, m.Clone()); break;
            case "explorador": gerente.AbrirPasta(m.TryGetProperty("caminho", out var pc) ? pc.GetString() : null); break;
            case "topo": Nativo.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0200); break; // HWND_TOPMOST; sem mover, sem redimensionar, sem ativar, sem mexer no dono
            case "faixa": faixaBlur = Math.Clamp(m.GetProperty("v").GetInt32(), 0, 100); gerente.ConferirFaixas(); break;
            case "reserva":
                {
                    // mudar um ajuste que não mexe na reserva (translúcida, compacta…) não toca no Windows: nada de janelas pulando
                    int novo = m.GetProperty("px").GetInt32();
                    bool baixoNovo = m.TryGetProperty("borda", out var bd0) && bd0.GetString() == "baixo";
                    int dockNovo = m.TryGetProperty("dock", out var dk0) ? Math.Clamp(dk0.GetInt32(), 0, tela.Bounds.Height / 4) : 0; bool dockIgual = dockNovo == reservaDock; reservaDock = dockNovo;
                    if (!dockIgual) { barraDock ??= new BarraDaDock(); barraDock.Reservar(tela.Bounds, reservaDock); }
                    if (dockIgual && novo == reserva && baixoNovo == Embaixo && (novo <= 0 ? !appbar : appbar && AreaCerta())) break;
                }
                reserva = m.GetProperty("px").GetInt32();
                {
                    bool baixo = m.TryGetProperty("borda", out var bd) && bd.GetString() == "baixo";
                    if (baixo != Embaixo) { Embaixo = baixo; TirarAppBar(); Posicionar(); Dados.Log("ilha: " + (baixo ? "embaixo" : "em cima")); }
                }
                // 0 = "por cima dos apps" / "esconder sozinha": sai da lista de barras do Windows (os apps usam a tela toda)
                if (reserva <= 0) { TirarAppBar(); if (!AreaCerta()) DefinirArea(); }
                else
                {
                    // registra (se ainda não) e já ajusta a área livre na hora
                    if (!appbar) RegistrarAppBar();
                    Reservar();
                    if (!AreaCerta()) DefinirArea();
                }
                // Os apps maximizados só "percebiam" a área nova com Win+D duas vezes: a ilha mesma
                // encaixa cada janela maximizada deste monitor na área livre, sem minimizar nada.
                // em TODAS as telas (antes só a tela onde o ajuste foi mudado), e uma segunda passada para as que ficaram atrás
                foreach (int ms in new[] { 250, 1200 })
                { var tc = new System.Windows.Forms.Timer { Interval = ms }; tc.Tick += (s2, e2) => { tc.Stop(); tc.Dispose(); gerente.AjustarMaximizadas(); }; tc.Start(); }
                break;
            case "painel":
                painelAberto = m.GetProperty("aberto").GetBoolean();
                if (!painelAberto) { gerente.EsconderSites(); fundoVidro?.Esconder(); }
                if (painelAberto) fundoBlur?.Esconder();
                if (painelAberto) { Activate(); Nativo.SetForegroundWindow(Handle); try { ctl.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { } }
                break;
            case "salvar": gerente.ConfigMudou(this, m.GetProperty("config").GetRawText()); break;
            case "configVivo": gerente.ConfigViva(this, m.GetProperty("config").GetRawText()); break;
            case "energia": Energia(m.GetProperty("acao").GetString()); break;
            case "procurarAtualizacao": Atualizacao.Procurar(true); break;
            case "instalarAtualizacao": Atualizacao.InstalarAgora(); break;
            case "abrir": Abrir(m.GetProperty("url").GetString()); break;
            case "site":
                {
                    string nome = m.TryGetProperty("site", out var sn) && sn.ValueKind == JsonValueKind.String ? sn.GetString() : null;
                    if (nome == null || !painelAberto) { gerente.EsconderSites(); break; }
                    var r = new Rectangle(Left + m.GetProperty("x").GetInt32(), Top + m.GetProperty("y").GetInt32(), m.GetProperty("w").GetInt32(), m.GetProperty("h").GetInt32());
                    gerente.MostrarSite(nome, this, r);
                    break;
                }
            case "siteRecorte":
                gerente.RecortarSites(this, m.GetProperty("partes").EnumerateArray().Select(p => (new Rectangle(Left + p.GetProperty("x").GetInt32(), Top + p.GetProperty("y").GetInt32(), p.GetProperty("w").GetInt32(), p.GetProperty("h").GetInt32()), p.GetProperty("r").GetInt32())).ToList());
                break;
            case "flutuar": gerente.FlutuarSite(m.GetProperty("site").GetString(), this); break;
            case "voltarSite": gerente.VoltarSite(m.GetProperty("site").GetString(), true); break;
            case "letraFlutuante": gerente.AlternarLetra(); break;
            case "midia": gerente.PedirMidia(); break;
            case "midiaCmd": { string c = m.GetProperty("c").GetString(); double pos = m.TryGetProperty("pos", out var pp) ? pp.GetDouble() : 0; string Campo(string k) => m.TryGetProperty(k, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() : null; gerente.ComandoMidia(c, pos, Campo("site"), Campo("sessao"), Campo("titulo"), Campo("artista")); break; }
            case "spotify": EmSegundoPlano(async () => Js_("ilhota.spotify", Sistema.Spotify.Conectado ? await Sistema.Spotify.Estado() : new Dictionary<string, object> { ["conectado"] = false })); break;
            case "spotifyListas": EmSegundoPlano(async () => Js_("ilhota.spotifyListas", await Sistema.Spotify.Playlists())); break;
            case "spotifyConectar":
                EmSegundoPlano(async () =>
                {
                    bool ok = await Sistema.Spotify.Conectar();
                    JsDeFora("window.ilhota && ilhota.spotifyConectou(" + (ok ? "true" : "false") + ")");
                });
                break;
            case "spotifyDesconectar": Sistema.Spotify.Desconectar(); Js_("ilhota.spotify", new Dictionary<string, object> { ["conectado"] = false }); break;
            case "spotifyBuscar": { string q = m.GetProperty("q").GetString(); EmSegundoPlano(async () => Js_("ilhota.spotifyBusca", new Dictionary<string, object> { ["q"] = q, ["itens"] = await Sistema.Spotify.Buscar(q) })); break; }
            case "spotifyTocar":
                {
                    string uri = m.GetProperty("uri").GetString();
                    gerente.PausarSite("ytmusic");
                    EmSegundoPlano(async () =>
                    {
                        bool ok = await Sistema.Spotify.Tocar(uri);
                        if (!ok) JsDeFora("window.ilhota && ilhota.aviso('Não consegui tocar. O app do Spotify está instalado e logado?')");
                        // Se o app do Spotify precisou abrir, a Ilhota volta para a frente
                        try { BeginInvoke(() => { if (painelAberto) { Activate(); Nativo.SetForegroundWindow(Handle); } }); } catch { }
                        await Task.Delay(600);
                        Js_("ilhota.spotify", await Sistema.Spotify.Estado());
                    });
                    break;
                }
            case "spotifyPular": { int n = m.GetProperty("n").GetInt32(); string uri = m.TryGetProperty("uri", out var pu) ? pu.GetString() : null; EmSegundoPlano(async () => { await Sistema.Spotify.IrParaDaFila(uri, n); await Task.Delay(400); Js_("ilhota.spotify", await Sistema.Spotify.Estado()); Js_("ilhota.spotifyFila", await Sistema.Spotify.Fila()); }); break; }
            case "spotifyFila": EmSegundoPlano(async () => Js_("ilhota.spotifyFila", await Sistema.Spotify.Fila())); break;
            case "spotifyLetra":
                {
                    string ti = m.GetProperty("titulo").GetString(), ar = m.GetProperty("artista").GetString(), al = m.GetProperty("album").GetString(); int du = m.GetProperty("dur").GetInt32();
                    EmSegundoPlano(async () => Js_("ilhota.spotifyLetra", await Sistema.Spotify.Letra(ti, ar, al, du)));
                    break;
                }
            case "pcFechar":
            case "pcReiniciar":
                {
                    string id = m.GetProperty("id").GetString(); bool reiniciar = t.GetString() == "pcReiniciar";
                    EmSegundoPlano(() =>
                    {
                        bool ok = reiniciar ? Sistema.Processos.Reiniciar(id) : Sistema.Processos.Fechar(id) != null;
                        JsDeFora("window.ilhota && ilhota.aviso(" + JsonSerializer.Serialize(ok ? (reiniciar ? "Reiniciado" : "Fechado") : "Não consegui. Ele pode estar rodando como administrador.") + ")");
                        Js_("ilhota.pc", Sistema.Processos.Ler());
                        return Task.CompletedTask;
                    });
                    break;
                }
            case "spotifyCmd":
                {
                    string c = m.GetProperty("c").GetString(); bool tocando = m.GetProperty("tocando").GetBoolean();
                    double pos = m.TryGetProperty("pos", out var pp) ? pp.GetDouble() : 0;
                    EmSegundoPlano(async () => { await Sistema.Spotify.Comando(c, tocando, pos); await Task.Delay(350); Js_("ilhota.spotify", await Sistema.Spotify.Estado()); });
                    break;
                }
            case "miniaturas": Miniaturas(m); break;
            case "janela":
                {
                    long id = long.Parse(m.GetProperty("id").GetString());
                    string acao = m.GetProperty("acao").GetString();
                    if (acao == "fechar") Sistema.Janelas.Fechar(id); else Sistema.Janelas.Alternar(id);
                    break;
                }
            case "areaTrabalho": Sistema.Janelas.AreaDeTrabalho(); break;
            case "altTab": gerente.AltTabLigado = !(m.TryGetProperty("ligada", out var at0) && at0.ValueKind == JsonValueKind.False); break;
            case "trocaIr": gerente.TrocaIr((int)m.GetProperty("i").GetDouble(), m.TryGetProperty("ok", out var tk) && tk.ValueKind == JsonValueKind.True); break;
            case "teclaWin": Sistema.Tecla.Ligada = !(m.TryGetProperty("ligada", out var tw) && tw.ValueKind == JsonValueKind.False); Sistema.Ajudante.Tecla(Sistema.Tecla.Ligada); break;
            case "comWindows": DefinirComWindows(m.TryGetProperty("ligado", out var cw) && cw.ValueKind == JsonValueKind.True); break;
            case "siteDesligar": gerente.DesligarSite(m.GetProperty("nome").GetString()); break;
            case "bandejaAtualizar": gerente.AtualizarBandeja(); break;
            case "bandeja":
                {
                    string id = m.GetProperty("id").GetString(), botao = m.TryGetProperty("botao", out var bb) ? bb.GetString() : "esq";
                    int x = Left + (int)m.GetProperty("x").GetDouble(), y = Top + (int)m.GetProperty("y").GetDouble();
                    if (botao == "dir") SegurarParaMenu();
                    pidDoMenu = Sistema.Bandeja.Clicar(id, botao, x, y);
                    break;
                }
            case "abrirAviso": Sistema.Avisos.AbrirApp(m.GetProperty("aumid").GetString()); break;
            case "abrirConversa": gerente.AbrirConversa(m.GetProperty("site").GetString(), m.GetProperty("id").GetInt64(), m.GetProperty("titulo").GetString() ?? ""); break;
            case "baloes":
                {
                    bool so = m.TryGetProperty("so", out var bs) && bs.ValueKind == JsonValueKind.True;
                    Sistema.Avisos.SoNaIlhota = so;
                    EmSegundoPlano(() => { if (so) Sistema.Avisos.EsconderBaloes(); else Sistema.Avisos.DevolverBaloes(); return Task.CompletedTask; });
                    break;
                }
            case "abrirApp":
                { string qualApp = m.GetProperty("id").GetString(); if (qualApp == Sistema.Janelas.ARQUIVOS || gerente.ExploradorLigado && qualApp.Equals("Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase) || qualApp.EndsWith(@"\Ilhota.exe", StringComparison.OrdinalIgnoreCase)) gerente.AbrirPasta(null); else Sistema.Indice.AbrirApp(qualApp); break; }
            case "abrirArquivo": Sistema.Indice.Abrir(m.GetProperty("caminho").GetString()); break;
            // ---------- 0.9: Prateleira, agenda, lembrete
            case "copiados": Sistema.Copiados.Recarregar(); Js_("ilhota.copiados", Sistema.Copiados.Lista()); break;
            case "copiar": Sistema.Copiados.Copiar(m.GetProperty("id").ToString()); break;
            case "copiadoFixar": Sistema.Copiados.Fixar(m.GetProperty("id").ToString()); break;
            case "copiadoTirar": Sistema.Copiados.Tirar(m.GetProperty("id").ToString()); break;
            case "copiadosLimpar": Sistema.Copiados.Limpar(); break;
            case "mostrarNaPasta":
                {
                    string c = m.GetProperty("caminho").GetString();
                    try { if (gerente.ExploradorLigado) gerente.AbrirPasta(Path.GetDirectoryName(c), new[] { c }); else System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + c + "\""); } catch (Exception e) { Dados.Log("mostrar na pasta: " + e.Message); }
                    break;
                }
            case "arquivosConferir":
                {
                    var l = m.GetProperty("caminhos").EnumerateArray().Select(x => x.GetString()).ToList();
                    EmSegundoPlano(() => { Js_("ilhota.arquivosExistem", l.Where(c => File.Exists(c) || Directory.Exists(c)).ToList()); return Task.CompletedTask; });
                    break;
                }
            case "arrastarArquivo": ArrastarParaFora(m.GetProperty("caminho").GetString()); break;
            // ---------- Parte 2: assistente
            case "assistenteEstado": EmSegundoPlano(async () =>
                { var e = gpt ? await Sistema.CodexAssistente.Estado() : await Sistema.Assistente.Estado(); e["tipo"] = "estado"; Sistema.Assistente.Emitir(ia, e); }); break;
            case "assistenteInstalar": EmSegundoPlano(async () =>
                {
                    Sistema.Assistente.Emitir(ia, new { tipo = "instalando" });
                    var resultado = gpt ? await Sistema.CodexAssistente.Instalar() : await Sistema.Assistente.Instalar();
                    var estado = gpt ? await Sistema.CodexAssistente.Estado() : await Sistema.Assistente.Estado();
                    estado["tipo"] = "estado"; Sistema.Assistente.Emitir(ia, estado);
                    if (!resultado.Item1) Sistema.Assistente.Emitir(ia, new { tipo = "erroLogin", texto = resultado.Item2 });
                }); break;
            case "assistenteEntrar": EmSegundoPlano(async () =>
                {
                    if (gpt) await Sistema.CodexAssistente.Entrar();
                    else
                    {
                        Sistema.Assistente.Emitir(ia, new { tipo = "entrando" });
                        bool ok = await Sistema.Assistente.Entrar();
                        var e = await Sistema.Assistente.Estado(); e["tipo"] = "estado"; Sistema.Assistente.Emitir(ia, e);
                        if (!ok || !(bool)e["logado"]) Sistema.Assistente.Emitir(ia, new { tipo = "erroLogin", texto = "O Claude não confirmou o login. Tente novamente." });
                    }
                }); break;
            case "assistenteExternoEstado":
                Sistema.Assistente.Emitir(ia, new { tipo = "externaEstado", ligada = Sistema.PonteExterna.Habilitada(ia),
                    instalada = (gpt ? Sistema.CodexAssistente.Achar() : Sistema.Assistente.AcharClaude()) != null });
                break;
            case "assistenteExterno":
                {
                    bool ligar = m.GetProperty("ligar").GetBoolean();
                    EmSegundoPlano(async () =>
                    {
                        string msg = await Sistema.PonteExterna.Configurar(ia, ligar);
                        Sistema.Assistente.Emitir(ia, new { tipo = "externa", texto = msg, ligada = Sistema.PonteExterna.Habilitada(ia) });
                    }); break;
                }
            case "assistenteCancelarLogin": if (gpt) EmSegundoPlano(Sistema.CodexAssistente.CancelarLogin); else Sistema.Assistente.CancelarLogin(); break;
            case "assistenteReabrirLogin": if (!gpt) Sistema.Assistente.ReabrirLogin(); break;
            case "assistenteCodigoLogin": if (!gpt) Sistema.Assistente.CodigoLogin(m.GetProperty("codigo").GetString()); break;
            case "assistenteEnviar":
                { string txt = m.GetProperty("texto").GetString(); EmSegundoPlano(() => gpt ? Sistema.CodexAssistente.Enviar(txt) : Sistema.Assistente.Enviar(txt)); break; }
            case "assistenteUso": EmSegundoPlano(async () =>
                { var u = gpt ? await Sistema.CodexAssistente.Uso() : await Sistema.Assistente.Uso(); Sistema.Assistente.Emitir(ia, new { tipo = "uso", uso = u }); }); break;
            case "interacaoResposta":
                {
                    var id = m.GetProperty("id").GetString();
                    var sim = m.GetProperty("sim").GetBoolean();
                    var respostas = m.TryGetProperty("respostas", out var rv) && rv.ValueKind == JsonValueKind.Object
                        ? rv.Deserialize<Dictionary<string, string[]>>() : new Dictionary<string, string[]>();
                    if (!Sistema.Interacoes.Responder(id, sim, respostas))
                        Js_("ilhota.aviso", "Esta solicitação não está mais pendente ou precisa de uma resposta completa.");
                    break;
                }
            case "saltos":
                {
                    string ex = m.GetProperty("exe").GetString();
                    long jn = m.TryGetProperty("janela", out var jv) && long.TryParse(jv.ToString(), out var jl) ? jl : 0;
                    string ap = m.TryGetProperty("app", out var av) ? av.GetString() ?? "" : "";
                    string chave = ex != "" ? ex : "app:" + ap;
                    EmSegundoPlano(() => { Js_("ilhota.saltos", new { exe = ex, chave, listas = Sistema.Saltos.Para(ex, jn, ap) }); return Task.CompletedTask; });
                    break;
                }
            case "saltoAbrir": Sistema.Saltos.Abrir(m.GetProperty("id").GetString()); break;
            case "assistenteParar": if (gpt) EmSegundoPlano(Sistema.CodexAssistente.Parar); else Sistema.Assistente.Parar(); break;
            case "assistenteNovo": if (gpt) Sistema.CodexAssistente.Nova(); else Sistema.Assistente.Nova(); break;
            case "assistenteDesfazer": { string id = m.GetProperty("id").GetString(); EmSegundoPlano(() => { var r = Sistema.Assistente.Desfazer(id); Sistema.Assistente.Emitir(ia, new { tipo = "desfeito", id, texto = r }); return Task.CompletedTask; }); break; }
            case "pratEstado": EmSegundoPlano(() => { Js_("ilhota.prateleira", Sistema.Prateleira.Estado()); return Task.CompletedTask; }); break;
            case "pratGuardar":
                {
                    var l = m.GetProperty("caminhos").EnumerateArray().Select(x => x.GetString()).ToList();
                    EmSegundoPlano(async () => { int n = await Sistema.Prateleira.Guardar(l); Js_("ilhota.prateleira", Sistema.Prateleira.Estado()); if (n < l.Count) Js("window.ilhota && ilhota.aviso('Não consegui copiar " + (l.Count - n) + " para o Drive')"); });
                    break;
                }
            case "pratTirar": { string c = m.GetProperty("caminho").GetString(); EmSegundoPlano(() => { Sistema.Prateleira.Tirar(c); Js_("ilhota.prateleira", Sistema.Prateleira.Estado()); return Task.CompletedTask; }); break; }
            case "pratAbrirPasta": { var pp = Sistema.Prateleira.Pasta(); if (pp != null && gerente.ExploradorLigado) gerente.AbrirPasta(pp); else if (pp != null) try { System.Diagnostics.Process.Start("explorer.exe", "\"" + pp + "\""); } catch { } break; }
            case "agenda":
                {
                    var urls = m.GetProperty("urls").EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                    EmSegundoPlano(async () => Js_("ilhota.agenda", await BaixarAgendas(urls)));
                    break;
                }
            case "escolherImagem": EscolherImagem(); break;
            case "imagemDoArquivo": { string c = m.GetProperty("caminho").GetString(); EmSegundoPlano(() => { ImagemDoArquivo(c); return Task.CompletedTask; }); break; }
            case "recentes": EmSegundoPlano(() => { Js_("ilhota.recentes", Sistema.Indice.Recentes()); return Task.CompletedTask; }); break;
            case "comando": Comando(m.GetProperty("nome").GetString()); break;
            case "controles": EmSegundoPlano(async () => Js_("ilhota.controles", await Controles())); break;
            case "pcOrdem":
                if (m.TryGetProperty("ordem", out var po) && po.TryGetInt32(out int pov)) Sistema.Processos.Ordem = Math.Clamp(pov, 0, 2);
                EmSegundoPlano(() => { Js_("ilhota.pc", Sistema.Processos.Ler()); return Task.CompletedTask; }); gerente.PartesDaMemoria(this); break;
            case "pc": EmSegundoPlano(() => { Js_("ilhota.pc", Sistema.Processos.Ler()); return Task.CompletedTask; }); break;
            case "volume": { int v = m.GetProperty("v").GetInt32(); EmSegundoPlano(() => { Sistema.Som.Volume(v); return Task.CompletedTask; }); break; }
            case "mudo": EmSegundoPlano(() => { Sistema.Som.AlternarMudo(); Js_("ilhota.som", Sistema.Som.Estado()); return Task.CompletedTask; }); break;
            case "saida": { string id = m.GetProperty("id").GetString(); EmSegundoPlano(async () => { Sistema.Som.UsarSaida(id); Js_("ilhota.controles", await Controles()); }); break; }
            case "appVolume": { string id = m.GetProperty("id").GetString(); int v = m.GetProperty("v").GetInt32(); EmSegundoPlano(() => { Sistema.Som.AppVolume(id, v); return Task.CompletedTask; }); break; }
            case "appMudo": { string id = m.GetProperty("id").GetString(); EmSegundoPlano(() => { Sistema.Som.AppMudo(id); Js_("ilhota.somApps", Sistema.Som.Apps()); return Task.CompletedTask; }); break; }
            case "brilho": Brilho(m.GetProperty("i").GetInt32(), m.GetProperty("v").GetInt32()); break;
            case "wifiLista": EmSegundoPlano(async () => Js_("ilhota.wifiLista", await Sistema.WifiRedes.Lista())); break;
            case "wifiConectar":
                {
                    string ssid = m.GetProperty("id").GetString(); bool con = m.GetProperty("conectar").GetBoolean();
                    EmSegundoPlano(async () =>
                    {
                        string r = await Sistema.WifiRedes.Conectar(ssid, con);
                        if (r == "senha") Abrir("ms-availablenetworks:"); // rede nova com senha: digita no painel do Windows
                        Js_("ilhota.wifiResultado", new Dictionary<string, object> { ["id"] = ssid, ["resultado"] = r, ["conectar"] = con });
                        await Task.Delay(1500);
                        Js_("ilhota.wifiLista", await Sistema.WifiRedes.Lista());
                        Js_("ilhota.controles", await Controles());
                    });
                    break;
                }
            case "btProcurar":
                {
                    // rodadas curtas (~2,5 s cada): cada aparelho aparece assim que é achado, como no Windows
                    int vez = ++procuraVez;
                    EmSegundoPlano(() =>
                    {
                        var achados = new List<Dictionary<string, object>>();
                        for (int r = 0; r < 5 && vez == procuraVez; r++)
                        {
                            foreach (var d in Sistema.BtDispositivos.Procurar(2))
                                if (!achados.Any(a => (string)a["id"] == (string)d["id"])) achados.Add(d);
                            if (vez != procuraVez) break;
                            Js_("ilhota.btNovos", new Dictionary<string, object> { ["lista"] = achados, ["procurando"] = r < 4 });
                        }
                        return Task.CompletedTask;
                    });
                    break;
                }
            case "btParar": procuraVez++; break;
            case "btParear":
                {
                    string end = m.GetProperty("id").GetString();
                    EmSegundoPlano(async () =>
                    {
                        Sistema.BtDispositivos.Codigo = c => Js_("ilhota.btCodigo", c);
                        Sistema.BtDispositivos.Depois = () => EmSegundoPlano(async () => { for (int i = 0; i < 3; i++) { await Task.Delay(i == 0 ? 0 : 2500); Js_("ilhota.btLista", await Sistema.BtDispositivos.Lista()); Js_("ilhota.controles", await Controles()); } });
                        bool ok = await Sistema.BtDispositivos.ParearAsync(end);
                        if (!ok && !Sistema.BtDispositivos.Recusou) Abrir("ms-settings-connectabledevices:devicediscovery"); // não deu: a janela de parear do Windows
                        Js_("ilhota.btPareou", new Dictionary<string, object> { ["id"] = end, ["ok"] = ok });
                        if (ok) Js_("ilhota.btLista", await Sistema.BtDispositivos.Lista());
                    });
                    break;
                }
            case "btCodigoResposta": Sistema.BtDispositivos.Responder(m.GetProperty("ok").GetBoolean()); break;
            case "btRemover":
                {
                    string end = m.GetProperty("id").GetString();
                    EmSegundoPlano(async () =>
                    {
                        if (!Sistema.BtDispositivos.Remover(end)) Abrir("ms-settings:bluetooth");
                        await Task.Delay(800);
                        Js_("ilhota.btLista", await Sistema.BtDispositivos.Lista());
                    });
                    break;
                }
            case "btLista": EmSegundoPlano(async () => Js_("ilhota.btLista", await Sistema.BtDispositivos.Lista())); break;
            case "btConectar":
                {
                    string end = m.GetProperty("id").GetString(); bool con = m.GetProperty("conectar").GetBoolean();
                    EmSegundoPlano(async () =>
                    {
                        bool ok = Sistema.BtDispositivos.Conectar(end, con);
                        if (!ok) Abrir("ms-actioncenter:controlcenter/bluetooth"); // não deu: o painel de Bluetooth do Windows faz
                        // o fone leva uns segundos para conectar de verdade: confere algumas vezes
                        for (int i = 0; i < (con ? 4 : 1); i++) { await Task.Delay(con ? 2000 : 1500); Js_("ilhota.btLista", await Sistema.BtDispositivos.Lista()); Js_("ilhota.controles", await Controles()); }
                    });
                    break;
                }
            case "rapido":
                {
                    string nome = m.GetProperty("nome").GetString(); bool ligar = m.GetProperty("ligar").GetBoolean();
                    EmSegundoPlano(async () =>
                    {
                        bool ok = nome switch
                        {
                            "bt" => await Sistema.Rapido.DefinirBluetooth(ligar),
                            "noturno" => Sistema.Rapido.DefinirNoturno(ligar),
                            "silencio" => Sistema.Rapido.DefinirNaoPerturbe(ligar),
                            _ => false
                        };
                        if (!ok) Dados.Log("rápido " + nome + ": não pegou");
                        Js_("ilhota.controles", await Controles());
                    });
                    break;
                }
            case "sair": gerente.Sair(); break;
        }
    }

    // ---------------------------------------------------------------- controles e PC (tudo fora da linha da interface)
    static void EmSegundoPlano(Func<Task> f) => Task.Run(async () => { try { await f(); } catch (Exception e) { Dados.Log("sistema: " + e.Message); } });

    void Js_(string funcao, object dados) => JsDeFora($"window.ilhota && {funcao}({JsonSerializer.Serialize(dados)})");

    static async Task<Dictionary<string, object>> Controles() => new()
    {
        ["som"] = Sistema.Som.Estado(),
        ["saidas"] = Sistema.Som.Saidas(),
        ["apps"] = Sistema.Som.Apps(),
        ["rede"] = Sistema.Rapido.Rede(),
        ["bt"] = await Sistema.Rapido.Bluetooth(),
        ["noturno"] = Sistema.Rapido.Noturno(),
        ["silencio"] = Sistema.Rapido.NaoPerturbe(),
        ["brilho"] = Sistema.Brilho.Listar(),
    };

    // Brilho pelo cabo é lento: aplica só o último valor pedido de cada monitor
    static readonly Dictionary<int, int> brilhoAlvo = new();
    static int brilhoRodando;
    static void Brilho(int i, int v)
    {
        lock (brilhoAlvo) brilhoAlvo[i] = v;
        if (Interlocked.Exchange(ref brilhoRodando, 1) == 1) return;
        Task.Run(() =>
        {
            try
            {
                while (true)
                {
                    KeyValuePair<int, int>[] fila;
                    lock (brilhoAlvo) { fila = brilhoAlvo.ToArray(); brilhoAlvo.Clear(); }
                    if (fila.Length == 0) break;
                    foreach (var kv in fila) Sistema.Brilho.Definir(kv.Key, kv.Value);
                }
            }
            catch (Exception e) { Dados.Log("brilho: " + e.Message); }
            finally { Interlocked.Exchange(ref brilhoRodando, 0); }
        });
    }

    // A página diz onde está a ilha (retângulos arredondados, em pixels de tela). Só isso recebe clique.
    string ultimaFormaJson;
    void Forma(JsonElement m)
    {
        ultimaFormaJson = m.GetRawText();
        // Winding: onde duas partes se cruzam (painel + menu do botão direito, pílula + janelinha) elas SOMAM.
        // Com o padrão (Alternate), o cruzamento virava um buraco e aparecia o que estava atrás da ilha.
        var caminho = new GraphicsPath(FillMode.Winding);
        foreach (var p in m.GetProperty("partes").EnumerateArray())
        {
            float x = p.GetProperty("x").GetSingle(), y = p.GetProperty("y").GetSingle();
            float w = p.GetProperty("w").GetSingle(), h = p.GetProperty("h").GetSingle(), r = p.GetProperty("r").GetSingle();
            // Folga de 3 px: a região só decide o clique; se ela fosse do tamanho exato, cortaria a borda lisa do desenho
            x -= 3; y -= 3; w += 6; h += 6; r += 3;
            if (w < 1 || h < 1) continue;
            float d = Math.Min(r * 2, Math.Min(w, h));
            if (d < 1) { caminho.AddRectangle(new RectangleF(x, y, w, h)); continue; }
            caminho.AddArc(x, y, d, d, 180, 90);
            caminho.AddArc(x + w - d, y, d, d, 270, 90);
            caminho.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            caminho.AddArc(x, y + h - d, d, d, 90, 90);
            caminho.CloseFigure();
        }
        var velha = Region;
        Region = caminho.PointCount > 0 ? new Region(caminho) : new Region(new Rectangle(0, 0, 1, 1));
        velha?.Dispose();
    }

    // O WebView só pode pedir um fundo fino, dentro deste monitor e por trás da forma da Ilhota.
    // Não usa a Region ampliada de clique, nem cria captura de tela/blur por CPU.
    void AtualizarBlurBarra(JsonElement m)
    {
        if (!m.TryGetProperty("ligado", out var ligado) || ligado.ValueKind != JsonValueKind.True)
        { fundoBlur?.Esconder(); return; }
        if (!BlurDisponivel)
        { fundoBlur?.Esconder(); Js("window.ilhota && ilhota.blurFalhou()"); return; }
        // com o painel aberto o blur só volta em Ajustes > Cores, para a ilha mostrar o ajuste na hora
        bool aoVivo = m.TryGetProperty("aoVivo", out var av) && av.ValueKind == JsonValueKind.True;
        if (!Visible || !IsHandleCreated || escondendo || (painelAberto && !aoVivo) || Nativo.IsIconic(Handle))
        { fundoBlur?.Esconder(); return; }
        bool Ler(string k, out int v)
        {
            v = 0;
            return m.TryGetProperty(k, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out v);
        }
        int maxAlt = Math.Min(ClientSize.Height / 3, (int)Math.Ceiling(64 * DeviceDpi / 96.0));
        int maxBorda = (int)Math.Ceiling(200 * DeviceDpi / 96.0);
        string formato = m.TryGetProperty("formato", out var fmt) && fmt.ValueKind == JsonValueKind.String ? fmt.GetString() : "";
        if (formato != "barra" && formato != "ilha" && formato != "integrada")
        { fundoBlur?.Esconder(); return; }
        bool barra = formato == "barra", integrada = formato == "integrada";
        bool baixo = integrada && m.TryGetProperty("baixo", out var bd) && bd.ValueKind == JsonValueKind.True;
        if (!Ler("intensidade", out int intensidade) || intensidade < 1 || intensidade > 100 ||
            !Ler("x", out int x) || !Ler("y", out int y) || !Ler("w", out int w) || !Ler("h", out int h) ||
            !Ler("raio", out int raio) || !Ler("fil", out int fil) ||
            h < 16 || h > maxAlt || y < 0 || (long)y + h > ClientSize.Height ||
            w < 1 || x < -1 || (long)x + w > ClientSize.Width + 2L ||
            raio < 0 || raio > Math.Min(w, h) / 2 + 1 || fil < 0 || fil > h / 2 ||
            (!integrada && fil != 0) || (barra && (raio != 0 || x > 1 || Math.Abs((long)w - ClientSize.Width) > 2)) ||
            ((barra || integrada) && Math.Min(y, ClientSize.Height - y - h) > maxBorda))
        { fundoBlur?.Esconder(); return; }
        try
        {
            // A área da camada é só o desenho, mais as abas da Integrada, limitada ao monitor.
            if (barra) { x = 0; w = ClientSize.Width; } // preserva a precisão da barra já existente
            int esquerda = Math.Max(0, x - fil), direita = Math.Min(ClientSize.Width, x + w + fil);
            if (direita <= esquerda) { fundoBlur?.Esconder(); return; }
            var ret = new Rectangle(PointToScreen(new Point(esquerda, y)), new Size(direita - esquerda, h));
            var recorte = new RecorteBlur(x - esquerda, w, raio, fil, integrada, baixo);
            // Uma janela auxiliar por monitor; a Ilhota permanece acima, capturando os mesmos cliques.
            fundoBlur ??= new FundoBarraBlur(intensidade);
            fundoBlur.Mostrar(Handle, ret, intensidade, recorte);
        }
        catch (Exception e)
        {
            fundoBlur?.Dispose(); fundoBlur = null; blurFalhou = true;
            Dados.Log("blur da ilhota: " + e.Message);
            Js("window.ilhota && ilhota.blurFalhou()");
        }
    }

    // 0.19: visual Vidro. O JS só pede com o painel parado; aqui só entra um retângulo dentro deste monitor.
    // Responde vidroPronto depois do desfoque no lugar: só então o painel fica transparente.
    void AtualizarBlurPainel(JsonElement m)
    {
        if (!m.TryGetProperty("ligado", out var ligado) || ligado.ValueKind != JsonValueKind.True)
        { fundoVidro?.Esconder(); return; }
        if (!BlurDisponivel)
        { fundoVidro?.Esconder(); Js("window.ilhota && ilhota.blurFalhou()"); return; }
        bool Ler(string k, out int v)
        {
            v = 0;
            return m.TryGetProperty(k, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out v);
        }
        if (!painelAberto || !Visible || !IsHandleCreated || escondendo || Nativo.IsIconic(Handle) ||
            !Ler("intensidade", out int intensidade) || intensidade < 1 || intensidade > 100 ||
            !Ler("x", out int x) || !Ler("y", out int y) || !Ler("w", out int w) || !Ler("h", out int h) || !Ler("raio", out int raio) ||
            w < 32 || h < 32 || x < 0 || y < 0 || (long)x + w > ClientSize.Width || (long)y + h > ClientSize.Height ||
            raio < 0 || raio > Math.Min(w, h) / 2)
        { fundoVidro?.Esconder(); return; }
        try
        {
            fundoVidro ??= new FundoBarraBlur(intensidade);
            fundoVidro.Mostrar(Handle, new Rectangle(PointToScreen(new Point(x, y)), new Size(w, h)), intensidade, new RecorteBlur(0, w, raio, 0, false, false));
            Js("window.ilhota && ilhota.vidroPronto && ilhota.vidroPronto()");
        }
        catch (Exception e)
        {
            fundoVidro?.Dispose(); fundoVidro = null; blurFalhou = true;
            Dados.Log("vidro do painel: " + e.Message);
            Js("window.ilhota && ilhota.blurFalhou()");
        }
    }

    // ---------------------------------------------------------------- contraste automático
    // Amostra duas tiras finas DENTRO do fundo visível, longe dos ícones e cantos.
    // Assim funciona na barra de largura inteira, em espaço reservado, sobre apps e com blur.
    // Os pixels não são guardados nem enviados: apenas a mediana de luminosidade chega ao JS.
    bool contrasteFalhou;
    void MedirFundo(JsonElement m)
    {
        if (!pronta || !Visible || !IsHandleCreated || painelAberto || escondendo || Nativo.IsIconic(Handle)) return;
        bool Ler(string k, out int v)
        {
            v = 0;
            return m.TryGetProperty(k, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out v);
        }
        int maxAlt = Math.Min(ClientSize.Height / 3, (int)Math.Ceiling(64 * DeviceDpi / 96.0));
        if (!Ler("pedido", out int pedido) || pedido <= 0 ||
            !Ler("x", out int x) || !Ler("y", out int y) || !Ler("w", out int w) || !Ler("h", out int h) ||
            w < 16 || h < 16 || h > maxAlt || x < -1 || y < 0 ||
            (long)x + w > ClientSize.Width + 1L || (long)y + h > ClientSize.Height) return;

        try
        {
            // Tolerância de um pixel de arredondamento em DPI fracionário.
            var nucleo = Rectangle.Intersect(new Rectangle(x, y, w, h), ClientRectangle);
            if (nucleo.Width < 16 || nucleo.Height < 16) return;
            int margem = Math.Min(nucleo.Height / 2, (nucleo.Width - 8) / 2);
            int recuo = Math.Max(2, (int)Math.Round(3 * DeviceDpi / 96.0));
            int faixa = Math.Max(1, (int)Math.Round(2 * DeviceDpi / 96.0));
            int largura = nucleo.Width - 2 * margem;
            var pontos = new List<double>();
            foreach (int yy in new[] { nucleo.Top + recuo, nucleo.Bottom - recuo - faixa })
            {
                var r = new Rectangle(PointToScreen(new Point(nucleo.Left + margem, yy)), new Size(largura, faixa));
                if (!tela.Bounds.Contains(r)) continue;
                using var bmp = new Bitmap(r.Width, r.Height);
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                int passo = Math.Max(1, r.Width / 160);
                for (int linha = 0; linha < r.Height; linha++)
                    for (int col = passo / 2; col < r.Width; col += passo)
                    {
                        var c = bmp.GetPixel(col, linha);
                        pontos.Add((0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0);
                    }
            }
            if (pontos.Count == 0) return;
            // Mediana rejeita pequenos indicadores, badges e ícones na borda da faixa.
            pontos.Sort();
            double valor = (pontos[(pontos.Count - 1) / 2] + pontos[pontos.Count / 2]) / 2;
            contrasteFalhou = false;
            Js($"window.ilhota && ilhota.fundoAtras && ilhota.fundoAtras({valor.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)}, {pedido})");
        }
        catch (Exception e)
        {
            // Uma transição de monitor/desktop pode falhar temporariamente. Não desliga a leitura.
            if (!contrasteFalhou) Dados.Log("contraste: " + e.Message);
            contrasteFalhou = true;
        }
    }

    // ---------------------------------------------------------------- reserva do topo (janelas maximizadas começam abaixo da ilha)
    Nativo.APPBARDATA NovaBarra() { var d = new Nativo.APPBARDATA(); d.cbSize = Marshal.SizeOf(d); d.hWnd = Handle; return d; }

    void RegistrarAppBar()
    {
        try { var d = NovaBarra(); d.uCallbackMessage = MSG_APPBAR; appbar = Nativo.SHAppBarMessage(0 /* ABM_NEW */, ref d) != IntPtr.Zero; if (!appbar) Dados.Log("reserva: o Windows recusou registrar a barra (vou tentar de novo)"); }
        catch (Exception e) { Dados.Log("appbar: " + e.Message); }
    }

    void Reservar()
    {
        if (!appbar) return;
        try
        {
            var b = tela.Bounds;
            var d = NovaBarra(); d.uEdge = Embaixo ? 3u : 1u; // embaixo ou topo
            int px = Math.Max(0, reserva);
            d.rc.L = b.Left; d.rc.R = b.Right;
            if (Embaixo) { d.rc.B = b.Bottom; d.rc.T = b.Bottom - px; } else { d.rc.T = b.Top; d.rc.B = b.Top + px; }
            Nativo.SHAppBarMessage(2 /* ABM_QUERYPOS */, ref d);
            if (Embaixo) d.rc.T = d.rc.B - px; else d.rc.B = d.rc.T + px;
            Nativo.SHAppBarMessage(3 /* ABM_SETPOS */, ref d);
        }
        catch (Exception e) { Dados.Log("reserva: " + e.Message); }
    }

    void TirarAppBar()
    {
        if (!appbar) return;
        try { var d = NovaBarra(); Nativo.SHAppBarMessage(1 /* ABM_REMOVE */, ref d); } catch { }
        appbar = false;
    }

    // ---------------------------------------------------------------- chamados pelo Gerente
    public string Monitor => tela.DeviceName;
    // Ajustes > Teclado e início: abrir junto com o Windows (o mesmo registro que o instalador cria)
    const string RUN = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static bool ComWindows() { try { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RUN); return k?.GetValue("Ilhota") != null; } catch { return false; } }
    static void DefinirComWindows(bool ligado)
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RUN);
            if (ligado) k.SetValue("Ilhota", "\"" + Application.ExecutablePath + "\" --logon");
            else k.DeleteValue("Ilhota", false);
            if (ligado) Inicio.Garantir(); else Inicio.Tirar();
            Dados.Log("abrir com o Windows: " + (ligado ? "ligado" : "desligado"));
        }
        catch (Exception e) { Dados.Log("abrir com o Windows: " + e.Message); }
    }

    // ---------------------------------------------------------------- miniaturas (várias janelas do mesmo app)
    // O Windows desenha uma miniatura AO VIVO de cada janela por cima da ilha, no lugar que a página pede
    // (o mesmo recurso que a barra do Windows usa ao passar o mouse nos apps).
    [StructLayout(LayoutKind.Sequential)] struct DWM_THUMBNAIL_PROPERTIES { public uint dwFlags; public Nativo.RECT rcDestination, rcSource; public byte opacity; public int fVisible, fSourceClientAreaOnly; }
    [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES p);
    [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out Size tam);
    readonly List<IntPtr> miniaturas = new();
    void Miniaturas(JsonElement m)
    {
        foreach (var t in miniaturas) DwmUnregisterThumbnail(t);
        miniaturas.Clear();
        if (!m.TryGetProperty("itens", out var itens)) return;
        foreach (var it in itens.EnumerateArray())
        {
            try
            {
                var src = new IntPtr(long.Parse(it.GetProperty("id").GetString()));
                if (DwmRegisterThumbnail(Handle, src, out var th) != 0) continue;
                miniaturas.Add(th);
                int x = (int)it.GetProperty("x").GetDouble(), y = (int)it.GetProperty("y").GetDouble(), w = (int)it.GetProperty("w").GetDouble(), h = (int)it.GetProperty("h").GetDouble();
                // cabe no quadro sem deformar, centralizada
                if (DwmQueryThumbnailSourceSize(th, out var tam) == 0 && tam.Width > 0 && tam.Height > 0)
                {
                    double esc = Math.Min((double)w / tam.Width, (double)h / tam.Height);
                    int nw = (int)(tam.Width * esc), nh = (int)(tam.Height * esc);
                    x += (w - nw) / 2; y += (h - nh) / 2; w = nw; h = nh;
                }
                var p = new DWM_THUMBNAIL_PROPERTIES { dwFlags = 0x1 | 0x8 | 0x4 | 0x10 /* destino, visível, opacidade, só a área do app */, rcDestination = new Nativo.RECT { L = x, T = y, R = x + w, B = y + h }, opacity = 255, fVisible = 1, fSourceClientAreaOnly = 0 };
                DwmUpdateThumbnailProperties(th, ref p);
            }
            catch (Exception e) { Dados.Log("miniatura: " + e.Message); }
        }
    }

    // A área livre do monitor tem que descontar a reserva; se o Windows "esqueceu", refaz (e anota)
    int reservasRefeitas;
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint acao, uint p, ref Nativo.RECT r, uint f);
    string barraWinMandada = "";
    public void MandarBarraWindows()
    {
        if (!pronta) return;
        var bw = Barra.Espessura(tela.Bounds); string s = bw.cima + "," + bw.baixo;
        if (s == barraWinMandada) return;
        barraWinMandada = s; Js($"window.ilhota && ilhota.barraWindows && ilhota.barraWindows({bw.cima},{bw.baixo})");
    }
    public void ConferirReserva()
    {
        MandarBarraWindows();
        if ((reserva <= 0 && reservaDock <= 0) || escondendo) return;
        try
        {
            if (AreaCerta()) return;
            if (reservasRefeitas++ < 30) Dados.Log($"reserva: área livre errada em {tela.DeviceName}, ajustando");
            // sem tirar e pôr a barra de novo (isso fazia as janelas maximizadas subirem e descerem)
            if (!appbar && reserva > 0) { RegistrarAppBar(); Reservar(); }
            if (!AreaCerta()) DefinirArea();
            AjustarMaximizadas();
        }
        catch { }
    }
    public bool Pronta => pronta && Visible;
    int anotadas;
    public Rectangle Retangulo => tela.Bounds;
    // o espaço dos apps neste monitor (sem a ilha, a dock e a barra)
    public Rectangle Area => Screen.AllScreens.FirstOrDefault(t => t.DeviceName == tela.DeviceName)?.WorkingArea ?? tela.WorkingArea;
    public void TomarFoco() { painelAberto = true; Activate(); Nativo.SetForegroundWindow(Handle); try { ctl.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { } }
    public bool AreaCertaPublica() => (reserva <= 0 && reservaDock <= 0) || AreaCerta();
    bool AreaCerta()
    {
        var t = Screen.FromHandle(Handle); var w = t.WorkingArea; var b = t.Bounds;
        // confere as duas bordas: a nossa (com a reserva) e a outra (livre — sobra de reserva antiga conta como errada;
        // diferença grande, mais de 200 px, é de outro programa e não é com a gente)
        bool cimaNossa = EmCima > 0, baixoNossa = EmBaixo > 0;
        var bw = Barra.Espessura(b); int cimaEsp = b.Top + bw.cima, baixoEsp = b.Bottom - bw.baixo; // com a barra do Windows mantida, ela também ocupa
        // a nossa: nem menos (o app passaria por baixo) nem mais (sobra de um tamanho antigo); muito mais é de outro programa
        bool cimaOk = cimaNossa ? Math.Abs(w.Top - cimaEsp - EmCima) <= 2 || w.Top > cimaEsp + EmCima + 200 : Math.Abs(w.Top - cimaEsp) <= 2 || w.Top > cimaEsp + 200;
        bool baixoOk = baixoNossa ? Math.Abs(w.Bottom - baixoEsp + EmBaixo) <= 2 || w.Bottom < baixoEsp - EmBaixo - 200 : Math.Abs(w.Bottom - baixoEsp) <= 2 || w.Bottom < baixoEsp - 200;
        return cimaOk && baixoOk;
    }
    delegate bool AoEnumerar(IntPtr h, IntPtr l); // tipo próprio: o Windows não aceita Func<> aqui (o encaixe nunca rodava)
    [DllImport("user32.dll")] static extern bool EnumWindows(AoEnumerar f, IntPtr l);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Nativo.RECT r);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
    public void AjustarMaximizadas()
    {
        try
        {
            var t = Screen.FromHandle(Handle); var w = t.WorkingArea; int n = 0;
            uint nosso = (uint)Environment.ProcessId;
            EnumWindows((h, _) =>
            {
                if (!IsWindowVisible(h) || !Nativo.IsZoomed(h)) return true;
                GetWindowThreadProcessId(h, out uint pid); if (pid == nosso) return true;
                if (Screen.FromHandle(h).DeviceName != t.DeviceName || !GetWindowRect(h, out var r)) return true;
                int borda = Math.Max(0, w.Left - r.L); // janelas maximizadas passam um pouco da área (a borda invisível)
                int topo = w.Top - borda, baixo = w.Bottom + borda;
                if (Math.Abs(r.T - topo) <= 1 && Math.Abs(r.B - baixo) <= 1) return true; // já está certa
                bool foi = SetWindowPos(h, IntPtr.Zero, r.L, topo, r.R - r.L, baixo - topo, 0x0004 | 0x0010 | 0x0200 /* sem mexer na ordem, sem ativar, sem dono */);
                int erro = Marshal.GetLastWin32Error();
                if (reservasRefeitas++ < 60) { var tt = new System.Text.StringBuilder(80); GetWindowText(h, tt, 80); Dados.Log($"reserva: encaixar \"{tt}\" em {t.DeviceName}: " + (foi ? "ok" : "não deu (" + erro + ")")); }
                n++;
                return true;
            }, IntPtr.Zero);
            if (n > 0 && reservasRefeitas++ < 40) Dados.Log($"reserva: {n} janela(s) maximizada(s) encaixada(s) em {t.DeviceName}");
        }
        catch (Exception e) { Dados.Log("reserva (encaixar): " + e.Message); }
    }
    // Plano B: o Windows registrou a barra mas não recalculou a área livre (com a bandeja ligada): a ilha diz direto
    void DefinirArea()
    {
        var t = Screen.FromHandle(Handle); var w = t.WorkingArea; var b = t.Bounds;
        // 0.14.4: as DUAS bordas vêm da tela inteira (antes a outra borda era copiada da área atual e uma reserva
        // antiga — de quando a ilha morava do outro lado — ficava grudada até voltar e escolher outra opção)
        var bw = Barra.Espessura(b); // barra do Windows mantida: a área livre também fica fora dela
        var r = new Nativo.RECT { L = w.Left, R = w.Right, T = b.Top + bw.cima + EmCima, B = b.Bottom - bw.baixo - EmBaixo };
        // sem avisar todo mundo (o aviso fazia a barra do Windows reaparecer); os maximizados se ajustam assim mesmo
        bool ok = SystemParametersInfo(0x002F /* SPI_SETWORKAREA */, 0, ref r, 0);
        // 0.14.9: avisa só a área de trabalho (não todo mundo: isso fazia a barra do Windows reaparecer) para ela
        // arrumar os atalhos dentro da área livre, sem nenhum embaixo da faixa reservada
        try
        {
            var progman = Nativo.FindWindow("Progman", null);
            if (progman != IntPtr.Zero) Nativo.SendMessageTimeout(progman, 0x001A /* WM_SETTINGCHANGE */, new IntPtr(0x2F), IntPtr.Zero, 0x2, 300, out _);
            var ww = IntPtr.Zero;
            while ((ww = Nativo.FindWindowEx(IntPtr.Zero, ww, "WorkerW", null)) != IntPtr.Zero)
                if (Nativo.FindWindowEx(ww, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) Nativo.SendMessageTimeout(ww, 0x001A, new IntPtr(0x2F), IntPtr.Zero, 0x2, 300, out _);
        }
        catch { }
        // garante a barra do Windows escondida depois do ajuste
        var tb = new System.Windows.Forms.Timer { Interval = 300 }; tb.Tick += (s4, e4) => { tb.Stop(); tb.Dispose(); try { Barra.Esconder(); } catch { } }; tb.Start();
        if (reservasRefeitas < 32) Dados.Log($"reserva: área livre definida direto em {t.DeviceName} ({r.T}..{r.B}): {ok}");
    }
    public void RefazerReserva() { TirarAppBar(); if (reserva > 0) { RegistrarAppBar(); Reservar(); } barraDock?.Reservar(tela.Bounds, reservaDock); }
    // ---------------------------------------------------------------- 0.9: agenda (link iCal do Google ou do Outlook)
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(20) };
    static async Task<List<Dictionary<string, object>>> BaixarAgendas(List<string> urls)
    {
        var r = new List<Dictionary<string, object>>();
        foreach (var u0 in urls)
        {
            string u = u0.Trim(); if (u.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) u = "https://" + u[9..];
            try
            {
                var t = await http.GetStringAsync(u);
                if (!t.Contains("BEGIN:VCALENDAR")) { r.Add(new() { ["url"] = u0, ["erro"] = "O link não é de uma agenda (iCal)." }); continue; }
                r.Add(new() { ["url"] = u0, ["texto"] = t });
                Dados.Log($"agenda: {t.Length / 1024} KB");
            }
            catch (Exception e) { Dados.Log("agenda: " + e.Message); r.Add(new() { ["url"] = u0, ["erro"] = "Não consegui baixar a agenda." }); }
        }
        return r;
    }

    // ---------------------------------------------------------------- 0.9: arquivos (Prateleira)
    // Soltar arquivos na ilha: guarda na Prateleira. A página só vê o nome; o caminho vem daqui.
    Point ultimoArrasto; string[] ultimosSoltos = Array.Empty<string>();
    void LigarSoltar()
    {
        AllowDrop = true;
        DragEnter += (s, e) =>
        {
            bool arq = e.Data?.GetDataPresent(DataFormats.FileDrop) == true;
            e.Effect = arq ? DragDropEffects.Link : DragDropEffects.None;
            if (arq) Js("window.ilhota && ilhota.recebendo && ilhota.recebendo(true)");
        };
        DragOver += (s, e) => { var p = PointToClient(new Point(e.X, e.Y)); if (p != ultimoArrasto) { ultimoArrasto = p; Js($"window.ilhota && ilhota.arrastando({p.X},{p.Y})"); } };
        DragLeave += (s, e) => { Js("window.ilhota && ilhota.arrastando(null)"); };
        DragLeave += (s, e) => Js("window.ilhota && ilhota.recebendo && ilhota.recebendo(false)");
        DragDrop += (s, e) =>
        {
            Js("window.ilhota && ilhota.recebendo && ilhota.recebendo(false)");
            if (e.Data?.GetData(DataFormats.FileDrop) is not string[] caminhos) return;
            var l = caminhos.Select(c =>
            {
                long tam = 0; bool pasta = Directory.Exists(c);
                try { if (!pasta) tam = new FileInfo(c).Length; } catch { }
                return new Dictionary<string, object> { ["caminho"] = c, ["nome"] = Path.GetFileName(c.TrimEnd('\\')), ["tam"] = tam, ["pasta"] = pasta, ["onde"] = Path.GetFileName(Path.GetDirectoryName(c.TrimEnd('\\')) ?? "") };
            }).ToList();
            Dados.Log($"prateleira: {l.Count} arquivo(s) solto(s)");
            ultimosSoltos = caminhos; var onde = PointToClient(new Point(e.X, e.Y));
            JsDeFora($"window.ilhota && ilhota.arquivosSoltos({JsonSerializer.Serialize(l)},{onde.X},{onde.Y})");
        };
    }

    // Arrastar da Prateleira para fora (pasta, e-mail, WhatsApp…): o Windows faz o arrasto com o arquivo de verdade
    void ArrastarParaFora(string caminho)
    {
        if (!File.Exists(caminho) && !Directory.Exists(caminho)) return;
        BeginInvoke(() =>
        {
            try
            {
                SoltarBotao(); Nativo.ReleaseCapture();
                var d = new DataObject(DataFormats.FileDrop, new[] { caminho });
                DoDragDrop(d, DragDropEffects.Copy | DragDropEffects.Link | DragDropEffects.Move);
            }
            catch (Exception e) { Dados.Log("arrastar para fora: " + e.Message); }
        });
    }

    // ---------------------------------------------------------------- 0.9: imagem do lembrete
    void EscolherImagem()
    {
        BeginInvoke(() =>
        {
            try
            {
                using var dlg = new OpenFileDialog { Title = "Imagem do lembrete", Filter = "Imagens|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp" };
                SegurarParaMenu();
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                ImagemDoArquivo(dlg.FileName);
            }
            catch (Exception e) { Dados.Log("imagem do lembrete: " + e.Message); }
        });
    }

    // imagem pequena (200 px) para o lembrete: escolhida na janela do Windows ou arrastada para a ilha
    void ImagemDoArquivo(string caminho)
    {
            try
            {
                using var img = Image.FromFile(caminho);
                double esc = Math.Min(1, 200.0 / Math.Max(img.Width, img.Height));
                using var b = new Bitmap(Math.Max(1, (int)(img.Width * esc)), Math.Max(1, (int)(img.Height * esc)));
                using (var g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(img, 0, 0, b.Width, b.Height); }
                using var ms = new MemoryStream(); b.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
                Js_("ilhota.imagemEscolhida", "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray()));
            }
            catch (Exception e) { Dados.Log("imagem do lembrete: " + e.Message); }
    }

    public uint PidNavegador { get { try { return web?.BrowserProcessId ?? 0; } catch { return 0; } } }

    // Chamado a cada segundo: se algo minimizou ou tirou a ilha do Alt+Tab-proof, arruma
    public void Conferir()
    {
        if (!IsHandleCreated || escondendo || !Visible) return;
        Nativo.SoFerramenta(Handle);
        if (Nativo.IsIconic(Handle)) { Nativo.ShowWindow(Handle, 4); Posicionar(); }
        // continua por cima de tudo (sem roubar o foco) — menos quando há um menu ou janelinha "por cima" de outro app
        // na frente (menu do botão direito, opções do Lightshot): esses têm que ficar por cima da ilha.
        // Com o painel aberto não mexe (o site embutido — Spotify, WhatsApp… — é uma janela "filha" que fica por cima da ilha;
        // a 0.5.15/16 punha a ilha por cima dela e o site sumia).
        if (!painelAberto && !segurandoMenu && !MenuNaFrente())
            Nativo.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); // sem SWP_NOOWNERZORDER: as janelas filhas sobem junto
    }

    bool escondendo;
    public void TelaCheia(bool cheia)
    {
        if (cheia == escondendo) return;
        escondendo = cheia;
        if (cheia)
        {
            EsconderBlur();
            Js("window.ilhota && ilhota.esconder(true)");
            // espera a ilha subir (0,3 s) e some com a janela: nada nosso fica por cima do jogo
            var t = new System.Windows.Forms.Timer { Interval = 320 };
            t.Tick += (s, e) => { t.Stop(); t.Dispose(); if (escondendo) { Visible = false; try { web.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low; } catch { } } };
            t.Start();
        }
        else
        {
            try { web.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal; } catch { }
            Visible = true;
            // 0.14.9: ao reaparecer, reaplica a última área de clique (depois de sumir e voltar ela podia ficar a janela
            // inteira — a ilha "tapava" a área de trabalho até o Win+D)
            if (ultimaFormaJson != null) try { Forma(JsonDocument.Parse(ultimaFormaJson).RootElement); } catch { }
            Js("window.ilhota && ilhota.esconder(false)");
        }
    }

    // Ponteiro na tela (pixels físicos). Só conta quando está neste monitor e na parte de cima; a página decide se os olhos olham.
    public void Ponteiro(Point p)
    {
        if (!pronta || !Visible) return;
        bool agora = tela.Bounds.Contains(p); // a janela tem 1 px a menos que o monitor: a última linha também é daqui (é onde o mouse encosta)
        if (agora) Js($"window.ilhota && ilhota.ponteiro({p.X - Left},{p.Y - Top})");
        else if (perto) Js("window.ilhota && ilhota.ponteiro(null)");
        perto = agora;
    }

    // ---------------------------------------------------------------- busca
    public void AbrirBusca()
    {
        if (!Visible || !pronta) return; // tela cheia neste monitor: a tecla Windows não abre nada
        painelAberto = true;
        Activate(); Nativo.SetForegroundWindow(Handle);
        try { ctl.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { }
        Js("window.ilhota && ilhota.busca()");
    }

    // Comandos da busca (abrem coisas do Windows)
    void Comando(string nome)
    {
        string alvo = nome switch
        {
            "configuracoes" => "ms-settings:",
            "explorador" => "explorer.exe",
            "tarefas" => "taskmgr.exe",
            "lixeira" => "shell:RecycleBinFolder",
            "painel" => "control.exe",
            "downloads" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            "documentos" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            _ => null,
        };
        if (nome is "bloquear" or "suspender" or "reiniciar" or "desligar") { Energia(nome); return; }
        if (gerente.ExploradorLigado && nome is "explorador" or "downloads" or "documentos" && gerente.ExploradorLigado) { gerente.AbrirPasta(alvo == "explorer.exe" ? null : alvo); return; }
        if (nome == "areaTrabalho") { Sistema.Janelas.AreaDeTrabalho(); return; }
        if (alvo == null) return;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(alvo.StartsWith("shell:") ? "explorer.exe" : alvo, alvo.StartsWith("shell:") ? alvo : "") { UseShellExecute = true }); }
        catch (Exception e) { Dados.Log("comando " + nome + ": " + e.Message); }
    }

    // ---------------------------------------------------------------- energia
    void Energia(string acao)
    {
        try
        {
            switch (acao)
            {
                case "bloquear": Nativo.LockWorkStation(); break;
                case "suspender": Nativo.SetSuspendState(false, false, false); break;
                case "reiniciar": Barra.ParaDesligar(); Desligar("/r /t 0"); break;
                case "desligar": Barra.ParaDesligar(); Desligar("/s /t 0"); break;
            }
        }
        catch (Exception e) { Dados.Log("energia " + acao + ": " + e.Message); }
    }

    static void Desligar(string args) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("shutdown", args) { CreateNoWindow = true, UseShellExecute = false });

    // ---------------------------------------------------------------- mouse e janela
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);
    static readonly uint pedeBusca = RegisterWindowMessage("Ilhota.AbrirBusca"); // do ajudante: tecla Windows com um programa de administrador na frente
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == pedeBusca) { gerente.AbrirBusca(); return; }
        // Voltou da suspensão: depois de uns segundos, confere o lugar e a reserva do topo
        if (m.Msg == 0x0218 && (m.WParam.ToInt32() == 7 || m.WParam.ToInt32() == 0x12))
        {
            Dados.Log("o PC voltou da suspensão");
            var t = new System.Windows.Forms.Timer { Interval = 4000 };
            t.Tick += (s, e) => { t.Stop(); t.Dispose(); try { Posicionar(); RefazerReserva(); Barra.Esconder(); } catch (Exception x) { Dados.Log("voltar da suspensão: " + x.Message); } };
            t.Start();
        }
        // Win+D / Win+M / "minimizar tudo": a ilha não minimiza (ela é como a barra do Windows)
        if (m.Msg == 0x0112 && (m.WParam.ToInt64() & 0xFFF0) == 0xF020) { m.Result = IntPtr.Zero; return; } // SC_MINIMIZE
        if (m.Msg == 0x0005 && m.WParam.ToInt32() == 1) // WM_SIZE minimizada
        {
            base.WndProc(ref m);
            BeginInvoke(() => { Nativo.ShowWindow(Handle, 4 /* SW_SHOWNOACTIVATE */); Posicionar(); });
            return;
        }
        if (m.Msg == msgBarraRecriada && msgBarraRecriada != 0 && DateTime.Now < Sistema.Bandeja.IgnorarBarraRecriadaAte)
        {
            // Foi a própria Ilhota (bandeja) que avisou: o Explorer pode ter esquecido a reserva do topo, então refaz em silêncio
            RefazerReserva();
            base.WndProc(ref m); return;
        }
        if (m.Msg == msgBarraRecriada && msgBarraRecriada != 0)
        {
            // O Explorer reiniciou: a reserva do topo sumiu e a barra voltou. Refaz as duas coisas.
            Dados.Log("Explorer reiniciou: refazendo a reserva e escondendo a barra");
            appbar = false; if (reserva > 0) { RegistrarAppBar(); Reservar(); } barraDock?.Esquecer(); barraDock?.Reservar(tela.Bounds, reservaDock); Barra.Esconder();
        }
        if (Mouse(ref m)) return;
        if (m.Msg == MSG_APPBAR && m.WParam.ToInt32() == 1) { Reservar(); return; } // ABN_POSCHANGED
        base.WndProc(ref m);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        SoltarBotao();
        if (!painelAberto || segurandoMenu) return;
        // Clicou dentro do WhatsApp/YouTube Music embutido: não é "fora"
        // Clicar na área de trabalho às vezes deixa "ninguém" na frente por um instante: confere de novo algumas vezes
        // (antes "ninguém" contava como nosso, a ilha não fechava e depois nem clicar num app fechava)
        int tentativas = 0;
        var t = new System.Windows.Forms.Timer { Interval = 80 };
        t.Tick += (s, a) =>
        {
            var fg = Nativo.GetForegroundWindow();
            if (fg == IntPtr.Zero && ++tentativas < 6) { t.Interval = 120; return; }
            t.Stop(); t.Dispose();
            if (ContainsFocus || (fg != IntPtr.Zero && EhNosso(fg))) return;
            ForaDeFoco();
        };
        t.Start();
    }

    // A janela da frente é nossa? (a ilha, um site embutido, ou o navegador interno abrindo) — então não é "clicar fora"
    public bool EhNosso(IntPtr f)
    {
        if (gerente.EhExplorador(f)) return false; // é nosso programa, mas é uma janela como as outras
        if (f == IntPtr.Zero || f == Handle || gerente.EhSite(f)) return true;
        Nativo.GetWindowThreadProcessId(f, out uint pid);
        if (pid == Environment.ProcessId) return true;
        try { using var p = System.Diagnostics.Process.GetProcessById((int)pid); return p.ProcessName.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase); } catch { return false; }
    }

    public static DateTime IgnorarFocoAte = DateTime.MinValue;

    // Botão direito num ícone da bandeja: o menu do app abre e a caixa da bandeja continua aberta.
    // Quando o menu fecha: se o app abriu uma janela, a caixa fecha; senão a ilha volta a ter o foco
    // (para clicar fora continuar fechando).
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    bool MenuNaFrente()
    {
        var menu = FindWindow("#32768", null);
        if (menu != IntPtr.Zero && IsWindowVisible(menu)) return true;
        var fg = Nativo.GetForegroundWindow();
        if (fg == IntPtr.Zero || EhNosso(fg)) return false;
        return (Nativo.GetWindowLongPtr(fg, -20).ToInt64() & 0x8) != 0; // WS_EX_TOPMOST
    }

    bool segurandoMenu;
    uint pidDoMenu;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    // Enquanto o menu do app (ou qualquer janela dele) estiver na frente, a caixa fica aberta. Quando sai:
    // se a frente voltou para a ilha, continua; se foi para outra coisa (escolheu algo, clicou fora), a caixa fecha.
    // Nunca puxa o foco de volta (isso fechava o menu de alguns apps, como o Claude).
    // Cada clique com o botão direito começa uma "segurada" nova. Antes, a segurada de um clique antigo acabava no meio da
    // nova e soltava a caixa (por isso recolhia depois de 2, 7, 12, 21 cliques, sem padrão).
    int geracaoMenu;
    void SegurarParaMenu()
    {
        segurandoMenu = true;
        int minha = ++geracaoMenu;
        int passos = 0;
        var t = new System.Windows.Forms.Timer { Interval = 150 };
        t.Tick += (s, e) =>
        {
            passos++;
            if (minha != geracaoMenu) { t.Stop(); t.Dispose(); return; } // outro clique já assumiu
            var menu = FindWindow("#32768", null);
            bool menuAberto = menu != IntPtr.Zero && IsWindowVisible(menu);
            var fg = Nativo.GetForegroundWindow();
            GetWindowThreadProcessId(fg, out uint pidFrente);
            bool doApp = pidDoMenu != 0 && pidFrente == pidDoMenu;
            if (passos < 8 || menuAberto || ((doApp || MenuNaFrente()) && passos < 400)) return; // dá tempo do menu aparecer; segura até 1 min com o app na frente
            t.Stop(); t.Dispose();
            segurandoMenu = false;
            if (!EhNosso(fg)) Js("window.ilhota && ilhota.foraDeFoco()");
        };
        t.Start();
    }

    public void ForaDeFoco() {
        if (DateTime.Now < IgnorarFocoAte) { BeginInvoke(() => { Activate(); Nativo.SetForegroundWindow(Handle); }); return; } if (painelAberto) Js("window.ilhota && ilhota.foraDeFoco()"); }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        EsconderBlur();
        try { if (ctl != null) ctl.Bounds = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height); } catch { }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible) EsconderBlur();
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        EsconderBlur();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        fundoBlur?.Dispose(); fundoBlur = null; fundoVidro?.Dispose(); fundoVidro = null; SoltarFaixas(); SoltarPapeis();
        base.OnHandleDestroyed(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        fundoBlur?.Dispose(); fundoBlur = null; fundoVidro?.Dispose(); fundoVidro = null; SoltarFaixas(); SoltarPapeis();
        TirarAppBar(); barraDock?.Tirar();
        base.OnFormClosed(e);
        gerente.JanelaFechada(this);
    }

    // Botão apertado que nunca "soltou" para a página (o clique foi parar em outra janela quando o menu abriu):
    // a página achava que o botão direito continuava apertado. Solta de mentirinha.
    int botaoApertado; Point ultimoPonto;
    void SoltarBotao()
    {
        if (botaoApertado == 0 || ctl == null) return;
        int up = botaoApertado + 1; botaoApertado = 0;
        try { ctl.SendMouseInput((CoreWebView2MouseEventKind)up, 0, 0, ultimoPonto); } catch { }
    }

    // Com a composição, o mouse não chega sozinho na página: repassa cada evento para o WebView2.
    bool Mouse(ref Message m)
    {
        int msg = m.Msg;
        if (ctl == null) return false;
        if (msg == 0x215 && m.LParam != Handle) SoltarBotao(); // WM_CAPTURECHANGED: perdeu o mouse com o botão apertado
        if (msg == 0x20 && (m.LParam.ToInt64() & 0xFFFF) == 1 && cursorAtual != IntPtr.Zero) { Nativo.SetCursor(cursorAtual); m.Result = (IntPtr)1; return true; } // WM_SETCURSOR
        if (msg == 0x2A3) { rastreando = false; ctl.SendMouseInput(CoreWebView2MouseEventKind.Leave, 0, 0, Point.Empty); return true; } // WM_MOUSELEAVE
        if (msg < 0x200 || msg > 0x20E) return false;
        long w = m.WParam.ToInt64(), l = m.LParam.ToInt64();
        var p = new Point((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF));
        bool roda = msg == 0x20A || msg == 0x20E;
        if (roda) p = PointToClient(p); // a roda do mouse vem em coordenada da tela
        uint dados = (roda || msg == 0x20B || msg == 0x20C || msg == 0x20D) ? (uint)((w >> 16) & 0xFFFF) : 0u;
        if (roda) dados = (uint)(short)dados;
        if (msg == 0x200 && !rastreando)
        {
            var t = new Nativo.TRACKMOUSEEVENT { cbSize = Marshal.SizeOf<Nativo.TRACKMOUSEEVENT>(), dwFlags = 2, hwnd = Handle };
            Nativo.TrackMouseEvent(ref t); rastreando = true;
        }
        if (msg == 0x201 || msg == 0x204 || msg == 0x207)
        {
            botaoApertado = msg; ultimoPonto = p;
            Nativo.SetCapture(Handle);
            if (!ContainsFocus) Activate();
            try { ctl.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { }
        }
        if (msg == 0x202 || msg == 0x205 || msg == 0x208) { botaoApertado = 0; Nativo.ReleaseCapture(); }
        try { ctl.SendMouseInput((CoreWebView2MouseEventKind)msg, (CoreWebView2MouseEventVirtualKeys)(w & 0xFFFF), dados, p); } catch { }
        m.Result = IntPtr.Zero;
        return true;
    }
}
