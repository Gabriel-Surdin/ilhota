// As peças da área de trabalho (relógio, tempo, calendário…): uma janela transparente por monitor, atrás de todos os
// programas e na frente do papel de parede. Mesmo jeito da ilha: a página diz onde estão as peças e só elas recebem clique.
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;

namespace Ilhota;

sealed class JanelaMesa : Form
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    readonly Gerente gerente; readonly Screen tela; CoreWebView2CompositionController ctl; CoreWebView2 web; IDCompositionDevice dcomp; IDCompositionTarget alvo; IDCompositionVisual visual;
    bool pronta, rastreando, mexendo; IntPtr cursor; string ultimaMidia = ""; readonly System.Windows.Forms.Timer relogio = new() { Interval = 350 }; FileSystemWatcher vigia; int voltas;

    public JanelaMesa(Gerente g, Screen t)
    {
        gerente = g; tela = t; Text = "Ilhota: área de trabalho"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = Color.Black;
        Region = new Region(new Rectangle(0, 0, 1, 1)); Bounds = new Rectangle(t.Bounds.Left, t.Bounds.Top, t.Bounds.Width, t.Bounds.Height - 1); relogio.Tick += (_, _) => Tique();
    }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x80 | 0x00200000 | 0x08000000; return c; } } // fora do Alt+Tab, desenho pela composição, não rouba a frente
    protected override bool ShowWithoutActivation => true;
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Nativo.SoFerramenta(Handle); try { int um = 1; Nativo.DwmSetWindowAttribute(Handle, 33, ref um, 4); } catch { } Fundo(); }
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
            web.NavigationCompleted += (_, _) => { pronta = true; Config(Dados.LerConfig()); relogio.Start(); };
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
            case "mexendo": mexendo = m.GetProperty("sim").GetBoolean(); break;
            case "guardar": gerente.MesaMudou(m.GetProperty("mesa").GetRawText()); break;
            case "midia": gerente.ComandoMidia(m.GetProperty("c").GetString(), 0); break;
            case "foco": Nativo.SetWindowLongPtr(Handle, -20, (IntPtr)(Nativo.GetWindowLongPtr(Handle, -20).ToInt64() & ~0x08000000L)); Activate(); Nativo.SetForegroundWindow(Handle); try { ctl.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { } break;
            case "semFoco": Nativo.SetWindowLongPtr(Handle, -20, (IntPtr)(Nativo.GetWindowLongPtr(Handle, -20).ToInt64() | 0x08000000L)); Fundo(); break;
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
        ConferirLugar();
    }
    // "Mostrar área de trabalho" (Win+D) traz o papel de parede para a frente de tudo, inclusive das peças. Nessa hora elas
    // ficam por cima dele (o Windows só aceita isso de janela "sempre visível"); quando um programa volta, descem para trás.
    bool subiu; int anotados;
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
    static string Classe(IntPtr h) { var s = new StringBuilder(64); GetClassName(h, s, 64); return s.ToString(); }
    bool PapelNaFrente()
    {
        for (IntPtr h = Handle; (h = GetWindow(h, 3 /* a de cima */)) != IntPtr.Zero;)
        {
            if (!Nativo.IsWindowVisible(h) || Classe(h) is not ("WorkerW" or "Progman")) continue;
            var r = Sistema.Captura.Visivel(h); if (Rectangle.Intersect(r, tela.Bounds).Width > 200) return true;
        }
        return false;
    }
    public void ConferirLugar()
    {
        if (mexendo || !IsHandleCreated) return;
        try
        {
            bool sumiu = !Nativo.IsWindowVisible(Handle) || Nativo.IsIconic(Handle); if (sumiu) Nativo.ShowWindow(Handle, 4);
            // o menu Iniciar e a própria ilha por cima não contam como "um programa voltou"
            var f = Nativo.GetForegroundWindow(); GetWindowThreadProcessId(f, out uint dono);
            bool naMesa = f == IntPtr.Zero || Classe(f) is "WorkerW" or "Progman" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow" || dono == Environment.ProcessId && !Sistema.Janelas.Arquivos.Contains(f);
            if (sumiu || PapelNaFrente())
            {
                if (anotados++ < 5) Dados.Log("área de trabalho à mostra: as peças subiram" + (sumiu ? " (o Windows tinha escondido)" : ""));
                Nativo.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0200); subiu = true;
            }
            else if (subiu && !naMesa || !subiu && ++voltas % 40 == 0) { subiu = false; Fundo(); }
        }
        catch { }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0112 && (m.WParam.ToInt64() & 0xFFF0) == 0xF020) { m.Result = IntPtr.Zero; return; }
        if (m.Msg == 0x21 && (Nativo.GetWindowLongPtr(Handle, -20).ToInt64() & 0x08000000) != 0) { m.Result = (IntPtr)3; return; } // clicar numa peça não a leva para a frente dos programas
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
    protected override void OnFormClosed(FormClosedEventArgs e) { relogio.Dispose(); vigia?.Dispose(); try { ctl?.Close(); } catch { } base.OnFormClosed(e); }
}
