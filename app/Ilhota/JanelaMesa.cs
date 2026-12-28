// As peças da área de trabalho (relógio, tempo, calendário…): uma janela transparente por monitor, atrás de todos os
// programas e na frente do papel de parede. Mesmo jeito da ilha: a página diz onde estão as peças e só elas recebem clique.
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace Ilhota;

sealed class JanelaMesa : Form
{
    readonly Gerente gerente; readonly Screen tela; CoreWebView2CompositionController ctl; CoreWebView2 web; IDCompositionDevice dcomp; IDCompositionTarget alvo; IDCompositionVisual visual;
    bool pronta, rastreando; IntPtr cursor; string ultimaMidia = ""; readonly System.Windows.Forms.Timer relogio = new() { Interval = 350 }; FileSystemWatcher vigia; int voltas;

    public JanelaMesa(Gerente g, Screen t)
    {
        gerente = g; tela = t; Text = "Ilhota: área de trabalho"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.Black;
        Region = new Region(new Rectangle(0, 0, 1, 1)); Bounds = new Rectangle(t.Bounds.Left, t.Bounds.Top, t.Bounds.Width, t.Bounds.Height - 1); relogio.Tick += (_, _) => Tique(); Sistema.Janelas.MudouFrente += MudouFrente;
    }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x80 | 0x00200000 | 0x08000000; return c; } } // fora do Alt+Tab, desenho pela composição, não rouba a frente
    protected override bool ShowWithoutActivation => true;
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Nativo.SoFerramenta(Handle); try { int um = 1; Nativo.DwmSetWindowAttribute(Handle, 33, ref um, 4); } catch { } papel = IntPtr.Zero; Prender(); }
    void Fundo() => Nativo.SetWindowPos(Handle, new IntPtr(1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        try
        {
            var env = await gerente.Ambiente(); if (IsDisposed) return; ctl = await env.CreateCoreWebView2CompositionControllerAsync(Handle);
            dcomp = Composicao.NovoDispositivo(); alvo = dcomp.CreateTargetForHwnd(Handle, true); visual = dcomp.CreateVisual(); alvo.SetRoot(visual); ctl.RootVisualTarget = visual; dcomp.Commit();
            ctl.DefaultBackgroundColor = Color.Transparent; ctl.Bounds = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height); ctl.IsVisible = true; ctl.CursorChanged += (_, _) => { try { cursor = ctl.Cursor; Nativo.SetCursor(cursor); } catch { } };
            web = ctl.CoreWebView2; web.Settings.IsStatusBarEnabled = false; web.Settings.AreDefaultContextMenusEnabled = false; web.Settings.IsZoomControlEnabled = false; web.Settings.AreDevToolsEnabled = false;
            web.SetVirtualHostNameToFolderMapping("ilhota.app", Path.Combine(Dados.Programa, "interface"), CoreWebView2HostResourceAccessKind.DenyCors);
            web.NavigationStarting += (_, a) => { if (!a.Uri.StartsWith("https://ilhota.app/")) a.Cancel = true; }; web.NewWindowRequested += (_, a) => a.Handled = true;
            web.WebMessageReceived += (_, a) => { if (a.Source.StartsWith("https://ilhota.app/")) try { Mensagem(JsonDocument.Parse(a.TryGetWebMessageAsString()).RootElement); } catch (Exception x) { Dados.Log("mesa: " + x.Message); } };
            web.NavigationCompleted += (_, _) => { pronta = true; Config(Dados.LerConfig()); if (editando) Js("mesa.editar(true)"); relogio.Start(); };
            web.Navigate("https://ilhota.app/mesa.html");
        }
        catch (Exception x) { Dados.Log("mesa: " + x); }
    }
    void Js(string s) { try { if (pronta) web.ExecuteScriptAsync(s); } catch { } }
    public void Config(string json) { Js("mesa.config(" + json + "," + JsonSerializer.Serialize(new { area = Area(), chave = tela.Bounds.Left + ":" + tela.Bounds.Width, principal = tela.Primary, telas = Screen.AllScreens.Select(t => t.Bounds.Left + ":" + t.Bounds.Width) }) + ")"); }
    object Area() { var a = Screen.AllScreens.FirstOrDefault(t => t.DeviceName == tela.DeviceName)?.WorkingArea ?? tela.WorkingArea; return new { x = a.X - Left, y = a.Y - Top, w = a.Width, h = a.Height }; }

    void Mensagem(JsonElement m)
    {
        switch (m.GetProperty("tipo").GetString())
        {
            case "forma":
                {
                    using var p = new System.Drawing.Drawing2D.GraphicsPath(System.Drawing.Drawing2D.FillMode.Winding);
                    foreach (var r in m.GetProperty("partes").EnumerateArray()) p.AddRectangle(new RectangleF(r.GetProperty("x").GetSingle(), r.GetProperty("y").GetSingle(), r.GetProperty("w").GetSingle(), r.GetProperty("h").GetSingle()));
                    var v = Region; Region = p.PointCount > 0 ? new Region(p) : new Region(new Rectangle(0, 0, 1, 1)); v?.Dispose(); break;
                }
            case "fimEdicao": gerente.FimDaEdicao(m.GetProperty("salvar").GetBoolean()); break;
            case "guardar": gerente.MesaMudou(m.GetProperty("mesa").GetRawText()); break;
            case "midia": gerente.ComandoMidia(m.GetProperty("c").GetString(), 0); break;
            case "foco": if (editando) break; Nativo.SetWindowLongPtr(Handle, -20, (IntPtr)(Nativo.GetWindowLongPtr(Handle, -20).ToInt64() & ~0x08000000L)); Activate(); Nativo.SetForegroundWindow(Handle); try { ctl.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { } break;
            case "semFoco": if (editando) break; Nativo.SetWindowLongPtr(Handle, -20, (IntPtr)(Nativo.GetWindowLongPtr(Handle, -20).ToInt64() | 0x08000000L)); Fundo(); break;
            case "atalhos": Atalhos(); break;
            case "abrir":
                {
                    string p = m.GetProperty("caminho").GetString(); // só o que está na área de trabalho
                    if (!Pastas().Any(d => p.StartsWith(d + "\\", StringComparison.OrdinalIgnoreCase))) break;
                    if (Directory.Exists(p)) gerente.AbrirPasta(p); else Sistema.Indice.Abrir(p); break;
                }
        }
    }
    static string[] Pastas() => new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) }.Where(Directory.Exists).ToArray();
    void Atalhos()
    {
        if (vigia == null) try { vigia = new FileSystemWatcher(Pastas()[0]) { EnableRaisingEvents = true }; void M() { try { BeginInvoke(Atalhos); } catch { } } vigia.Created += (_, _) => M(); vigia.Deleted += (_, _) => M(); vigia.Renamed += (_, _) => M(); } catch { }
        _ = Sistema.Arquivos.Sta(() =>
        {
            var l = Pastas().SelectMany(d => new DirectoryInfo(d).EnumerateFileSystemInfos()).Where(x => (x.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0).OrderBy(x => x is DirectoryInfo ? 0 : 1).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).Take(80)
                .Select(x => new { caminho = x.FullName, nome = x.Extension.ToLowerInvariant() is ".lnk" or ".url" ? Path.GetFileNameWithoutExtension(x.Name) : x.Name, pasta = x is DirectoryInfo, icone = x is DirectoryInfo ? "" : Sistema.Indice.Icone(x.FullName, 64) }).ToList();
            try { BeginInvoke(() => Js("mesa.atalhos(" + JsonSerializer.Serialize(l) + ")")); } catch { } return 0;
        });
    }

    void Tique()
    {
        if (gerente.UltimaMidia is { } md) { string s = JsonSerializer.Serialize(md); if (s != ultimaMidia) { ultimaMidia = s; Js("mesa.midia(" + s + ")"); } }
        if (++voltas % 6 == 0) Prender(); Conferir();
    }

    // As peças pertencem à área de trabalho do Windows: a janela tem o papel de parede como dona. Assim tudo o
    // mais (programas, menus do botão direito) fica por cima sozinho, sem a Ilhota ficar trocando a ordem.
    IntPtr papel; bool editando, fechando;
    void Prender()
    {
        if (editando || !IsHandleCreated) return;
        var p = Nativo.FindWindow("Progman", null); if (p == IntPtr.Zero || p == papel && Nativo.IsWindowVisible(Handle)) return;
        papel = p; Nativo.SetWindowLongPtr(Handle, -8, p); if (Visible && !Nativo.IsWindowVisible(Handle)) Nativo.ShowWindow(Handle, 4); Fundo();
    }
    // Win+D traz o papel de parede para a frente até do que pertence a ele. Só nessa hora as peças sobem; assim que um
    // programa volta, descem. Com um menu aberto ninguém se mexe, e não insiste: brigar pela ordem é o que fazia piscar.
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    static string Classe(IntPtr h) { var s = new StringBuilder(64); GetClassName(h, s, 64); return s.ToString(); }
    bool subiu; int tentou, anotados; IntPtr frente;
    void MudouFrente() { if (IsHandleCreated && !IsDisposed) BeginInvoke(async () => { foreach (int ms in new[] { 0, 60, 150, 300 }) { await Task.Delay(ms); if (IsDisposed || fechando) return; Conferir(); } }); }
    bool PapelNaFrente()
    {
        for (IntPtr h = Handle; (h = GetWindow(h, 3 /* a de cima */)) != IntPtr.Zero;)
            if (Nativo.IsWindowVisible(h) && Classe(h) is ("WorkerW" or "Progman") && Rectangle.Intersect(Sistema.Captura.Visivel(h), tela.Bounds).Width > 200) return true;
        return false;
    }
    void Conferir()
    {
        if (editando || !IsHandleCreated) return;
        try
        {
            var menu = Nativo.FindWindow("#32768", null); if (menu != IntPtr.Zero && Nativo.IsWindowVisible(menu)) return;
            var f = Nativo.GetForegroundWindow(); if (f != frente) { frente = f; tentou = 0; }
            bool sumiu = !Nativo.IsWindowVisible(Handle) || Nativo.IsIconic(Handle);
            if (sumiu || PapelNaFrente())
            {
                if (tentou++ >= 3) return; if (sumiu) Nativo.ShowWindow(Handle, 4);
                if (anotados++ < 5) Dados.Log("área de trabalho à mostra: as peças subiram" + (sumiu ? " (o Windows tinha escondido)" : ""));
                Nativo.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0200); subiu = true; return;
            }
            if (!subiu) return; if (ProgramaAberto()) { Descer(); return; } GetWindowThreadProcessId(f, out uint dono); // o menu Iniciar e a própria ilha não contam como "um programa voltou"
            if (f == IntPtr.Zero || Classe(f) is "WorkerW" or "Progman" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow" || dono == Environment.ProcessId && !Sistema.Janelas.Arquivos.Contains(f)) return;
            Descer();
        }
        catch { }
    }
    void Descer() { subiu = false; if (anotados < 6) Dados.Log("área de trabalho coberta: as peças desceram"); Nativo.SetWindowPos(Handle, new IntPtr(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0200); Fundo(); }
    // um programa voltou à tela mesmo sem ninguém clicar nele (o segundo Win+D)
    bool ProgramaAberto()
    {
        int cont = 0;
        for (IntPtr h = GetWindow(Handle, 0 /* a primeira de todas */); h != IntPtr.Zero && cont++ < 2000; h = GetWindow(h, 2))
        {
            if (h == Handle || !Nativo.IsWindowVisible(h) || Nativo.IsIconic(h)) continue; string c = Classe(h);
            var r = Rectangle.Intersect(Sistema.Captura.Visivel(h), tela.Bounds); if (r.Width < 80 || r.Height < 60) continue;
            if (c is "WorkerW" or "Progman") return false; // daqui para baixo o papel de parede tapa
            long ex = Nativo.GetWindowLongPtr(h, -20).ToInt64(); if ((ex & (0x8L | 0x80 | 0x20)) != 0 || (Nativo.GetWindowLongPtr(h, -16).ToInt64() & 0xC00000) != 0xC00000 && (ex & 0x40000) == 0) continue;
            if (DwmGetWindowAttribute(h, 14, out int oculta, 4) == 0 && oculta != 0) continue; return true;
        }
        return false;
    }
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int t);
    // o Explorador reiniciou: o Windows destrói junto o que pertencia a ele
    protected override void OnHandleDestroyed(EventArgs e) { base.OnHandleDestroyed(e); if (!Disposing && !fechando && papel != IntPtr.Zero && !Nativo.IsWindow(papel)) gerente.MesaCaiu(); }
    protected override void OnFormClosing(FormClosingEventArgs e) { fechando = true; base.OnFormClosing(e); }

    public void Editar(bool sim)
    {
        if (editando == sim) return; editando = sim; subiu = false; tentou = 0;
        long ex = Nativo.GetWindowLongPtr(Handle, -20).ToInt64();
        Nativo.SetWindowLongPtr(Handle, -20, (IntPtr)(sim ? ex & ~0x08000000L : ex | 0x08000000L));
        Nativo.SetWindowPos(Handle, new IntPtr(sim ? -1 : -2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0200);
        if (sim) { if (tela.Primary) { Activate(); Nativo.SetForegroundWindow(Handle); try { ctl?.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { } } } else Fundo();
        Js("mesa.editar(" + (sim ? "true" : "false") + ")");
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0112 && (m.WParam.ToInt64() & 0xFFF0) == 0xF020) { m.Result = IntPtr.Zero; return; }
        if (m.Msg == 0x21 && !editando && (Nativo.GetWindowLongPtr(Handle, -20).ToInt64() & 0x08000000) != 0) { m.Result = (IntPtr)3; return; } // clicar numa peça não a leva para a frente dos programas
        if (Mouse(ref m)) return; base.WndProc(ref m);
    }
    protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Js("mesa.saiu()"); }
    bool Mouse(ref Message m)
    {
        int msg = m.Msg; if (ctl == null) return false;
        if (msg == 0x20 && (m.LParam.ToInt64() & 0xFFFF) == 1 && cursor != IntPtr.Zero) { Nativo.SetCursor(cursor); m.Result = (IntPtr)1; return true; }
        if (msg == 0x2A3) { rastreando = false; try { ctl.SendMouseInput(CoreWebView2MouseEventKind.Leave, 0, 0, Point.Empty); } catch { } return true; }
        if (msg < 0x200 || msg > 0x20E) return false;
        long w = m.WParam.ToInt64(), l = m.LParam.ToInt64(); var p = new Point((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF)); bool roda = msg is 0x20A or 0x20E; if (roda) p = PointToClient(p);
        uint dados = roda ? (uint)(short)((w >> 16) & 0xFFFF) : msg is 0x20B or 0x20C or 0x20D ? (uint)((w >> 16) & 0xFFFF) : 0u;
        if (msg == 0x200 && !rastreando) { var t = new Nativo.TRACKMOUSEEVENT { cbSize = Marshal.SizeOf<Nativo.TRACKMOUSEEVENT>(), dwFlags = 2, hwnd = Handle }; Nativo.TrackMouseEvent(ref t); rastreando = true; }
        if (msg is 0x201 or 0x204) Nativo.SetCapture(Handle); if (msg is 0x202 or 0x205) Nativo.ReleaseCapture();
        try { ctl.SendMouseInput((CoreWebView2MouseEventKind)msg, (CoreWebView2MouseEventVirtualKeys)(w & 0xFFFF), dados, p); } catch { } m.Result = IntPtr.Zero; return true;
    }
    protected override void OnFormClosed(FormClosedEventArgs e) { relogio.Dispose(); vigia?.Dispose(); try { ctl?.Close(); } catch { } base.OnFormClosed(e); Sistema.Janelas.MudouFrente -= MudouFrente; }
}
