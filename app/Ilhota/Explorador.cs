// A janela do explorador da Ilhota. É uma janela normal (barra, Alt+Tab, encaixe), com o desenho todo na página
// explorador.html. A página pede e a resposta volta pelo número do pedido; o trabalho pesado nunca roda na linha da janela.
using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Ilhota;

sealed class Explorador : Form
{
    [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int i, uint dpi);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    const string CASA = "https://ilhota.app/explorador.html", ARQ = "https://arquivo.ilhota.app/";
    readonly Gerente gerente; readonly WebView2 wv = new() { Dock = DockStyle.Fill }; CoreWebView2Environment env; bool pronta; readonly string primeira; readonly List<string> espera = new();
    readonly Dictionary<string, FileSystemWatcher> vigias = new(); readonly System.Windows.Forms.Timer avisar = new() { Interval = 180 }; readonly HashSet<string> mudaram = new();
    CancellationTokenSource procura; readonly Dictionary<int, CancellationTokenSource> andando = new(); string[] arrastados;

    string[] marcar;
    public Explorador(Gerente g, string caminho, Explorador vizinho, string[] marcados = null)
    {
        gerente = g; primeira = caminho; marcar = marcados; Text = "Arquivos"; BackColor = Color.Black; StartPosition = FormStartPosition.Manual; MinimumSize = new Size(560, 400);
        try { Icon = new Icon(Path.Combine(Dados.Programa, "interface", "explorador.ico")); } catch { }
        var a = Screen.FromPoint(Cursor.Position).WorkingArea; float k = DeviceDpi / 96f; int w = Math.Min(a.Width - 40, (int)(1120 * k)), h = Math.Min(a.Height - 40, (int)(700 * k));
        var r = new Rectangle(a.Left + (a.Width - w) / 2, a.Top + (a.Height - h) / 2, w, h);
        try { var p = File.ReadAllText(Lugar).Split(',').Select(int.Parse).ToArray(); var x = new Rectangle(p[0], p[1], p[2], p[3]); if (Screen.AllScreens.Any(t => { var c = Rectangle.Intersect(t.WorkingArea, x); return c.Width > 200 && c.Height > 200; })) r = x; if (p[4] == 1) WindowState = FormWindowState.Maximized; } catch { }
        if (vizinho != null) r.Offset(32, 32);
        Bounds = r; Controls.Add(wv); avisar.Tick += (_, _) => { avisar.Stop(); var l = mudaram.ToArray(); mudaram.Clear(); Js("exp.mudou(" + JsonSerializer.Serialize(l) + ")"); };
    }
    static string Lugar => Path.Combine(Dados.Pasta, "explorador-janela.txt");

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try { int um = 1; Nativo.DwmSetWindowAttribute(Handle, 20, ref um, 4); int redondo = 2; Nativo.DwmSetWindowAttribute(Handle, 33, ref redondo, 4); int cor = 0x262626; Nativo.DwmSetWindowAttribute(Handle, 34, ref cor, 4); } catch { }
        Nativo.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0004 | 0x0010 | 0x0020); // refaz a moldura já sem a barra de título
    }
    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        try
        {
            env = await gerente.Ambiente(); wv.DefaultBackgroundColor = Color.Black; await wv.EnsureCoreWebView2Async(env); if (IsDisposed) return;
            var c = wv.CoreWebView2; c.Settings.IsStatusBarEnabled = false; c.Settings.AreDefaultContextMenusEnabled = false; c.Settings.IsZoomControlEnabled = false; c.Settings.AreBrowserAcceleratorKeysEnabled = false; c.Settings.IsSwipeNavigationEnabled = false;
            c.Settings.AreDevToolsEnabled = File.Exists(Path.Combine(Dados.Pasta, "dev.txt")); c.Settings.IsNonClientRegionSupportEnabled = true;
            c.SetVirtualHostNameToFolderMapping("ilhota.app", Path.Combine(Dados.Programa, "interface"), CoreWebView2HostResourceAccessKind.Allow);
            c.AddWebResourceRequestedFilter(ARQ + "*", CoreWebView2WebResourceContext.All); c.WebResourceRequested += Servir;
            c.NavigationStarting += (_, a) => { if (!a.Uri.StartsWith("https://ilhota.app/")) a.Cancel = true; };
            c.FrameNavigationStarting += (_, a) => { if (!a.Uri.StartsWith(ARQ) && a.Uri != "about:blank") a.Cancel = true; };
            c.NewWindowRequested += (_, a) => a.Handled = true;
            c.WebMessageReceived += Chegou;
            c.NavigationCompleted += (_, _) => { pronta = true; Js("exp.comecar(" + Dados.LerConfig() + "," + JsonSerializer.Serialize(new { caminho = primeira, marcar, max = WindowState == FormWindowState.Maximized, versao = Dados.Versao }) + ")"); foreach (var s in espera) Js(s); espera.Clear(); };
            c.Navigate(CASA);
        }
        catch (Exception x) { Dados.Log("explorador: " + x); }
    }

    void Js(string s) { try { if (pronta) wv.CoreWebView2.ExecuteScriptAsync(s); else espera.Add(s); } catch { } }
    void JsDeFora(string s) { try { if (IsHandleCreated) BeginInvoke(() => Js(s)); } catch { } }
    void Responder(JsonElement n, object o) => JsDeFora("exp.resposta(" + n.GetRawText() + "," + JsonSerializer.Serialize(o) + ")");
    public void Config(string json) => JsDeFora("exp.config(" + json + ")");
    public void AbrirAba(string p, string[] marcados = null) { Js("exp.abrirAba(" + JsonSerializer.Serialize(p) + "," + JsonSerializer.Serialize(marcados) + ")"); ParaFrente(); }
    public void ParaFrente() { if (WindowState == FormWindowState.Minimized) Nativo.ShowWindow(Handle, 9); Activate(); Sistema.Janelas.Focar(Handle); wv.Focus(); }

    // ---------------------------------------------------------------- arquivos para a página: miniaturas, ícones e a espiada
    static readonly Dictionary<string, string> TIPOS = new(StringComparer.OrdinalIgnoreCase) { [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".jfif"] = "image/jpeg", [".gif"] = "image/gif", [".webp"] = "image/webp", [".avif"] = "image/avif", [".bmp"] = "image/bmp", [".ico"] = "image/x-icon", [".svg"] = "image/svg+xml", [".mp4"] = "video/mp4", [".m4v"] = "video/mp4", [".mov"] = "video/mp4", [".webm"] = "video/webm", [".mkv"] = "video/x-matroska", [".mp3"] = "audio/mpeg", [".m4a"] = "audio/mp4", [".aac"] = "audio/aac", [".wav"] = "audio/wav", [".ogg"] = "audio/ogg", [".opus"] = "audio/ogg", [".flac"] = "audio/flac", [".pdf"] = "application/pdf" };
    const string LIVRE = "Access-Control-Allow-Origin: https://ilhota.app\nX-Content-Type-Options: nosniff";
    async void Servir(object s, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var d = e.GetDeferral();
        try
        {
            var u = new Uri(e.Request.Uri); var q = System.Web.HttpUtility.ParseQueryString(u.Query); string p = q["p"] ?? "";
            if (u.AbsolutePath is "/mini" or "/icone")
            {
                int tam = Math.Clamp(int.TryParse(q["s"], out int t) ? t : 96, 16, 512);
                var b = await Sistema.Arquivos.Imagem(p, tam, u.AbsolutePath == "/icone");
                e.Response = b == null || b.Length == 0 ? env.CreateWebResourceResponse(null, 404, "Nada", LIVRE) : env.CreateWebResourceResponse(new MemoryStream(b), 200, "OK", LIVRE + "\nContent-Type: image/png\nCache-Control: max-age=86400");
                return;
            }
            if (!TIPOS.TryGetValue(Path.GetExtension(p), out var tipo) || !File.Exists(p)) { e.Response = env.CreateWebResourceResponse(null, 404, "Nada", LIVRE); return; }
            string faixa = null; try { faixa = e.Request.Headers.Contains("Range") ? e.Request.Headers.GetHeader("Range") : null; } catch { }
            var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); long n = f.Length;
            if (faixa != null && faixa.StartsWith("bytes=") && n > 0)
            {
                var pp = faixa[6..].Split('-'); long de = long.TryParse(pp[0], out long x) ? x : 0, ate = pp.Length > 1 && long.TryParse(pp[1], out long y) ? y : n - 1; ate = Math.Min(Math.Min(ate, n - 1), de + 4 * 1024 * 1024 - 1); // de 4 em 4 MB
                if (de >= n) { f.Dispose(); e.Response = env.CreateWebResourceResponse(null, 416, "Fora", LIVRE); return; }
                var b = new byte[ate - de + 1]; f.Position = de; await f.ReadExactlyAsync(b); f.Dispose();
                e.Response = env.CreateWebResourceResponse(new MemoryStream(b), 206, "Partial Content", LIVRE + $"\nContent-Type: {tipo}\nAccept-Ranges: bytes\nContent-Range: bytes {de}-{ate}/{n}\nContent-Length: {b.Length}"); return;
            }
            e.Response = env.CreateWebResourceResponse(f, 200, "OK", LIVRE + $"\nContent-Type: {tipo}\nAccept-Ranges: bytes\nContent-Length: {n}" + (tipo == "image/svg+xml" ? "\nContent-Security-Policy: script-src 'none'" : ""));
        }
        catch (Exception x) { try { e.Response = env.CreateWebResourceResponse(null, 404, "Nada", LIVRE); } catch { } if (x is not IOException) Dados.Log("explorador (ver): " + x.Message); }
        finally { try { d.Complete(); } catch { } }
    }

    // ---------------------------------------------------------------- pedidos da página
    static string[] Lista(JsonElement m, string k = "itens") => m.TryGetProperty(k, out var l) ? l.EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrEmpty(x)).ToArray() : Array.Empty<string>();
    static string T(JsonElement m, string k) => m.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    static bool B(JsonElement m, string k) => m.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.True;
    void Chegou(object s, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!e.Source.StartsWith("https://ilhota.app/")) return;
        JsonElement m; try { m = JsonDocument.Parse(e.TryGetWebMessageAsString()).RootElement; } catch { return; }
        m.TryGetProperty("n", out var n); string p = T(m, "caminho");
        try
        {
            switch (T(m, "tipo"))
            {
                case "listar": Fundo(n, () => p == "lixeira" ? Sistema.Arquivos.Lixeira() : Sistema.Arquivos.Listar(p, B(m, "ocultos"))); break;
                case "existe": Fundo(n, () => new { ok = Directory.Exists(p), arquivo = File.Exists(p) }); break;
                case "lugares": Fundo(n, Sistema.Arquivos.Lugares); break;
                case "vigiar": Vigiar(Lista(m)); break;
                case "titulo": Text = T(m, "texto") + " - Arquivos"; break;
                case "procurar":
                    {
                        procura?.Cancel(); if (string.IsNullOrWhiteSpace(T(m, "q"))) break; var ct = (procura = new()).Token; string q = T(m, "q"); bool oc = B(m, "ocultos"); var nn = n.Clone();
                        Task.Run(() => Sistema.Arquivos.Procurar(p, q, oc, ct, (l, fim) => { if (!ct.IsCancellationRequested) JsDeFora("exp.achou(" + nn.GetRawText() + "," + JsonSerializer.Serialize(l) + "," + (fim ? "true" : "false") + ")"); })); break;
                    }
                case "liberar": Fundo(n, () => Sistema.Ajudante.LiberarPasta(p)); break;
                case "abrir": Abrir(n, p); break;
                case "abrirCom": Rodar("rundll32.exe", "shell32.dll,OpenAs_RunDLL " + p); break;
                case "terminal": Rodar("cmd.exe", "", p); break;
                case "mostrar": Sistema.NoLugar.Deixar(); Rodar("explorer.exe", "/select,\"" + p + "\""); break;
                case "propriedades": Sistema.MenuDoWindows.Propriedades(Handle, p); break;
                case "menu": { var l = Lista(m); var pt = Cursor.Position; BeginInvoke(() => { bool fez = Sistema.MenuDoWindows.Mostrar(this, l, pt, out bool renomear); Responder(n, new { fez, renomear }); }); break; }
                case "criar": Fundo(n, () => Sistema.Arquivos.Criar(p, T(m, "nome"), B(m, "pasta"))); break;
                case "renomear": Fundo(n, () => Sistema.Arquivos.Renomear(p, T(m, "nome"))); break;
                case "conflitos": Fundo(n, () => { string d = T(m, "destino"); return Lista(m).Where(x => { string a = Path.Combine(d, Path.GetFileName(x.TrimEnd('\\'))); return !a.Equals(x.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) && (File.Exists(a) || Directory.Exists(a)); }).Select(Path.GetFileName).ToArray(); }); break;
                case "fazer": Fazer(n.Clone(), m.Clone()); break;
                case "parar": if (andando.TryGetValue(m.GetProperty("op").GetInt32(), out var cc)) cc.Cancel(); break;
                case "temLixeira": Responder(n, Lista(m).All(Sistema.Arquivos.TemLixeira)); break;
                case "desfazer": { var h = Handle; Sta(n, () => Sistema.Arquivos.Desfazer(h)); break; }
                case "restaurar": Fundo(n, () => Sistema.Arquivos.RestaurarDados(Lista(m))); break;
                case "apagarDaLixeira": Fundo(n, () => Sistema.Arquivos.ApagarDados(Lista(m))); break;
                case "esvaziar": Sta(n, () => { Sistema.Limpeza.EsvaziarLixeira(); return new { ok = true }; }); break;
                case "zipar": Longo(n.Clone(), m, (ct, a) => Sistema.Arquivos.Compactar(Lista(m), ct, a)); break;
                case "extrair": Longo(n.Clone(), m, (ct, a) => Sistema.Arquivos.Extrair(p, ct, a)); break;
                case "tamanho": Longo(n.Clone(), m, (ct, a) => { long q = 0, t = 0; foreach (var x in Lista(m)) t += Sistema.Arquivos.TamanhoDe(x, ct, ref q); return new { t, q, parou = ct.IsCancellationRequested }; }); break;
                case "texto": Fundo(n, () => LerTexto(p)); break;
                case "copiar": Copiar(Lista(m), B(m, "recortar")); Responder(n, true); break;
                case "copiarTexto": Clipboard.SetText(T(m, "texto")); break;
                case "naArea": Responder(n, NaArea()); break;
                case "imagemDaArea": Responder(n, ColarImagem(p)); break;
                case "arrastar": { var l = Lista(m); BeginInvoke(() => Arrastar(l)); break; }
                case "soltos":
                    {
                        var l = arrastados ?? e.AdditionalObjects?.OfType<CoreWebView2File>().Select(f => f.Path).Where(x => !string.IsNullOrEmpty(x)).ToArray() ?? Array.Empty<string>();
                        Js("exp.soltos(" + JsonSerializer.Serialize(l) + "," + JsonSerializer.Serialize(T(m, "destino")) + "," + JsonSerializer.Serialize(T(m, "modo")) + ")"); break;
                    }
                case "guardar": gerente.ConfigDoExplorador(m.GetProperty("explorador").GetRawText()); break;
                case "janela": Janelinha(T(m, "acao"), p); break;
                case "ajustes": gerente.AbrirAjustes("lugar"); break;
            }
        }
        catch (Exception x) { Dados.Log("explorador (" + T(m, "tipo") + "): " + x.Message); if (n.ValueKind == JsonValueKind.Number) Responder(n, new { ok = false, erro = "outro", texto = x.Message }); }
    }
    void Fundo(JsonElement n, Func<object> f) { var nn = n.Clone(); Task.Run(() => { try { Responder(nn, f()); } catch (Exception e) { Dados.Log("explorador: " + e.Message); Responder(nn, new { ok = false, erro = "outro", texto = e.Message }); } }); }
    async void Sta(JsonElement n, Func<object> f) { var nn = n.Clone(); try { Responder(nn, await Sistema.Arquivos.Sta(f)); } catch (Exception e) { Dados.Log("explorador: " + e.Message); Responder(nn, new { ok = false, erro = "outro", texto = e.Message }); } }
    static void Rodar(string exe, string a, string pasta = null) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, a) { UseShellExecute = true, WorkingDirectory = pasta ?? "" });

    // andamento no máximo 10 vezes por segundo
    Action<uint, uint> Andou(int op) { long antes = 0; return (t, f) => { long a = Environment.TickCount64; if (a - antes < 100) return; antes = a; JsDeFora($"exp.andou({op},{t},{f})"); }; }
    async void Longo(JsonElement n, JsonElement m, Func<CancellationToken, Action<uint, uint>, object> f)
    {
        int op = n.GetInt32(); var c = new CancellationTokenSource(); andando[op] = c;
        try { Responder(n, await Task.Run(() => f(c.Token, Andou(op)))); } catch (Exception e) { Responder(n, new { ok = false, erro = "outro", texto = e.Message }); } finally { andando.Remove(op); }
    }
    async void Fazer(JsonElement n, JsonElement m)
    {
        int op = n.GetInt32(); var c = new CancellationTokenSource(); andando[op] = c; var h = Handle; string acao = T(m, "acao"); var l = Lista(m);
        try
        {
            var r = await Sistema.Arquivos.Sta(() => Sistema.Arquivos.FazerGuardando(acao, l, T(m, "destino"), T(m, "conflito"), h, B(m, "doWindows"), c.Token, Andou(op)));
            if (B(m, "daArea") && acao == "mover" && r.ok) try { Clipboard.Clear(); } catch { }
            Responder(n, new { r.ok, r.parou, r.erro, novos = r.feitos.Select(x => x.para).Where(x => x != null).Take(2000), quantos = r.feitos.Count });
        }
        catch (Exception e) { Dados.Log("explorador (" + acao + "): " + e.Message); Responder(n, new { ok = false, erro = "outro", texto = e.Message }); }
        finally { andando.Remove(op); }
    }

    void Abrir(JsonElement n, string p)
    {
        var nn = n.Clone(); var h = Handle;
        Sta(nn, () =>
        {
            // atalho que aponta para uma pasta abre aqui mesmo
            if (p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!); string a = sh.CreateShortcut(p).TargetPath; if (Directory.Exists(a)) return new { ok = true, pasta = a }; } catch { }
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(p) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(p) ?? "", ErrorDialog = false }); return new { ok = true }; }
            catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1155) { return new { ok = false, semApp = true }; }
            catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { return new { ok = true }; } // a pessoa desistiu na pergunta do Windows
            catch (Exception e) { return new { ok = false, texto = e.Message }; }
        });
    }

    static object LerTexto(string p)
    {
        using var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); var b = new byte[Math.Min(f.Length, 200 * 1024)]; int q = f.ReadAtLeast(b, b.Length, false);
        for (int i = 0; i < Math.Min(q, 8000); i++) if (b[i] == 0 && !(q > 1 && (b[0] == 0xFF || b[0] == 0xFE))) return new { binario = true };
        using var r = new StreamReader(new MemoryStream(b, 0, q), new System.Text.UTF8Encoding(false, false), true); string t = r.ReadToEnd();
        if (t.Contains('\uFFFD')) t = System.Text.Encoding.Latin1.GetString(b, 0, q);
        return new { texto = t, cortado = f.Length > q };
    }

    // ---------------------------------------------------------------- copiar, colar e arrastar (conversa com o Windows e os outros programas)
    static DataObject Dado(string[] l, bool recortar) { var d = new DataObject(); var c = new StringCollection(); c.AddRange(l); d.SetFileDropList(c); d.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(recortar ? 2 : 5))); return d; }
    static void Copiar(string[] l, bool recortar) { if (l.Length > 0) Clipboard.SetDataObject(Dado(l, recortar), true, 5, 60); }
    static object NaArea()
    {
        try
        {
            if (Clipboard.ContainsFileDropList()) { bool rec = false; if (Clipboard.GetData("Preferred DropEffect") is MemoryStream s) { var b = new byte[4]; s.Read(b, 0, 4); rec = (b[0] & 2) != 0 && (b[0] & 1) == 0; } return new { itens = Clipboard.GetFileDropList().Cast<string>().ToArray(), recortar = rec }; }
            return new { itens = Array.Empty<string>(), imagem = Clipboard.ContainsImage() };
        }
        catch { return new { itens = Array.Empty<string>() }; }
    }
    static object ColarImagem(string pasta) { using var i = Clipboard.GetImage(); if (i == null) return new { ok = false }; string p = Sistema.Arquivos.Livre(pasta, "Imagem colada.png"); i.Save(p, System.Drawing.Imaging.ImageFormat.Png); return new { ok = true, caminho = p }; }
    void Arrastar(string[] l)
    {
        if (l.Length == 0 || (Control.MouseButtons & MouseButtons.Left) == 0) { Js("exp.arrastou()"); return; }
        arrastados = l; try { DoDragDrop(Dado(l, false), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); } catch (Exception e) { Dados.Log("explorador (arrastar): " + e.Message); }
        // o "soltou" da página chega logo depois: a lista precisa durar um instante
        var t = new System.Windows.Forms.Timer { Interval = 400 }; t.Tick += (_, _) => { t.Stop(); t.Dispose(); arrastados = null; }; t.Start(); Js("exp.arrastou()");
    }

    // ---------------------------------------------------------------- o que muda nas pastas abertas aparece sozinho
    void Vigiar(string[] pastas)
    {
        var mesa = pastas.FirstOrDefault(Sistema.Arquivos.EhMesa); string comum = mesa == null ? null : Sistema.Arquivos.MesaDeTodos; if (comum != null) pastas = pastas.Append(comum).ToArray();
        foreach (var k in vigias.Keys.Except(pastas).ToArray()) { vigias[k].Dispose(); vigias.Remove(k); }
        foreach (var p in pastas) if (!vigias.ContainsKey(p) && Directory.Exists(p))
            try
            {
                var v = new FileSystemWatcher(p) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size, InternalBufferSize = 32768 };
                void M() { try { BeginInvoke(() => { mudaram.Add(p == comum ? mesa : p); if (!avisar.Enabled) avisar.Start(); }); } catch { } }
                v.Created += (_, _) => M(); v.Deleted += (_, _) => M(); v.Renamed += (_, _) => M(); v.Changed += (_, _) => M(); v.Error += (_, _) => M(); v.EnableRaisingEvents = true; vigias[p] = v;
            }
            catch { }
    }

    // ---------------------------------------------------------------- moldura
    void Janelinha(string acao, string p)
    {
        switch (acao)
        {
            case "minimizar": WindowState = FormWindowState.Minimized; break;
            case "maximizar": WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; break;
            case "fechar": Close(); break;
            case "nova": gerente.NovoExplorador(p); break;
            case "topo": Nativo.ReleaseCapture(); BeginInvoke(() => SendMessage(Handle, 0xA1, (IntPtr)12, IntPtr.Zero)); break; // esticar pela borda de cima
        }
    }
    bool eraMax;
    protected override void OnResize(EventArgs e) { base.OnResize(e); bool m = WindowState == FormWindowState.Maximized; if (m != eraMax && WindowState != FormWindowState.Minimized) { eraMax = m; Js("exp.maximizada(" + (m ? "true" : "false") + ")"); } }
    protected override void WndProc(ref Message m)
    {
        // tira a barra de título e mantém o resto da moldura (sombra, cantos, esticar pelas bordas, encaixe)
        if (m.Msg == 0x83 && m.WParam != IntPtr.Zero)
        {
            int topo = Marshal.ReadInt32(m.LParam, 4); base.WndProc(ref m);
            if (Nativo.IsZoomed(Handle)) topo += GetSystemMetricsForDpi(33, (uint)DeviceDpi) + GetSystemMetricsForDpi(92, (uint)DeviceDpi);
            Marshal.WriteInt32(m.LParam, 4, topo); m.Result = IntPtr.Zero; return;
        }
        if (Sistema.MenuDoWindows.Repassar(ref m)) return;
        base.WndProc(ref m);
    }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        try { var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; File.WriteAllText(Lugar, $"{r.X},{r.Y},{r.Width},{r.Height},{(WindowState == FormWindowState.Maximized ? 1 : 0)}"); } catch { }
        base.OnFormClosing(e);
    }
    protected override void OnFormClosed(FormClosedEventArgs e) { procura?.Cancel(); foreach (var v in vigias.Values) v.Dispose(); avisar.Dispose(); base.OnFormClosed(e); try { wv.Dispose(); } catch { } }
}
