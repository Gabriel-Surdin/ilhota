using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Ilhota;

// 0.10: letra flutuante. Uma janelinha por cima de tudo com a linha de agora em destaque (estilo karaokê).
// Pega a música que o Windows diz que está tocando (qualquer app) e a letra do LRCLIB (a mesma da aba Música).
sealed class LetraJanela : Form
{
    readonly Gerente gerente;
    WebView2 wv; bool pronta;
    readonly System.Windows.Forms.Timer relogio = new() { Interval = 1000 };
    string chave = ""; int durPedida; DateTime tentarEm; Rectangle inicioArrasto; string tipoArrasto; bool pequena;

    public LetraJanela(Gerente g)
    {
        gerente = g;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; MinimizeBox = false; MaximizeBox = false;
        StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(12, 12, 12);
        relogio.Tick += async (s, e) => await Atualizar();
    }

    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x80; return c; } } // fora do Alt+Tab
    protected override bool ShowWithoutActivation => true;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Nativo.SoFerramenta(Handle);
        try { int semCanto = 1; Nativo.DwmSetWindowAttribute(Handle, 33, ref semCanto, 4); } catch { }
    }

    public async void Mostrar(Screen tela)
    {
        float k = DeviceDpi / 96f; var a = tela.WorkingArea;
        int w = (int)(380 * k), h = (int)(200 * k), m = (int)(16 * k);
        Bounds = new Rectangle(a.Left + (a.Width - w) / 2, a.Bottom - h - m, w, h);
        Recortar();
        Show();
        wv = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(12, 12, 12) };
        Controls.Add(wv);
        try
        {
            await wv.EnsureCoreWebView2Async(await gerente.Ambiente());
            var c = wv.CoreWebView2;
            c.Settings.IsStatusBarEnabled = false; c.Settings.AreDevToolsEnabled = false; c.Settings.AreDefaultContextMenusEnabled = false;
            c.SetVirtualHostNameToFolderMapping("ilhota.app", Path.Combine(Dados.Programa, "interface"), CoreWebView2HostResourceAccessKind.DenyCors);
            c.WebMessageReceived += (s, e) => { try { Mensagem(e.WebMessageAsJson); } catch { } };
            c.NavigationCompleted += async (s, e) =>
            {
                pronta = true; chave = "";
                try { using var cf = JsonDocument.Parse(Dados.LerConfig()); if (cf.RootElement.TryGetProperty("cor", out var cor)) Js("window.letra && letra.cor(" + cor.GetRawText() + ")"); } catch { }
                await Atualizar(); relogio.Start();
            };
            c.Navigate("https://ilhota.app/letra.html");
            Dados.Log("letra flutuante: aberta");
        }
        catch (Exception x) { Dados.Log("letra flutuante: " + x.Message); }
    }

    void Js(string s) { try { if (pronta) wv.CoreWebView2.ExecuteScriptAsync(s); } catch { } }

    async Task Atualizar()
    {
        if (!pronta || IsDisposed) return;
        var m = gerente.UltimaMidia ?? await Sistema.Midia.Agora();
        Js("window.letra && letra.midia(" + JsonSerializer.Serialize(m) + ")");
        if (!(m.TryGetValue("tem", out var tem) && tem is bool t && t)) return;
        string ti = (string)m["titulo"], ar = (string)m["artista"]; int du = (int)m["dur"];
        string nova = ti + "|" + ar;
        // Pergunta de novo se a duração mudou (no instante da troca ela ainda pode ser a da música anterior) ou se a internet falhou
        if (nova == chave && Math.Abs(du - durPedida) <= 4 && DateTime.UtcNow < tentarEm) return;
        chave = nova; durPedida = du; tentarEm = DateTime.MaxValue;
        string site = m.TryGetValue("siteInterno", out var si) ? si as string : "";
        try { var l = await Sistema.Spotify.Letra(ti, ar, "", du, site == "ytmusic" ? () => gerente.LetraDoYouTube(ti) : null); if (l.ContainsKey("erro") && chave == nova) tentarEm = DateTime.UtcNow.AddSeconds(15); if (chave == nova && durPedida == du) Js("window.letra && letra.letra(" + JsonSerializer.Serialize(l) + ")"); }
        catch (Exception x) { Dados.Log("letra flutuante: " + x.Message); }
    }

    void Mensagem(string json)
    {
        using var doc = JsonDocument.Parse(json); var r = doc.RootElement;
        if (!r.TryGetProperty("tipo", out var tp)) return;
        float k = DeviceDpi / 96f;
        switch (tp.GetString())
        {
            case "inicio": inicioArrasto = Bounds; tipoArrasto = r.TryGetProperty("modo", out var md) ? md.GetString() : "mover"; break;
            case "passo":
                {
                    int dx = r.GetProperty("dx").GetInt32(), dy = r.GetProperty("dy").GetInt32();
                    if (tipoArrasto == "tamanho") Size = new Size(Math.Max((int)(240 * k), inicioArrasto.Width + dx), Math.Max((int)(90 * k), inicioArrasto.Height + dy));
                    else Location = new Point(inicioArrasto.X + dx, inicioArrasto.Y + dy);
                    break;
                }
            case "menor":
                {
                    pequena = !pequena;
                    int h = (int)((pequena ? 96 : 200) * k); int baixo = Bottom;
                    Bounds = new Rectangle(Left, baixo - h, Width, h);
                    Js("window.letra && letra.pequena(" + (pequena ? "true" : "false") + ")");
                    break;
                }
            case "fechar": Close(); break;
            case "comando": gerente.ComandoMidia(r.GetProperty("c").GetString(), 0); break;
        }
    }

    void Recortar()
    {
        int raio = 22 * DeviceDpi / 96, d = raio * 2;
        using var p = new System.Drawing.Drawing2D.GraphicsPath();
        p.AddArc(0, 0, d, d, 180, 90); p.AddArc(Width - d, 0, d, d, 270, 90);
        p.AddArc(Width - d, Height - d, d, d, 0, 90); p.AddArc(0, Height - d, d, d, 90, 90); p.CloseFigure();
        var velha = Region; Region = new Region(p); velha?.Dispose();
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (IsHandleCreated) Recortar(); }

    protected override void OnFormClosed(FormClosedEventArgs e) { relogio.Stop(); relogio.Dispose(); Dados.Log("letra flutuante: fechada"); base.OnFormClosed(e); }
}
