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
        Region = new Region(new Rectangle(0, 0, 1, 1)); Bounds = new Rectangle(t.Bounds.Left, t.Bounds.Top, t.Bounds.Width, t.Bounds.Height - 1); relogio.Tick += (_, _) => Tique();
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
    object Area() { var a = Screen.AllScreens.FirstOrDefault(t => t.DeviceName == tela.DeviceName)?.WorkingArea ?? tela.WorkingArea; return new { x = a.X - tela.Bounds.Left, y = a.Y - tela.Bounds.Top, w = a.Width, h = a.Height }; }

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
            case "foco": if (editando) break; Nativo.SetWindowLongPtr(Handle, -20, (IntPtr)(Nativo.GetWindowLongPtr(Handle, -20).ToInt64() & ~0x08000000L)); Nativo.SetForegroundWindow(papel != IntPtr.Zero ? papel : Handle); SetFocus(Handle); try { ctl.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { } break;
            case "semFoco": if (editando) break; Nativo.SetWindowLongPtr(Handle, -20, (IntPtr)(Nativo.GetWindowLongPtr(Handle, -20).ToInt64() | 0x08000000L)); break;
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
        if (++voltas % 6 == 0) Prender();
    }

    // As peças moram dentro da área de trabalho do Windows, por cima dos ícones: tudo o que vem depois (programas, menus do
    // botão direito) fica na frente sozinho, e no Win+D elas continuam lá. Ninguém precisa subir nem descer nada.
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetParent(IntPtr h, IntPtr pai);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Nativo.RECT r);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h, ref Point p);
    [DllImport("user32.dll")] static extern IntPtr SetFocus(IntPtr h);
    const long FILHA = 0x40000000, SOLTA = 0x80000000;
    IntPtr papel; bool editando, fechando; int falhas;
    static IntPtr Pai(IntPtr h) => GetParent(h);
    void Prender()
    {
        if (editando || fechando || !IsHandleCreated) return; var v = Sistema.Mesa.Vista(); if (v == IntPtr.Zero) return; var p = PROVA == 5 ? v : Pai(v); if (p == IntPtr.Zero) return;
        if (p == papel && Pai(Handle) == p) { Lugar(p); return; }
        if (falhas > 5) return;
        long e = Nativo.GetWindowLongPtr(Handle, -16).ToInt64(); Nativo.SetWindowLongPtr(Handle, -16, (IntPtr)(e & ~SOLTA | FILHA));
        if (SetParent(Handle, p) == IntPtr.Zero && Pai(Handle) != p) { Nativo.SetWindowLongPtr(Handle, -16, (IntPtr)(e & ~FILHA | SOLTA)); if (falhas++ == 0) Dados.Log("área de trabalho: o Windows não deixou prender as peças (" + Marshal.GetLastWin32Error() + ")"); Fundo(); return; }
        Camada(); papel = p; Lugar(p, true); Dados.Log("área de trabalho: peças presas em " + tela.DeviceName);
    }
    static readonly int PROVA = int.TryParse(Environment.GetEnvironmentVariable("ILHOTA_PROVA"), out int pv) ? pv : 0;
    [StructLayout(LayoutKind.Sequential)] struct BLEND { public byte op, fl, alfa, fmt; }
    [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr tela, IntPtr pos, ref Size tam, IntPtr de, ref Point src, uint cor, ref BLEND b, uint f);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint cor, byte alfa, uint f);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr h); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr h); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    void Camada()
    {
        if (PROVA < 2) return; if (PROVA == 5) return; if (PROVA == 6) { Nativo.SetWindowLongPtr(Handle, -20, (IntPtr)(Nativo.GetWindowLongPtr(Handle, -20).ToInt64() | 0x20)); return; }
        Nativo.SetWindowLongPtr(Handle, -20, (IntPtr)(Nativo.GetWindowLongPtr(Handle, -20).ToInt64() | 0x80000)); Dados.Log("prova: ex " + Nativo.GetWindowLongPtr(Handle, -20).ToInt64().ToString("x"));
        if (PROVA == 3) SetLayeredWindowAttributes(Handle, 0, 255, 2);
        if (PROVA == 2)
        {
            using var b = new Bitmap(tela.Bounds.Width, tela.Bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(b)) { g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy; g.Clear(Color.FromArgb(1, 0, 0, 0)); }
            var d = CreateCompatibleDC(IntPtr.Zero); var hb = b.GetHbitmap(Color.FromArgb(0)); var velho = SelectObject(d, hb); var t = b.Size; var o = Point.Empty; var bl = new BLEND { alfa = 255, fmt = 1 };
            bool ok = UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, ref t, d, ref o, 0, ref bl, 2); Dados.Log("prova: camada " + ok + " " + Marshal.GetLastWin32Error()); SelectObject(d, velho); DeleteObject(hb); DeleteDC(d);
        }
    }
    void Lugar(IntPtr p, bool sempre = false)
    {
        var o = tela.Bounds.Location; ScreenToClient(p, ref o); GetWindowRect(Handle, out var r); var q = new Rectangle(tela.Bounds.Left, tela.Bounds.Top, tela.Bounds.Width, tela.Bounds.Height - 1);
        if (!sempre && r.L == q.Left && r.T == q.Top && r.R == q.Right && r.B == q.Bottom && Nativo.IsWindowVisible(Handle)) return;
        Nativo.SetWindowPos(Handle, IntPtr.Zero /* por cima dos ícones */, o.X, o.Y, q.Width, q.Height, 0x0010 | 0x0020 | 0x0040);
    }
    void Soltar()
    {
        long e = Nativo.GetWindowLongPtr(Handle, -16).ToInt64(); if (Pai(Handle) != IntPtr.Zero) SetParent(Handle, IntPtr.Zero); Nativo.SetWindowLongPtr(Handle, -16, (IntPtr)(e & ~FILHA | SOLTA)); papel = IntPtr.Zero;
        Nativo.SetWindowPos(Handle, new IntPtr(-1), tela.Bounds.Left, tela.Bounds.Top, tela.Bounds.Width, tela.Bounds.Height - 1, 0x0010 | 0x0020 | 0x0040);
    }
    // o Explorador reiniciou: o Windows destrói junto o que pertencia a ele
    protected override void OnHandleDestroyed(EventArgs e) { base.OnHandleDestroyed(e); if (!Disposing && !fechando && !RecreatingHandle && papel != IntPtr.Zero) gerente.MesaCaiu(); }
    protected override void OnFormClosing(FormClosingEventArgs e) { fechando = true; base.OnFormClosing(e); }

    public void Editar(bool sim)
    {
        if (editando == sim) return; editando = sim;
        long ex = Nativo.GetWindowLongPtr(Handle, -20).ToInt64();
        Nativo.SetWindowLongPtr(Handle, -20, (IntPtr)(sim ? ex & ~0x08000000L : ex | 0x08000000L));
        if (sim) Soltar();
        if (sim) { if (tela.Primary) { Activate(); Nativo.SetForegroundWindow(Handle); try { ctl?.MoveFocus(CoreWebView2MoveFocusReason.Programmatic); } catch { } } } else Prender();
        Js("mesa.editar(" + (sim ? "true" : "false") + ")");
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0112 && (m.WParam.ToInt64() & 0xFFF0) == 0xF020) { m.Result = IntPtr.Zero; return; }
        if (m.Msg == 0x21 && !editando && (Nativo.GetWindowLongPtr(Handle, -20).ToInt64() & 0x08000000) != 0) { m.Result = (IntPtr)3; return; } // clicar numa peça não a leva para a frente dos programas
        if (m.Msg == 0x14 && PROVA >= 1) { m.Result = (IntPtr)1; return; }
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
