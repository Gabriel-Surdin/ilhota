// O Gerente cuida das ilhas: uma janela por monitor, todas usando o mesmo navegador interno (economiza memória).
// Também é quem esconde a barra, confere tela cheia, avisa os olhinhos onde está o ponteiro
// e recria as ilhas quando um monitor é ligado, desligado ou muda de resolução.
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace Ilhota;

sealed partial class Gerente : ApplicationContext
{
    readonly List<Janela> janelas = new();
    readonly Dictionary<string, Site> sites = new();
    readonly System.Windows.Forms.Timer relogio = new() { Interval = 1000 };
    readonly System.Windows.Forms.Timer ponteiro = new() { Interval = 50 };
    readonly System.Windows.Forms.Timer cheia = new() { Interval = 400 };
    Task<CoreWebView2Environment> ambiente;
    bool saindo, telaCheia;
    Point ultimoPonteiro = new(int.MinValue, int.MinValue);
    public bool Recriando { get; private set; }

    public Gerente()
    {
        Barra.Esconder();
        CriarJanelas();
        // Prateleira > Copiados: ouve a área de transferência e manda a lista para todas as ilhas
        Sistema.Assistente.ParaPagina = o => MandarAssistente("claude", o);
        Sistema.Assistente.ParaChatGPT = o => MandarAssistente("chatgpt", o);
        Sistema.Interacoes.Mudou = () => contexto?.Post(_ =>
        {
            if (!saindo) Todas("window.ilhota && ilhota.interacoes(" + JsonSerializer.Serialize(Sistema.Interacoes.Estado()) + ")");
        }, null);
        Sistema.Assistente.PerguntarPagina = js => janelas.FirstOrDefault()?.Avaliar(js) ?? Task.FromResult("");
        Sistema.Prateleira.Mudou += () => Todas("window.ilhota && ilhota.prateleira && ilhota.prateleira(" + JsonSerializer.Serialize(Sistema.Prateleira.Estado()) + ")");
        Sistema.Copiados.Mudou = () => Todas("window.ilhota && ilhota.copiados && ilhota.copiados(" + JsonSerializer.Serialize(Sistema.Copiados.Lista()) + ")");
        Sistema.Copiados.Iniciar();
        Sistema.PonteExterna.Ligar();
        Sistema.Jogos.Comecar(Todas, () => telaCheia);
        relogio.Tick += (s, e) => Tique();
        relogio.Start();
        ponteiro.Tick += (s, e) => Ponteiro();
        ponteiro.Start();
        cheia.Tick += (s, e) => { Barra.Conferir(); ConferirTelaCheia(); ConferirFaixas(); };
        cheia.Start();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += MonitoresMudaram;
        Atualizacao.Comecar(Todas, Sair);
        // Janelas abertas na pílula e busca pela tecla Windows
        Sistema.Janelas.Vigiar(AtualizarJanelas);
        var ui = SynchronizationContext.Current; contexto = ui;
        Sistema.Tecla.Comecar(() => ui?.Post(_ => AbrirBusca(), null));
        Sistema.Tecla.Troca = o => ui?.Post(_ => Trocar(o), null);
        ComecarTrocas();
        { bool tecla = true; try { using var c = JsonDocument.Parse(Dados.LerConfig()); tecla = !(c.RootElement.TryGetProperty("teclaWin", out var tw) && tw.ValueKind == JsonValueKind.False); } catch { } Sistema.Ajudante.Comecar(tecla); }
        Sistema.Indice.Pronto += () => ui?.Post(_ => MandarIndice(null), null);
        Sistema.Indice.Atualizar();
        Sistema.Indice.VigiarIniciar();
        // Notificações do Windows: sino e aviso que desce na ilha
        Sistema.Avisos.Comecar(novos => ui?.Post(_ => AvisosChegaram(novos), null), () => ui?.Post(_ => { if (!saindo) foreach (var j in janelas) MandarAvisos(j); }, null));
        // Bandeja (ícones dos apps em segundo plano)
        // DESLIGADA (0.5.11): ser a "barra" para receber os ícones quebrou a reserva do topo (os apps subiam para baixo
        // da ilha) e escondia a ilha da tela principal. O código fica guardado para outro jeito de fazer a bandeja.
        // 0.5.12: volta como opção "em teste", desligada por padrão.
        // A primeira janela pronta inicializa uma configuração global, sem comandos concorrentes de WebViews.
        // Mensageiros que já foram abertos: ligam escondidos 20 s depois, para as mensagens chegarem na ilha
        var ligar = new System.Windows.Forms.Timer { Interval = 20000 };
        ligar.Tick += (s, e) =>
        {
            ligar.Stop(); ligar.Dispose();
            if (saindo) return;
            foreach (var nome in Sistema.Avisos.SitesAtivos())
            {
                if (!Site.Enderecos.ContainsKey(nome) || sites.ContainsKey(nome)) continue;
                try { var st = new Site(this, nome); sites[nome] = st; st.CarregarEscondido(); }
                catch (Exception x) { Dados.Log("site " + nome + " (ligar): " + x.Message); }
            }
        };
        ligar.Start();
    }

    // As páginas são recriadas quando os monitores mudam. O histórico da sessão
    // em memória e a fila de interações pertencem ao gerente, não à WebView.
    readonly Dictionary<string, List<JsonElement>> eventosAssistente = new() { ["claude"] = new(), ["chatgpt"] = new() };
    void MandarAssistente(string ia, object evento)
    {
        var e = JsonSerializer.SerializeToElement(evento);
        contexto?.Post(_ =>
        {
            if (saindo) return;
            var l = eventosAssistente[ia];
            string tipo = e.GetProperty("tipo").GetString();
            if (tipo == "nova") l.Clear();
            if (tipo is "estado" or "uso" or "entrando" or "instalando" or "erroLogin" or "externaEstado" or "externa")
                l.RemoveAll(x => x.GetProperty("tipo").GetString() == tipo);
            // Compactar deltas adjacentes evita um histórico de milhares de caracteres isolados.
            if (tipo == "delta" && l.Count > 0 && l[^1].GetProperty("tipo").GetString() == "delta")
            {
                var txt = l[^1].GetProperty("texto").GetString() + e.GetProperty("texto").GetString();
                l[^1] = JsonSerializer.SerializeToElement(new { tipo = "delta", texto = txt });
            }
            else l.Add(e);
            if (l.Count > 2000) l.RemoveRange(0, l.Count - 2000);
            Todas("window.ilhota && ilhota.assistente(" + JsonSerializer.Serialize(ia) + "," + e.GetRawText() + ")");
        }, null);
    }

    // ---------- notificações
    void AvisosChegaram(List<Dictionary<string, object>> novos)
    {
        if (saindo) return;
        var historico = Sistema.Avisos.Historico();
        // Aviso dos apps (inclusive "terminei" do ChatGPT e do Claude) é sempre aviso comum, sem botões.
        // Cartão com botões só existe para pergunta ou permissão de verdade (Interacoes.Pedir).
        if (novos.Count > 0) Dados.Log("notificações: " + novos.Count + " chegada(s)");
        string lista = JsonSerializer.Serialize(historico);
        bool silencio = Sistema.Rapido.NaoPerturbe() == 1;
        if (silencio && novos.Count > 0) Dados.Log("notificação sem descer: não perturbe ligado");
        foreach (var j in janelas)
        {
            // O aviso desce em todas as ilhas (não perturbe: só o número no sino), e antes da lista completa, que é mais pesada.
            // Deixar cada WebView aplicar Normal/Só sino/Bloquear. Se a última
            // chegada do lote estiver bloqueada, ela não esconde a anterior.
            if (!silencio)
                foreach (var chegada in novos)
                    j.JsDeFora("window.ilhota && ilhota.notificacao(" + JsonSerializer.Serialize(chegada) + ")");
            j.JsDeFora("window.ilhota && ilhota.avisos(" + lista + ")");
        }
    }
    // clicou num aviso de mensagem: abre a conversa certa dentro do site
    public void AbrirConversa(string site, long id, string titulo) { if (sites.TryGetValue(site, out var st)) st.AbrirConversa(id, titulo); }

    // Ajustes > Abas: mensageiro desligado não fica mais aberto escondido
    public void DesligarSite(string nome)
    {
        Sistema.Avisos.SiteAtivo(nome, false); Sistema.Avisos.Conta(nome, false);
        if (sites.TryGetValue(nome, out var st)) { sites.Remove(nome); try { st.Close(); st.Dispose(); } catch { } AvisarFlutuantes(); }
        Dados.Log("site desligado nos ajustes: " + nome);
    }

    bool bandejaLigada, bandejaInicializada;
    SynchronizationContext contexto;
    static bool BandejaNaConfig(JsonElement cfg) => cfg.ValueKind == JsonValueKind.Object &&
        cfg.TryGetProperty("bandeja", out var b) && b.ValueKind == JsonValueKind.True;

    void InicializarBandeja()
    {
        if (bandejaInicializada) return;
        bandejaInicializada = true;
        try { using var cfg = JsonDocument.Parse(Dados.LerConfig()); LigarBandeja(BandejaNaConfig(cfg.RootElement)); }
        catch (Exception e) { Dados.Log("bandeja/config: " + e.Message); }
    }

    void LigarBandeja(bool ligar)
    {
        if (saindo || ligar == bandejaLigada) return;
        bandejaLigada = ligar;
        Dados.Log("bandeja: " + (ligar ? "ligando (teste)" : "desligando"));
        if (ligar)
        {
            Sistema.Bandeja.Comecar(() => contexto?.Post(_ => { if (bandejaLigada) MandarBandeja(null); }, null));
            MandarBandeja(null);
        }
        else
        {
            Sistema.Bandeja.Parar();
            foreach (var j in janelas) j.JsDeFora("window.ilhota && ilhota.bandeja([])");
            // a reserva do topo: refaz pelo caminho normal (direto com o Explorer)
            var t = new System.Windows.Forms.Timer { Interval = 800 };
            t.Tick += (s, e) => { t.Stop(); t.Dispose(); foreach (var j in janelas) j.RefazerReserva(); };
            t.Start();
        }
    }

    void MandarBandeja(Janela so)
    {
        if (saindo) return;
        string json = bandejaLigada ? JsonSerializer.Serialize(Sistema.Bandeja.Lista().Select(i => new { id = i.Chave, nome = i.Dica, icone = i.Png })) : "[]";
        foreach (var j in janelas) if (so == null || j == so) j.JsDeFora("window.ilhota && ilhota.bandeja(" + json + ")");
    }

    public void AtualizarBandeja()
    {
        if (!bandejaLigada || saindo) return;
        Sistema.Bandeja.Garantir();
        MandarBandeja(null);
    }

    void MandarAvisos(Janela j) => j.JsDeFora("window.ilhota && ilhota.avisos(" + JsonSerializer.Serialize(Sistema.Avisos.Historico()) + ")");

    public Task<CoreWebView2Environment> Ambiente()
    {
        ambiente ??= CoreWebView2Environment.CreateAsync(null, Path.Combine(Dados.PastaLocal, "WebView2"),
            new CoreWebView2EnvironmentOptions("--disable-features=CalculateNativeWinOcclusion --disable-backgrounding-occluded-windows --disable-renderer-backgrounding --disk-cache-size=262144000"));
        return ambiente;
    }

    // Retrato dos monitores: se for igual ao de quando as ilhas nasceram, não há nada para refazer
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, uint f);
    [System.Runtime.InteropServices.DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int tipo, out uint x, out uint y);
    static string RetratoMonitores() => string.Join(";", Screen.AllScreens.OrderBy(t => t.DeviceName).Select(t =>
    {
        uint dpi = 0;
        try { GetDpiForMonitor(MonitorFromPoint(new Point(t.Bounds.Left + t.Bounds.Width / 2, t.Bounds.Top + t.Bounds.Height / 2), 2), 0, out dpi, out _); } catch { }
        return $"{t.DeviceName} {t.Bounds.Left},{t.Bounds.Top},{t.Bounds.Width}x{t.Bounds.Height} {dpi}{(t.Primary ? " principal" : "")}";
    }));
    string monitoresCriados = "";

    void CriarJanelas()
    {
        monitoresCriados = RetratoMonitores();
        foreach (var tela in Screen.AllScreens)
        {
            var j = new Janela(this, tela);
            janelas.Add(j);
            j.Show();
        }
        Dados.Log("ilhas abertas em " + janelas.Count + " monitor(es)");
    }

    // 0.25.1: um relógio só, que recomeça a cada aviso (antes cada aviso recriava as ilhas, uma vez por aviso)
    System.Windows.Forms.Timer esperaMonitores;
    bool mudancaGuardada;
    int avisosMonitores;
    void MonitoresMudaram(object s, EventArgs e)
    {
        if (saindo) return;
        avisosMonitores++;
        Barra.Conferir(); // o Windows costuma mostrar a barra dele nessa hora
        ConferirMonitoresLogo();
    }

    void ConferirMonitoresLogo()
    {
        if (esperaMonitores == null)
        {
            esperaMonitores = new() { Interval = 1500 };
            esperaMonitores.Tick += (_, _) => { esperaMonitores.Stop(); ConferirMonitores(); };
        }
        esperaMonitores.Stop(); esperaMonitores.Start();
    }

    void ConferirMonitores()
    {
        if (saindo) return;
        string agora = RetratoMonitores();
        var acao = Monitores.Decidir(agora, monitoresCriados, HaTelaCheia());
        Dados.Log($"monitores: {avisosMonitores} aviso(s) do Windows, " + acao switch
        {
            Monitores.Acao.Nada => "nada mudou, as ilhas ficam como estão",
            Monitores.Acao.Esperar => "mudaram com algo em tela cheia, espero sair (" + agora + ")",
            _ => "mudaram, refazendo as ilhas (" + agora + ")",
        });
        avisosMonitores = 0;
        mudancaGuardada = acao == Monitores.Acao.Esperar;
        if (acao == Monitores.Acao.Recriar) { RecriarJanelas(); return; }
        // tela cheia que acabou de aparecer e ainda não foi confirmada: pode sumir sem aviso, então olha de novo
        if (mudancaGuardada && cheiosAntes.Count == 0) ConferirMonitoresLogo();
        if (acao == Monitores.Acao.Nada) foreach (var j in janelas) j.Recolocar();
        AplicarTelaCheia();
        Barra.Conferir();
    }

    // olha na hora, além do que já se sabe: o jogo pode ter acabado de entrar em tela cheia
    bool HaTelaCheia()
    {
        if (cheiosAntes.Count > 0) return true;
        try { return TelaCheia.Monitores(JanelasNossas()).Count > 0; } catch { return false; }
    }

    // Some a ilha do monitor com tela cheia. Enquanto uma mudança de monitores espera o jogo sair, some também a ilha
    // que ficou sem o monitor dela (o Windows a empurra para outro, por cima do jogo).
    void AplicarTelaCheia()
    {
        foreach (var j in janelas)
        {
            bool c = cheiosAntes.Contains(j.Monitor) || (mudancaGuardada && !j.NoLugar());
            j.TelaCheia(c);
            if (c) foreach (var st in sites.Values) if (st.Dona == j) st.Esconder();
        }
    }

    void RecriarJanelas()
    {
        Recriando = true;
        EsconderSites();
        // 0.16.9: os sites pertencem às ilhas; fechar a ilha destruía o site e ele nunca mais abria (jogo que muda
        // os monitores, por exemplo). Descarta e deixa recriar sob as ilhas novas (os "ligados" voltam em seguida).
        var religar = sites.Keys.ToList();
        foreach (var st in sites.Values.ToList()) { try { st.Close(); st.Dispose(); } catch { } }
        sites.Clear();
        var tl = new System.Windows.Forms.Timer { Interval = 3000 };
        tl.Tick += (s3, e3) => { tl.Stop(); tl.Dispose(); if (saindo) return; foreach (var nome in Sistema.Avisos.SitesAtivos()) if (religar.Contains(nome) && !sites.ContainsKey(nome)) { try { var stn = new Site(this, nome); sites[nome] = stn; stn.CarregarEscondido(); } catch { } } };
        tl.Start();
        foreach (var j in janelas.ToArray()) j.Close();
        janelas.Clear();
        Recriando = false;
        CriarJanelas(); RefazerMesa();
        AplicarTelaCheia(); // a ilha nova nasce sabendo da tela cheia (antes ficava por cima do jogo)
        Barra.Esconder(); // a barra do monitor novo também
    }

    // ---------- sites dentro da ilha (WhatsApp, YouTube Music)
    public void MostrarSite(string nome, Janela j, Rectangle tela)
    {
        if (!Site.Enderecos.ContainsKey(nome)) return;
        foreach (var kv in sites) if (kv.Key != nome) kv.Value.Esconder();
        if (!sites.TryGetValue(nome, out var s)) { s = new Site(this, nome); sites[nome] = s; }
        bool estavaSolta = s.Flutuando;
        s.Mostrar(j, tela);
        if (estavaSolta) AvisarFlutuantes();
    }

    public void RecortarSites(Janela j, List<(Rectangle r, int raio)> partes) { foreach (var s in sites.Values) s.Furar(j, partes); }

    public void EsconderSites() { foreach (var s in sites.Values) s.Esconder(); }

    // ---------- 0.10: janela flutuante e letra flutuante
    public void FlutuarSite(string nome, Janela j)
    {
        if (!Site.Enderecos.ContainsKey(nome)) return;
        if (!sites.TryGetValue(nome, out var s)) { s = new Site(this, nome); sites[nome] = s; }
        s.Flutuar(Screen.FromHandle(j.Handle));
        AvisarFlutuantes();
    }
    public void VoltarSite(string nome, bool abrirNaIlha)
    {
        if (!sites.TryGetValue(nome, out var s)) return;
        s.Voltar();
        AvisarFlutuantes();
        if (abrirNaIlha)
        {
            string aba = s.EhMusica ? "musica" : "whatsapp";
            var j = janelas.FirstOrDefault(x => x.Monitor == Screen.FromHandle(s.Handle).DeviceName) ?? janelas.FirstOrDefault();
            j?.JsDeFora("window.ilhota && ilhota.irPara && ilhota.irPara('" + aba + "','" + nome + "')");
        }
    }
    // Ícone grande e nítido (48 px, como no Iniciar): pelo id do app da Store ou pelo .exe; sem isso, o ícone antigo (32 px)
    static readonly Dictionary<string, string> iconesJanela = new();
    public static string IconeDaJanela(Sistema.Janelas.Info x)
    {
        // 0.22.6: a data do programa entra na chave: app atualizado com a Ilhota aberta mostra o ícone novo
        string chave = x.Aumid != "" ? "a:" + x.Aumid + "|" + x.Caminho : "e:" + Sistema.Indice.Carimbo(x.Caminho);
        lock (iconesJanela) if (iconesJanela.TryGetValue(chave, out var ja)) return ja;
        string r = "";
        try { if (x.Aumid == Sistema.Janelas.ARQUIVOS) r = "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(Path.Combine(Dados.Programa, "interface", "explorador.png"))); else if (x.Aumid != "") r = Sistema.Indice.Icone("shell:AppsFolder\\" + x.Aumid); else if (!string.IsNullOrEmpty(x.Caminho)) { r = Sistema.Indice.IconeDoPrograma(x.Caminho); if (r == "") r = Sistema.Indice.Icone(x.Caminho); } } catch { }
        if (r == "") r = Sistema.Som.Icone(x.Caminho);
        lock (iconesJanela) iconesJanela[chave] = r;
        return r;
    }
    public void AjustarMaximizadas() { foreach (var j in janelas) { if (!j.AreaCertaPublica()) j.ConferirReserva(); j.AjustarMaximizadas(); } }
    void AvisarFlutuantes() => Todas("window.ilhota && ilhota.flutuantes && ilhota.flutuantes(" + JsonSerializer.Serialize(sites.Where(k => k.Value.Flutuando).Select(k => k.Key).ToList()) + ")");
    LetraJanela letra;
    public Task<string> LetraDoYouTube(string titulo) => sites.TryGetValue("ytmusic", out var s) ? s.LerLetra(titulo) : Task.FromResult("");
    public void AlternarLetra()
    {
        if (letra != null && !letra.IsDisposed && letra.Visible) { letra.Close(); letra = null; Todas("window.ilhota && ilhota.letraAberta && ilhota.letraAberta(false)"); return; }
        letra = new LetraJanela(this);
        letra.FormClosed += (s, e) => { letra = null; Todas("window.ilhota && ilhota.letraAberta && ilhota.letraAberta(false)"); };
        letra.Mostrar(Screen.FromPoint(Cursor.Position));
        Todas("window.ilhota && ilhota.letraAberta && ilhota.letraAberta(true)");
    }

    public bool EhSite(IntPtr h) => sites.Values.Any(s => s.Dela(h));

    // Um JS para todas as ilhas (ex.: a cor mudou numa, as outras mudam também)
    public void Todas(string js) { foreach (var j in janelas) j.JsDeFora(js); }

    // Uma fila de comandos e uma única amostra do player para todas as ilhas.
    // As chamadas chegam na thread do Gerente (mensagens WebView e timer WinForms).
    readonly Queue<(string Comando, double Posicao, string Site, string Sessao, string Titulo, string Artista)> comandosMidia = new();
    public Dictionary<string, object> UltimaMidia { get; private set; }
    bool midiaOcupada;
    long midiaSequencia;
    public void PedirMidia() { if (!saindo && !midiaOcupada) ProcessarMidia(); }
    public void ComandoMidia(string comando, double posicao, string site = null, string sessao = null, string titulo = null, string artista = null)
    {
        if (saindo || (comando != "tocar" && comando != "proxima" && comando != "anterior" && comando != "posicao")) return;
        string Campo(string k) => UltimaMidia != null && UltimaMidia.TryGetValue(k, out var v) ? v as string ?? "" : "";
        site ??= Campo("siteInterno"); sessao ??= Campo("sessao"); titulo ??= Campo("titulo"); artista ??= Campo("artista");
        if (string.IsNullOrEmpty(sessao) && string.IsNullOrEmpty(site)) return;
        comandosMidia.Enqueue((comando, posicao, site, sessao, titulo, artista));
        ProcessarMidia();
    }

    async void ProcessarMidia()
    {
        if (midiaOcupada || saindo) return;
        midiaOcupada = true;
        try
        {
            do
            {
                while (comandosMidia.Count > 0 && !saindo)
                {
                    var cmd = comandosMidia.Dequeue();
                    if (cmd.Site == "spotify" || cmd.Site == "ytmusic")
                    {
                        // O comando acompanha a fonte que o usuário viu, não uma sessão qualquer do Windows.
                        if (sites.TryGetValue(cmd.Site, out var site) && (await site.ComandarMidia(cmd.Comando, cmd.Posicao)) == false)
                            await Task.Run(() => Sistema.Midia.Comando(cmd.Comando, cmd.Posicao, "", cmd.Titulo, cmd.Artista, somenteWebView: true));
                    }
                    else if (cmd.Sessao != "" && !cmd.Sessao.StartsWith("site:"))
                        await Task.Run(() => Sistema.Midia.Comando(cmd.Comando, cmd.Posicao, cmd.Sessao, cmd.Titulo, cmd.Artista));
                    // Aguarda o Windows refletir o comando, antes da nova amostra global.
                    await Task.Delay(300);
                }
                if (saindo) return;
                var fontes = await Task.WhenAll(sites.Values.Where(s => s.EhMusica).ToArray().Select(s => s.LerMidia()));
                var m = await Task.Run(() => Sistema.Midia.Agora(fontes.Where(x => x != null).ToArray()));
                // Se chegou um comando durante a leitura, não publica uma amostra que já pode estar velha.
                if (saindo) return;
                if (comandosMidia.Count == 0)
                {
                    m["sequencia"] = ++midiaSequencia;
                    if (!m.ContainsKey("amostra")) m["amostra"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    UltimaMidia = m;
                    Todas("window.ilhota && ilhota.midia(" + JsonSerializer.Serialize(m) + ")");
                }
            } while (comandosMidia.Count > 0);
        }
        catch (Exception e) { Dados.Log("mídia (gerente): " + e.Message); }
        finally { midiaOcupada = false; }
    }

    // a barra do Windows apareceu ou sumiu: cada ilha confere onde fica e refaz a reserva
    public void BarraWindowsMudou()
    {
        foreach (int ms in new[] { 300, 1200 })
        { var t = new System.Windows.Forms.Timer { Interval = ms }; t.Tick += (s, e) => { t.Stop(); t.Dispose(); foreach (var j in janelas) { j.MandarBarraWindows(); j.RefazerReserva(); j.ConferirReserva(); } AjustarMaximizadas(); }; t.Start(); }
    }
    public void ConfigMudou(Janela origem, string json)
    {
        Dados.SalvarConfig(json);
        try { using var cfg = JsonDocument.Parse(json); bandejaInicializada = true; LigarBandeja(BandejaNaConfig(cfg.RootElement)); }
        catch (Exception e) { Dados.Log("bandeja/config: " + e.Message); }
        LerTrocas(json); AvisarExploradores(json);
        foreach (var j in janelas) if (j != origem) j.JsDeFora($"window.ilhota && ilhota.config({json}, true)");
    }
    // arrastando um tamanho nos Ajustes: as outras telas acompanham sem gravar
    public void ConfigViva(Janela origem, string json) { foreach (var j in janelas) if (j != origem) j.JsDeFora($"window.ilhota && ilhota.config({json}, true, true)"); }

    // Uma janela foi fechada sem ser para recriar: fecha tudo (é o que o --fechar e o desinstalador pedem).
    public void JanelaFechada(Janela j)
    {
        janelas.Remove(j);
        if (!Recriando) Sair();
    }

    public void Sair()
    {
        if (saindo) return;
        saindo = true; Sistema.Tecla.PodeTrocar = false;
        relogio.Stop(); ponteiro.Stop(); cheia.Stop(); esperaMonitores?.Stop();
        Sistema.Tecla.Parar(); Sistema.Janelas.Parar(); Sistema.Avisos.Parar(); Sistema.Bandeja.Parar();
        Sistema.PonteExterna.Parar(); Sistema.Assistente.CancelarLogin(); Sistema.Assistente.Nova(); Sistema.CodexAssistente.Nova();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= MonitoresMudaram;
        FecharTrocas();
        foreach (var s in sites.Values) { try { s.Close(); } catch { } }
        foreach (var j in janelas.ToArray()) { try { j.Close(); } catch { } }
        Dados.CopiaFinal();
        Barra.Devolver();
        ExitThread();
    }

    // A cada segundo: barra escondida no lugar e tela cheia (por monitor: a ilha do outro monitor continua)
    readonly HashSet<string> cheiosAntes = new();
    string cheiaPendente;
    readonly HashSet<string> cobertosAntes = new() { "?" }; // "?" força o primeiro envio
    int tiques;
    // Um player corta o outro: sites (Spotify, YouTube Music) e o app do Spotify, se estiver aberto.
    bool appAntes;
    async void Tique()
    {
        Barra.Conferir(); AcertarTroca(); if (tiques % 5 == 1) Sistema.Cuidados.Tique(cheiosAntes.Count > 0, js => contexto?.Post(_ => { if (!saindo) Todas(js); }, null), () => LimparNavegadorDaqui());
        foreach (var j in janelas) j.Conferir();
        // 0.27: depois de 10 min aberta e a cada hora: o próprio cache não passa do limite, e o aviso de pasta que cresceu
        if (tiques % 3600 == 600 && cheiosAntes.Count == 0) CuidarDoEspaco();
        // Recupera o coletor caso tenha falhado e reenvia o estado mesmo se um WebView perdeu um aviso.
        if (bandejaLigada) { Sistema.Bandeja.Garantir(); if (tiques % 5 == 0) MandarBandeja(null); }
        if (++tiques % 2 == 0)
        {
            PedirMidia(); // uma consulta a cada 2 s, independentemente do número de monitores
            var pids = new HashSet<uint>();
            foreach (var j in janelas) { uint p = j.PidNavegador; if (p != 0) pids.Add(p); }
            Sistema.Processos.Navegadores = pids.ToArray();
            AltTab.Conferir((uint)Environment.ProcessId, pids);
            if (tiques % 1800 == 120) PartesDaMemoria(null);
            if (tiques % 60 == 0 && ambiente?.IsCompletedSuccessfully == true) _ = Sistema.Gasto.Conferir(ambiente.Result);
        }
        try
        {
            bool app = await Sistema.Midia.TocandoNoApp("Spotify.exe") || await Sistema.Midia.TocandoNoApp("SpotifyAB");
            if (app && !appAntes) foreach (var s in sites.Values) if (s.EhMusica && s.TocandoSom) s.PausarSom();
            appAntes = app;
        }
        catch { }
    }

    // o cache dos sites da Ilhota só é limpo com a música parada
    Task LimparNavegadorDaqui()
    {
        var t = new TaskCompletionSource(); contexto?.Post(async _ => { try { var j = janelas.FirstOrDefault(); if (j != null && !sites.Values.Any(s => s.EhMusica && s.TocandoSom)) await j.LimparNavegador(); } catch { } t.TrySetResult(); }, null); return t.Task;
    }
    const double LIMITE_CACHE = 1200; // MB
    void CuidarDoEspaco()
    {
        bool avisar = true;
        try { using var c = JsonDocument.Parse(Dados.LerConfig()); avisar = !(c.RootElement.TryGetProperty("limpezaAvisar", out var a) && a.ValueKind == JsonValueKind.False); } catch { }
        bool tocando = sites.Values.Any(s => s.EhMusica && s.TocandoSom); var j = janelas.FirstOrDefault();
        var linha = new Thread(() =>
        {
            try
            {
                double mb = Sistema.Limpeza.CacheDaIlhota();
                if (mb > LIMITE_CACHE && !tocando && j != null) { j.LimparNavegador().Wait(20000); Dados.Log($"cache da Ilhota: {mb:0} MB, limpei sozinha"); }
                if (avisar) Sistema.Limpeza.ConferirCrescimento(js => contexto?.Post(_ => { if (!saindo) Todas(js); }, null));
            }
            catch (Exception e) { Dados.Log("espaço: " + e.Message); }
        }) { IsBackground = true, Name = "Espaço" };
        linha.Start();
    }

    public async void ComecouATocar(string nome)
    {
        foreach (var kv in sites) if (kv.Key != nome && kv.Value.EhMusica && kv.Value.TocandoSom) kv.Value.PausarSom();
        try { await Sistema.Midia.ComandoNoApp("Spotify.exe", "pausar"); await Sistema.Midia.ComandoNoApp("SpotifyAB", "pausar"); } catch { }
    }

    // ---------- janelas abertas: cada ilha mostra as do seu monitor
    readonly Dictionary<Janela, string> janelasAntes = new();
    readonly Dictionary<long, long> ordemJanelas = new();
    long contadorJanelas;

    public void AtualizarJanelas()
    {
        if (saindo) return;
        try
        {
            var nossas = janelas.Select(j => j.Handle).Concat(sites.Values.Where(s => s.IsHandleCreated).Select(s => s.Handle)).ToHashSet();
            var todas = Sistema.Janelas.Listar(nossas);
            // Ordem fixa: cada janela fica no lugar em que apareceu (a mais antiga à esquerda),
            // não importa se foi minimizada ou veio para a frente. Todas as ilhas mostram todas.
            var vivas = todas.Select(x => x.Id).ToHashSet();
            foreach (var morta in ordemJanelas.Keys.Where(k => !vivas.Contains(k)).ToList()) ordemJanelas.Remove(morta);
            foreach (var x in todas) if (!ordemJanelas.ContainsKey(x.Id)) ordemJanelas[x.Id] = ++contadorJanelas;
            var lista = todas.OrderBy(x => ordemJanelas[x.Id]).Select(x => new Dictionary<string, object>
            {
                ["id"] = x.Id.ToString(), ["titulo"] = x.Titulo, ["app"] = x.App, ["min"] = x.Minimizada, ["frente"] = x.Frente, ["exe"] = x.Caminho ?? "",
                ["icone"] = IconeDaJanela(x), ["aumid"] = x.Aumid,
            }).ToList();
            string json = System.Text.Json.JsonSerializer.Serialize(lista);
            foreach (var j in janelas)
            {
                if (janelasAntes.TryGetValue(j, out var antes) && antes == json) continue;
                janelasAntes[j] = json;
                j.JsDeFora("window.ilhota && ilhota.janelas(" + json + ")");
            }
        }
        catch (Exception e) { Dados.Log("janelas: " + e.Message); }
    }

    public void JanelaPronta(Janela j) { InicializarBandeja(); janelasAntes.Remove(j); AtualizarJanelas(); MandarIndice(j); MandarAvisos(j);
        j.JsDeFora("window.ilhota && ilhota.interacoes(" + JsonSerializer.Serialize(Sistema.Interacoes.Estado()) + ")");
        j.JsDeFora(Sistema.Jogos.Estado());
        j.JsDeFora("window.ilhota && ilhota.assistenteRepor(" + JsonSerializer.Serialize(eventosAssistente) + ")");
        MandarBandeja(j); PedirMidia(); cobertosAntes.Clear(); cobertosAntes.Add("?"); }

    // ---------- busca (tecla Windows): abre na ilha do monitor onde está o ponteiro
    public void AbrirBusca()
    {
        if (saindo) return;
        var tela = Screen.FromPoint(Cursor.Position);
        var j = janelas.FirstOrDefault(x => x.Monitor == tela.DeviceName) ?? janelas.FirstOrDefault();
        j?.AbrirBusca();
    }

    // ---------- 0.28: Alt+Tab com miniaturas. Toque rápido troca direto; segurando o Alt, mostra as janelas.
    bool altTabLigado = true;
    public bool AltTabLigado { get => altTabLigado; set { altTabLigado = value; AcertarTroca(); } }
    void AcertarTroca() { Sistema.Tecla.PodeTrocar = altTabLigado && !saindo && cheiosAntes.Count == 0; AcertarTrocas(); }
    List<Sistema.Janelas.Info> trocaLista; int trocaSel, trocasNoLog; Janela trocaOnde; bool trocaVista; System.Windows.Forms.Timer trocaTimer;
    void Trocar(string o)
    {
        if (saindo) return;
        try
        {
            if (o == "cancela") { FimDaTroca(null); return; }
            if (o == "ok") { FimDaTroca(trocaLista != null && trocaSel < trocaLista.Count ? trocaLista[trocaSel] : null); return; }
            if (trocaLista == null)
            {
                if (o is "cima" or "baixo") return;
                var nossas = janelas.Select(j => j.Handle).Concat(sites.Values.Where(s => s.IsHandleCreated).Select(s => s.Handle)).ToHashSet();
                var ordem = Sistema.Janelas.Recentes;
                trocaLista = Sistema.Janelas.Listar(nossas).Select((x, i) => (x, i, r: ordem.IndexOf((IntPtr)x.Id))).OrderBy(t => t.r < 0 ? 1000 + t.i : t.r).Select(t => t.x).Take(24).ToList();
                if (trocaLista.Count == 0) { trocaLista = null; Sistema.Tecla.PararTroca(); return; }
                bool naFrente = trocaLista[0].Id == Nativo.GetForegroundWindow().ToInt64(); // da área de trabalho ou da ilha, o primeiro é a volta
                trocaSel = o == "anterior" ? trocaLista.Count - 1 : naFrente && trocaLista.Count > 1 ? 1 : 0;
                if (trocasNoLog++ < 5) Dados.Log($"alt+tab: {trocaLista.Count} janela(s), escolhida a {trocaSel + 1}ª");
                trocaVista = false; trocaOnde = janelas.FirstOrDefault(j => j.Monitor == Screen.FromPoint(Cursor.Position).DeviceName) ?? janelas.FirstOrDefault();
                int passos = 0;
                trocaTimer?.Dispose(); trocaTimer = new() { Interval = 60 };
                trocaTimer.Tick += (_, _) =>
                {
                    if (trocaLista == null) { trocaTimer.Stop(); return; }
                    if (!Sistema.Tecla.AltApertado) { if (passos > 1) Trocar("ok"); else passos++; return; } // o "soltou o Alt" se perdeu (tela de senha, por exemplo)
                    if (!trocaVista && ++passos >= 2) { trocaVista = true; MostrarTroca(); }
                };
                trocaTimer.Start();
                return;
            }
            int n = trocaLista.Count;
            if (o is "cima" or "baixo") { trocaOnde?.JsDeFora("window.ilhota && ilhota.trocaLinha(" + (o == "cima" ? -1 : 1) + ")"); return; }
            trocaSel = ((trocaSel + (o == "anterior" ? -1 : 1)) % n + n) % n;
            if (trocaVista) trocaOnde?.JsDeFora("window.ilhota && ilhota.trocaSel(" + trocaSel + ")");
        }
        catch (Exception e) { Dados.Log("alt+tab: " + e.Message); FimDaTroca(null); }
    }
    // as outras janelas, da usada há menos tempo para a mais antiga
    public List<Sistema.Janelas.Info> JanelasParaEncaixe() { var o = Sistema.Janelas.Recentes; return Sistema.Janelas.Listar(JanelasNossas()).Select((x, i) => (x, i, r: o.IndexOf((IntPtr)x.Id))).OrderBy(t => t.r < 0 ? 1000 + t.i : t.r).Select(t => t.x).ToList(); }
    void MostrarTroca()
    {
        if (trocaOnde == null || !trocaOnde.Pronta) return;
        trocaOnde.JsDeFora("window.ilhota && ilhota.trocar(" + JsonSerializer.Serialize(trocaLista.Select(x => new { id = x.Id.ToString(), titulo = x.Titulo, app = x.App, min = x.Minimizada, foto = x.Minimizada ? Sistema.Retratos.De((IntPtr)x.Id) : "", icone = IconeDaJanela(x) })) + "," + trocaSel + ")");
    }
    // o mouse passou ou clicou numa miniatura
    public void TrocaIr(int i, bool escolher)
    {
        if (trocaLista == null || i < 0 || i >= trocaLista.Count) return;
        trocaSel = i; if (escolher) { Sistema.Tecla.PararTroca(); FimDaTroca(trocaLista[i]); }
    }
    void FimDaTroca(Sistema.Janelas.Info x)
    {
        bool tinha = trocaLista != null; trocaLista = null; trocaTimer?.Stop(); Sistema.Tecla.PararTroca();
        if (tinha && trocaVista) trocaOnde?.JsDeFora("window.ilhota && ilhota.trocar(null)");
        trocaVista = false;
        if (x != null && Nativo.IsWindow((IntPtr)x.Id)) { foreach (var j in janelas) j.ForaDeFoco(); Sistema.Janelas.Focar((IntPtr)x.Id); }
    }

    void MandarIndice(Janela so)
    {
        var apps = Sistema.Indice.Apps;
        if (apps.Count == 0) return;
        string json = System.Text.Json.JsonSerializer.Serialize(apps.Select(a => new { id = a.Id, nome = a.Nome, icone = a.Icone }));
        foreach (var j in janelas) if (so == null || j == so) j.JsDeFora("window.ilhota && ilhota.indice(" + json + ")");
    }

    public void PausarSite(string nome) { if (sites.TryGetValue(nome, out var s)) s.PausarSom(); }

    readonly Dictionary<string, string> frenteAntes = new(); int linhasFrente, conferidas;
    HashSet<IntPtr> JanelasNossas()
    {
        var nossas = janelas.Select(j => j.Handle).Concat(sites.Values.Where(s => s.IsHandleCreated).Select(s => s.Handle)).ToHashSet();
        foreach (var x in mesas) if (x.IsHandleCreated) nossas.Add(x.Handle);
        if (letra != null && !letra.IsDisposed && letra.IsHandleCreated) nossas.Add(letra.Handle); // a letra flutuante é nossa (antes ela "tapava" a tela cheia)
        return nossas;
    }

    public void ConferirFaixas()
    {
        try { var mx = janelas.Any(j => j.QuerFaixa) ? TelaCheia.Maximizados(JanelasNossas()) : new(); foreach (var j in janelas) j.Faixas(mx.Contains(j.Monitor)); }
        catch (Exception e) { Dados.Log("faixa: " + e.Message); }
    }
    void ConferirTelaCheia()
    {
        HashSet<string> cheios;
        var nossas = JanelasNossas();
        try { cheios = TelaCheia.Monitores(nossas); }
        catch (Exception e) { Dados.Log("tela cheia: " + e.Message); return; }
        // diagnóstico: anota quem está na frente quando muda (até 80 linhas por vez que a ilha abre)
        foreach (var kv in TelaCheia.NaFrente)
            if (!frenteAntes.TryGetValue(kv.Key, out var ant) || ant != kv.Value) { frenteAntes[kv.Key] = kv.Value; if (linhasFrente++ < 80) Dados.Log("na frente em " + kv.Key + ": " + kv.Value); }
        // a reserva do topo/embaixo some às vezes (Explorer reiniciado, volta da suspensão, bandeja): confere a cada ~5 s
        // 0.14.9: a cada ~1,2 s (antes ~5 s: a outra tela ficava "por cima dos apps" esse tempo todo depois de uma tela cheia)
        if (++conferidas % 3 == 0) foreach (var j in janelas) j.ConferirReserva();
        try
        {
            var cobTopo = TelaCheia.Cobertos(nossas, out var cobBaixo);
            // cada ilha olha a borda onde mora (topo ou embaixo)
            var cob = janelas.Where(j => (j.Embaixo ? cobBaixo : cobTopo).Contains(j.Monitor)).Select(j => j.Monitor).ToHashSet();
            var cobDock = cobBaixo; cob.UnionWith(cobDock.Select(x => x + "|baixo")); // a dock mora sempre embaixo
            if (!cob.SetEquals(cobertosAntes))
            {
                cobertosAntes.Clear(); cobertosAntes.UnionWith(cob);
                foreach (var j in janelas) j.JsDeFora("window.ilhota && ilhota.coberta && ilhota.coberta(" + (cob.Contains(j.Monitor) ? "true" : "false") + "," + (cobDock.Contains(j.Monitor) ? "true" : "false") + ")");
            }
        }
        catch { }
        if (cheios.SetEquals(cheiosAntes)) { cheiaPendente = null; return; }
        // Só esconde se continuar em tela cheia na conferida seguinte (0,4 s depois): coisas que cobrem a tela por
        // um instante (aviso do Windows, efeito do print) não fazem a ilha piscar. Voltar continua na hora.
        if (cheios.Except(cheiosAntes).Any())
        {
            string chave = string.Join(",", cheios.OrderBy(x => x));
            if (cheiaPendente != chave) { cheiaPendente = chave; return; }
        }
        cheiaPendente = null;
        cheiosAntes.Clear(); cheiosAntes.UnionWith(cheios);
        AplicarTelaCheia();
        if (mudancaGuardada && cheios.Count == 0) ConferirMonitoresLogo(); // saiu do jogo: agora sim confere os monitores
        telaCheia = cheios.Count == janelas.Count && janelas.Count > 0;
        // entrar/sair de tela cheia faz o Windows recalcular a área livre de TODAS as telas e apagar a nossa reserva:
        // confere logo depois (e de novo um pouco mais tarde) em vez de esperar a conferida normal
        foreach (int ms in new[] { 150, 700, 1600 })
        { var tr = new System.Windows.Forms.Timer { Interval = ms }; tr.Tick += (s2, e2) => { tr.Stop(); tr.Dispose(); foreach (var j in janelas) j.ConferirReserva(); }; tr.Start(); }
        Dados.Log(cheios.Count == 0 ? "tela cheia: nenhuma" : "tela cheia em: " + string.Join(", ", cheios) + " (" + TelaCheia.Ultima + ")");
    }

    // Os olhinhos olham para o ponteiro quando ele chega perto. Só manda algo quando o ponteiro mexe.
    void Ponteiro()
    {
        if (telaCheia) return;
        var p = Cursor.Position;
        if (p == ultimoPonteiro) return;
        ultimoPonteiro = p;
        foreach (var j in janelas) j.Ponteiro(p);
    }
}
