// 0.28: o que a Ilhota faz no lugar do Windows: volume e brilho, print, copiados (Win+V), encaixe de janelas,
// explorador (Win+E) e a área de trabalho. Cada um tem a sua chave em Ajustes > No lugar do Windows; desligado, volta o do Windows.
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Ilhota;

sealed partial class Gerente
{
    // ---------- o que está ligado (config.trocas)
    bool tVolume = true, tPrint = true, tPrintTecla, tColar = true, tEncaixe = true, tExplorador = true, tPastas, tJanelas = true;
    static bool Liga(JsonElement t, string k, bool padrao) => t.ValueKind == JsonValueKind.Object && t.TryGetProperty(k, out var v) ? v.ValueKind == JsonValueKind.True : padrao;
    void LerTrocas(string json)
    {
        try
        {
            using var d = JsonDocument.Parse(json);
            d.RootElement.TryGetProperty("trocas", out var t);
            tVolume = Liga(t, "volume", true); tPrint = Liga(t, "print", true); tPrintTecla = Liga(t, "printTecla", false); tColar = Liga(t, "colar", true);
            bool enc = Liga(t, "encaixe", true); tExplorador = Liga(t, "explorador", true); bool pastas = Liga(t, "pastas", false); tJanelas = Liga(t, "janelas", true);
            if (enc != tEncaixe || !encaixeLido) { tEncaixe = enc; encaixeLido = true; Sistema.Encaixe.BarraDoWindows(!enc); }
            // trocando a janela do Windows pela nossa, o registro atrapalha: por ele o Windows só conta a pasta, sem o arquivo a marcar
            tPastas = pastas; bool registro = pastas && !tJanelas;
            if (registro != comRegistro || !pastasLidas) { comRegistro = registro; pastasLidas = true; Task.Run(() => Sistema.Pastas.Abrir(registro)); }
            tPorApp = !(d.RootElement.TryGetProperty("altTabVisual", out var av) && av.ValueKind == JsonValueKind.String && av.GetString() == "palco");
            AcertarTrocas();
            Sistema.Cuidados.Config(d.RootElement); AcertarMesa(d.RootElement); foreach (var x in frentes) x.Config(json);
        }
        catch (Exception e) { Dados.Log("trocas: " + e.Message); }
    }
    bool encaixeLido, pastasLidas, comRegistro, tPorApp = true;
    // 0.35: com filme ou jogo em tela cheia continua valendo (Janela.Visitar); só na tela cheia exclusiva tudo volta a ser do Windows
    void AcertarTrocas()
    {
        bool pode = !saindo && !Exclusivo();
        Sistema.Tecla.PodeVolume = pode && tVolume; Sistema.Tecla.PodePrint = pode && tPrint; Sistema.Tecla.PodePrintTecla = pode && tPrint && tPrintTecla;
        Sistema.Tecla.PodeColar = pode && tColar; Sistema.Tecla.PodeEncaixe = pode && tEncaixe; Sistema.Tecla.PodeExplorador = pode && tExplorador;
        Sistema.Encaixe.BeirasNossas(pode && tEncaixe);
    }

    void ComecarTrocas()
    {
        Sistema.Tecla.Atalho = o => contexto?.Post(_ => Atalho(o), null);
        Sistema.Encaixe.Comecar(this);
        Sistema.NoLugar.Comecar(() => Sistema.Tecla.PodeVolume, MostrarVolume, () => !saindo && tExplorador && tPastas && tJanelas, (p, l) => { if (!saindo) AbrirPasta(p == "" ? null : p, l, true); });
        Sistema.Pastas.Ouvir(p => contexto?.Post(_ => { if (!saindo) AbrirPasta(p == "" ? null : p); }, null));
        // a última imagem de cada janela, para as minimizadas no Alt+Tab (nada com jogo ou filme em tela cheia)
        Sistema.Retratos.Comecar(h => altTabLigado && !saindo && cheiosAntes.Count == 0 && !JanelasNossas().Contains(h));
        LerTrocas(Dados.LerConfig()); AcertarNotas();
        LimparPrints();
    }

    Janela NoMouse() { var t = Screen.FromPoint(Cursor.Position); return janelas.FirstOrDefault(j => j.Monitor == t.DeviceName) ?? janelas.FirstOrDefault(); }
    public IEnumerable<Janela> Ilhas => janelas;

    public void Atalho(string o)
    {
        if (saindo) return;
        try
        {
            switch (o)
            {
                case "volume+": Volume(2); break;
                case "volume-": Volume(-2); break;
                case "mudo": Sistema.Som.AlternarMudo(); MostrarVolume(); break;
                case "brilho+": BrilhoMais(5); break;
                case "brilho-": BrilhoMais(-5); break;
                case "print": AbrirPrint(); break;
                case "colar": AbrirColar(); break;
                case "encaixe": Sistema.Encaixe.PeloTeclado(); break;
                case "explorador": AbrirPasta(null); break;
            }
        }
        catch (Exception e) { Dados.Log("atalho " + o + ": " + e.Message); }
    }

    // ---------- volume e brilho
    void Volume(int mais)
    {
        var s = Sistema.Som.Estado(); if (s == null) return;
        int v = Math.Clamp(Convert.ToInt32(s["v"]) + mais, 0, 100);
        if (mais > 0 && s.TryGetValue("mudo", out var m) && m is true) Sistema.Som.AlternarMudo();
        Sistema.Som.Volume(v); MostrarVolume();
    }
    void MostrarVolume()
    {
        var s = Sistema.Som.Estado(); if (s == null) return;
        string som = JsonSerializer.Serialize(s);
        var onde = NoMouse(); onde?.Visitar();
        foreach (var j in janelas) j.JsDeFora("window.ilhota && ilhota.som(" + som + ")" + (j == onde ? ";window.trocas && trocas.osd({tipo:'volume',v:" + Convert.ToInt32(s["v"]) + ",mudo:" + (s.TryGetValue("mudo", out var m) && m is true ? "true" : "false") + "})" : ""));
    }
    int brilhoAlvo = -1, brilhoDe = -1; bool brilhoAndando; DateTime brilhoEm;
    void BrilhoMais(int mais)
    {
        var telas = Screen.AllScreens.OrderBy(s => s.Bounds.Left).ToArray();
        int i = Array.FindIndex(telas, t => t.DeviceName == Screen.FromPoint(Cursor.Position).DeviceName); if (i < 0) return;
        var onde = NoMouse();
        // o monitor responde devagar: guarda onde quer chegar e manda só o último valor
        if (brilhoDe != i || (DateTime.Now - brilhoEm).TotalSeconds > 4) { brilhoDe = i; brilhoAlvo = -1; }
        brilhoEm = DateTime.Now;
        if (brilhoAlvo >= 0) { brilhoAlvo = Math.Clamp(brilhoAlvo + mais, 0, 100); Mostra(brilhoAlvo); }
        if (brilhoAndando) return;
        brilhoAndando = true;
        void Mostra(int v) { onde?.Visitar(); onde?.JsDeFora("window.trocas && trocas.osd({tipo:'brilho',v:" + v + "})"); }
        Task.Run(() =>
        {
            try
            {
                if (brilhoAlvo < 0)
                {
                    int v = Convert.ToInt32(Sistema.Brilho.Listar()[i]["v"]);
                    if (v < 0) { Mostra(-1); return; }
                    brilhoAlvo = Math.Clamp(v + mais, 0, 100); Mostra(brilhoAlvo);
                }
                int feito = -1; while (feito != brilhoAlvo) { feito = brilhoAlvo; Sistema.Brilho.Definir(i, feito); }
            }
            catch (Exception e) { Dados.Log("brilho: " + e.Message); }
            finally { brilhoAndando = false; }
        });
    }

    // ---------- copiados (Win+V): escolhe e já cola onde você estava
    IntPtr colarEm;
    // a janela em que a pessoa estava (a ilha pode ter ficado na frente por um instante)
    public IntPtr DeFora() { var j = janelas.FirstOrDefault(); var f = Nativo.GetForegroundWindow(); if (j == null || !j.EhNosso(f)) return f; return Sistema.Janelas.Recentes.FirstOrDefault(h => !j.EhNosso(h) && Nativo.IsWindow(h) && Nativo.IsWindowVisible(h) && !Nativo.IsIconic(h)); }
    void AbrirColar()
    {
        var j = NoMouse(); if (j == null) return;
        colarEm = DeFora(); j.Visitar();
        j.TomarFoco();
        j.JsDeFora("window.trocas && trocas.colar(" + JsonSerializer.Serialize(Sistema.Copiados.Lista()) + ")");
    }
    public async void Colar(string id)
    {
        try
        {
            Sistema.Copiados.Copiar(id); await Task.Delay(60);
            if (colarEm == IntPtr.Zero || !Nativo.IsWindow(colarEm)) return;
            Sistema.Janelas.Focar(colarEm);
            for (int i = 0; i < 20 && Nativo.GetForegroundWindow() != colarEm; i++) await Task.Delay(25);
            if (Nativo.GetForegroundWindow() == colarEm) { await Task.Delay(40); Sistema.Tecla.CtrlV(); }
        }
        catch (Exception e) { Dados.Log("colar: " + e.Message); }
    }
    public void VoltarFoco() { if (colarEm != IntPtr.Zero && Nativo.IsWindow(colarEm)) Sistema.Janelas.Focar(colarEm); }

    // ---------- print
    public static string PastaPrint => Path.Combine(Dados.PastaLocal, "print");
    readonly Dictionary<string, (Rectangle ret, Bitmap foto)> prints = new(); IntPtr printDe;
    static void LimparPrints() { try { if (Directory.Exists(PastaPrint)) foreach (var f in Directory.GetFiles(PastaPrint)) File.Delete(f); } catch { } }
    void AbrirPrint()
    {
        if (prints.Count > 0) return;
        printDe = DeFora();
        Directory.CreateDirectory(PastaPrint); LimparPrints();
        var janelasTela = Sistema.Captura.Janelas(JanelasNossas());
        long id = DateTime.Now.Ticks; int n = 0;
        // primeiro a foto de todas as telas, depois as ilhas aparecem por cima
        foreach (var j in janelas) if (j.Ligada) prints[j.Monitor] = (j.Retangulo, Sistema.Captura.Tela(j.Retangulo));
        // 0.34: medidas da área de trabalho inteira, para o recorte passar de uma tela para a outra
        var telas = prints.Values.Select(p => new { x = p.ret.X, y = p.ret.Y, w = p.ret.Width, h = p.ret.Height }).ToList(); var tudo = prints.Values.Select(p => p.ret).DefaultIfEmpty().Aggregate(Rectangle.Union);
        var l = janelasTela.Where(x => x.ret.IntersectsWith(tudo)).Select(x => { var c = Rectangle.Intersect(x.ret, tudo); return new { x = c.X, y = c.Y, w = c.Width, h = c.Height, t = x.titulo }; }).ToList();
        foreach (var j in janelas)
        {
            if (!prints.TryGetValue(j.Monitor, out var b)) continue;
            string arq = id + "-" + n++ + ".bmp"; b.foto.Save(Path.Combine(PastaPrint, arq), System.Drawing.Imaging.ImageFormat.Bmp);
            var r = j.Retangulo; var o = j.Bounds.Location; j.Visitar();
            j.JsDeFora("window.trocas && trocas.print(" + JsonSerializer.Serialize(new { img = "https://print.ilhota.app/" + arq, x = r.X, y = r.Y, w = r.Width, h = r.Height, dy = r.Y - o.Y, telas, janelas = l }) + ")");
        }
        NoMouse()?.TomarFoco();
        Dados.Log("print: aberto em " + prints.Count + " tela(s)");
    }
    // o que mudou numa tela aparece nas outras
    public void PrintVer(Janela de, JsonElement e) { if (prints.Count == 0) return; string s = "window.trocas && trocas.printVer(" + e.GetRawText() + ")"; foreach (var j in janelas) if (j != de) j.JsDeFora(s); }
    public async void Print(Janela de, JsonElement m)
    {
        string acao = m.GetProperty("acao").GetString();
        foreach (var j in janelas) j.JsDeFora("window.trocas && trocas.print(null)");
        try
        {
            if (acao == "cancelar" || prints.Count == 0) return;
            using var foto = Sistema.Captura.Recortar(prints.Values.ToList(), m);
            if (acao == "texto") { string t = await Sistema.Captura.Texto(foto); if (t != "") Clipboard.SetText(t); de.Visitar(); de.JsDeFora("window.trocas && trocas.recado(" + JsonSerializer.Serialize(t != "" ? "Texto copiado" : "Não achei texto nesse pedaço") + ")"); return; }
            string salvo = null;
            if (acao == "salvar") salvo = Sistema.Captura.Salvar(foto);
            Sistema.Captura.Copiar(foto);
            de.Visitar(); de.JsDeFora("window.trocas && trocas.recado(" + JsonSerializer.Serialize(salvo != null ? "Salvo em Imagens, Capturas da Ilhota" : "Print copiado") + ")");
        }
        catch (Exception e) { Dados.Log("print: " + e.Message); de.Visitar(); de.JsDeFora("window.trocas && trocas.recado('Não consegui terminar o print. Tente de novo.')"); }
        finally
        {
            foreach (var x in prints.Values) x.foto.Dispose(); prints.Clear();
            if (printDe != IntPtr.Zero && Nativo.IsWindow(printDe)) Sistema.Janelas.Focar(printDe);
            _ = Task.Delay(1500).ContinueWith(_ => LimparPrints());
        }
    }

    // ---------- explorador
    readonly List<Explorador> exploradores = new();
    public void AbrirPasta(string caminho, string[] marcados = null, bool deFora = false)
    {
        // Win+E com o explorador já aberto e fora da frente: só traz ele
        if (caminho == null && exploradores.Count > 0 && (deFora || !exploradores.Any(x => x.Handle == Nativo.GetForegroundWindow()))) { exploradores[^1].ParaFrente(); return; }
        if (caminho != null && exploradores.Count > 0) { exploradores[^1].AbrirAba(caminho, marcados); return; }
        NovoExplorador(caminho, marcados);
    }
    public void NovoExplorador(string caminho, string[] marcados = null)
    {
        var e = new Explorador(this, caminho, exploradores.LastOrDefault(), marcados); exploradores.Add(e);
        IntPtr h = IntPtr.Zero; e.FormClosed += (_, _) => { exploradores.Remove(e); Sistema.Janelas.Arquivos.Remove(h); }; e.Show(); Sistema.Janelas.Arquivos.Add(h = e.Handle); e.ParaFrente();
    }
    public bool EhExplorador(IntPtr h) => exploradores.Any(x => x.IsHandleCreated && x.Handle == h) || mesas.Any(x => x.IsHandleCreated && x.Handle == h);
    public bool ExploradorLigado => tExplorador;
    public void AbrirAjustes(string secao) { var j = NoMouse(); if (j == null) return; j.TomarFoco(); j.JsDeFora("window.ilhota && ilhota.ajustes(" + JsonSerializer.Serialize(secao) + ")"); }
    public void ConfigDoExplorador(string json) => janelas.FirstOrDefault()?.JsDeFora("window.trocas && trocas.guardar('explorador'," + json + ")");
    void AvisarExploradores(string json) { foreach (var e in exploradores) e.Config(json); }

    // ---------- quem gasta memória dentro da Ilhota (PC > Uso e uma linha no registro a cada meia hora)
    DateTime memoriaNoLog = DateTime.MinValue;
    public async void PartesDaMemoria(Janela j)
    {
        try
        {
            if (ambiente?.IsCompletedSuccessfully != true) return; var l = await Sistema.Gasto.Memoria(ambiente.Result); string s = JsonSerializer.Serialize(l);
            j?.JsDeFora("window.ilhota && ilhota.pcPartes(" + s + ")");
            if ((DateTime.Now - memoriaNoLog).TotalMinutes >= 30) { memoriaNoLog = DateTime.Now; Dados.Log("memória: " + s.Replace("\"", "")); }
        }
        catch (Exception e) { Dados.Log("memória: " + e.Message); }
    }

    // ---------- área de trabalho
    readonly List<JanelaMesa> mesas = new();
    void AcertarMesa(JsonElement cfg)
    {
        bool on = cfg.TryGetProperty("mesa", out var m) && m.ValueKind == JsonValueKind.Object && m.TryGetProperty("pecas", out var p) && p.ValueKind == JsonValueKind.Array && p.GetArrayLength() > 0;
        // sem a escolha gravada (ex.: voltou tudo ao padrão) os ícones também voltam; só mexe se fomos nós que escondemos
        bool sem = cfg.TryGetProperty("mesa", out var m2) && m2.ValueKind == JsonValueKind.Object && m2.TryGetProperty("semIcones", out var si) && si.ValueKind == JsonValueKind.True;
        Sistema.Mesa.Icones(!sem);
        on |= Sistema.Notas.Fora().mesa; // nota adesiva presa na área de trabalho
        if (!on && !editandoMesa) { foreach (var x in mesas) x.Close(); mesas.Clear(); return; }
        if (mesas.Count == 0) foreach (var t in Screen.AllScreens) { var j = new JanelaMesa(this, t); mesas.Add(j); j.Show(); }
        else foreach (var x in mesas) x.Config(cfg.GetRawText());
    }
    // ---------- 0.32: notas. Quem mudou já mostra a mudança; as outras telas recebem a lista.
    readonly List<JanelaMesa> frentes = new();
    public void NotasMudaram(object origem, JsonElement m)
    {
        if (saindo) return;
        if (m.GetProperty("op").GetString() == "pedir") { if (origem is Janela j0) j0.JsDeFora("window.Notas && Notas.receber(" + Sistema.Notas.Json() + ")"); return; }
        string l = Sistema.Notas.Mudar(m); if (l == null) return;
        foreach (var j in janelas) if (j != origem) j.JsDeFora("window.Notas && Notas.receber(" + l + ")");
        foreach (var x in mesas.Concat(frentes)) if (x != origem) x.Notas(l);
        if (m.GetProperty("op").GetString() != "vivo") contexto?.Post(_ => AcertarNotas(), null); // depois desta mensagem: pode fechar a janela que a mandou
    }
    void AcertarNotas()
    {
        if (saindo) return; var (mesa, frente) = Sistema.Notas.Fora();
        if (mesa != mesas.Count > 0) try { using var d = JsonDocument.Parse(Dados.LerConfig()); AcertarMesa(d.RootElement); } catch { }
        if (!frente) { foreach (var x in frentes) x.Close(); frentes.Clear(); }
        else if (frentes.Count == 0) foreach (var t in Screen.AllScreens) { var x = new JanelaMesa(this, t, true); frentes.Add(x); x.Show(); }
        NotasTelaCheia();
    }
    void NotasTelaCheia() { foreach (var x in frentes) x.TelaCheia(cheiosAntes.Contains(x.Monitor)); }
    public void AbrirNotas(string id, string monitor) => (janelas.FirstOrDefault(j => j.Monitor == monitor) ?? janelas.FirstOrDefault())?.JsDeFora("window.ilhota && ilhota.abrirNota(" + JsonSerializer.Serialize(id) + ")");

    // ---------- editar: a Ilhota recolhe, os programas saem da frente e as peças ficam soltas para arrumar
    bool editandoMesa; string mesaAntes;
    public void EditarMesa()
    {
        if (editandoMesa || saindo) return; editandoMesa = true;
        try { using var d = JsonDocument.Parse(Dados.LerConfig()); mesaAntes = d.RootElement.TryGetProperty("mesa", out var m) ? m.GetRawText() : "{}"; AcertarMesa(d.RootElement); } catch { mesaAntes = "{}"; }
        foreach (var j in janelas) j.ForaDeFoco();
        Shell("MinimizeAll"); foreach (var x in mesas) x.Editar(true);
    }
    public void FimDaEdicao(bool salvar)
    {
        if (!editandoMesa) return; editandoMesa = false;
        foreach (var x in mesas) x.Editar(false);
        if (!salvar) MesaMudou(mesaAntes); else try { using var d = JsonDocument.Parse(Dados.LerConfig()); AcertarMesa(d.RootElement); } catch { }
        Shell("UndoMinimizeALL");
    }
    static void Shell(string o)
    {
        try { var t = Type.GetTypeFromProgID("Shell.Application")!; var s = Activator.CreateInstance(t)!; t.InvokeMember(o, System.Reflection.BindingFlags.InvokeMethod, null, s, null); Marshal.ReleaseComObject(s); }
        catch (Exception e) { Dados.Log("área de trabalho: " + e.Message); }
    }
    public void MesaMudou(string json) => janelas.FirstOrDefault()?.JsDeFora("window.trocas && trocas.guardar('mesa'," + json + ")");
    void FecharTrocas()
    {
        Sistema.Encaixe.Parar(); Sistema.NoLugar.Parar(); Sistema.Retratos.Parar();
        foreach (var x in mesas.Concat(frentes).ToArray()) try { x.Close(); } catch { } mesas.Clear(); frentes.Clear();
        foreach (var x in exploradores.ToArray()) try { x.Close(); } catch { }
    }
    // o Explorador do Windows reiniciou e levou as peças junto: volta quando ele estiver de pé
    async void MesaVolta() { await Task.Delay(4000); if (!saindo) RefazerMesa(); }
    bool mesaCaindo; public void MesaCaiu() { if (mesaCaindo || saindo) return; mesaCaindo = true; contexto?.Post(_ => { mesaCaindo = false; MesaVolta(); }, null); }
    void RefazerMesa() { foreach (var x in mesas.Concat(frentes)) x.Close(); mesas.Clear(); frentes.Clear(); AcertarNotas(); try { using var d = JsonDocument.Parse(Dados.LerConfig()); AcertarMesa(d.RootElement); } catch { } }
}
