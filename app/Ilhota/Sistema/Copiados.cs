// Prateleira > Copiados: o mesmo histórico do Win+V. Com o histórico do Windows ligado, a lista É a do Windows
// (tirar/limpar aqui também tira de lá). Desligado, a ilha guarda a lista dela até desligar o PC (como o Win+V faz).
// Fixados ficam para sempre em %APPDATA%\Ilhota\copiados-fixos.json.
// Respeita quem pede para não ser guardado (gerenciadores de senha marcam o que copiam).
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.Json;
using WinClip = Windows.ApplicationModel.DataTransfer;

namespace Ilhota.Sistema;

static class Copiados
{
    [DllImport("user32.dll", SetLastError = true)] static extern bool AddClipboardFormatListener(IntPtr h);
    const int WM_CLIPBOARDUPDATE = 0x031D, MAX = 40;

    sealed class Ouvinte : NativeWindow
    {
        public Ouvinte() { CreateHandle(new CreateParams { Parent = new IntPtr(-3) /* HWND_MESSAGE */ }); AddClipboardFormatListener(Handle); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_CLIPBOARDUPDATE) Atualizar();
            base.WndProc(ref m);
        }
    }

    public sealed class Item
    {
        public string id { get; set; } = "";
        public string tipo { get; set; } = "texto"; // texto | link | imagem
        public string texto { get; set; } = "";
        public string mini { get; set; } = "";     // imagem pequena (data:)
        public string arquivo { get; set; } = "";  // imagem inteira em disco
        public long quando { get; set; }
        public bool fixo { get; set; }
    }

    static Ouvinte ouvinte;
    // histórico do Windows (Win+V): id → item, para copiar de novo / tirar
    static readonly Dictionary<string, WinClip.ClipboardHistoryItem> doWindows = new();
    static bool usandoWindows, avisouSemHistorico; static int falhas;
    public static bool HistoricoDoWindows => usandoWindows;
    static string ArquivoSessao => Path.Combine(Dados.Pasta, "copiados-sessao.json");
    static long Boot => (DateTimeOffset.Now.ToUnixTimeMilliseconds() - Environment.TickCount64) / 120000; // muda só quando o PC reinicia
    static readonly List<Item> itens = new();
    static string ignorar; // o que a própria ilha acabou de copiar (não duplica)
    public static Action Mudou;
    static string Pasta => Path.Combine(Dados.Pasta, "copiados");
    static string ArquivoFixosLocal => Path.Combine(Dados.Pasta, "copiados-fixos.json");
    // 0.11: com a Prateleira no Google Drive, os fixados também ficam lá (Meu Drive\Ilhota\_copiados): aparecem nos dois PCs
    static string PastaFixos { get { var p = Prateleira.Pasta(); if (p == null) return null; var d = Path.Combine(p, "_copiados"); try { Directory.CreateDirectory(d); File.SetAttributes(d, File.GetAttributes(d) | FileAttributes.Hidden); } catch { } return d; } }
    static string ArquivoFixos { get { var d = PastaFixos; return d == null ? ArquivoFixosLocal : Path.Combine(d, "fixos.json"); } }

    public static void Iniciar()
    {
        try
        {
            // até a 0.9 o id era número: vira texto
            string arqFixos = File.Exists(ArquivoFixos) ? ArquivoFixos : ArquivoFixosLocal; // primeira vez no Drive: traz os de antes
            if (File.Exists(arqFixos)) itens.AddRange(JsonSerializer.Deserialize<List<Item>>(System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(arqFixos), @"""id"":\s*(\d+)", @"""id"":""i:$1""")) ?? new());
            foreach (var i in itens.Where(i => i.tipo == "imagem" && i.arquivo != "" && !File.Exists(i.arquivo)))
            {
                var d = PastaFixos; if (d != null) { var c = Path.Combine(d, Path.GetFileName(i.arquivo)); if (File.Exists(c)) i.arquivo = c; }
            }
            if (arqFixos == ArquivoFixosLocal && ArquivoFixos != ArquivoFixosLocal) { foreach (var i in itens.Where(x => x.fixo)) LevarImagem(i); SalvarFixos(); }
            // a lista desta sessão do PC (sobrevive às atualizações da ilha; some quando o PC reinicia)
            try
            {
                if (File.Exists(ArquivoSessao))
                {
                    var sess = JsonSerializer.Deserialize<Sessao>(File.ReadAllText(ArquivoSessao));
                    if (sess != null && Math.Abs(sess.boot - Boot) <= 1) foreach (var i in sess.itens) if (!itens.Any(x => x.id == i.id)) itens.Add(i);
                }
            }
            catch { }
            ouvinte = new Ouvinte();
            _ = DoWindows();
            // imagens antigas que não estão fixadas: apaga (só a sessão atual guarda)
            if (Directory.Exists(Pasta))
                foreach (var f in Directory.GetFiles(Pasta)) if (!itens.Any(i => i.arquivo == f)) try { File.Delete(f); } catch { }
        }
        catch (Exception e) { Dados.Log("copiados (iniciar): " + e.Message); }
    }

    sealed class Sessao { public long boot { get; set; } public List<Item> itens { get; set; } = new(); }
    static void SalvarSessao()
    {
        try { lock (itens) File.WriteAllText(ArquivoSessao, JsonSerializer.Serialize(new Sessao { boot = Boot, itens = itens.Where(i => !i.fixo && !i.id.StartsWith("w:")).ToList() })); } catch { }
    }

    // Lê o histórico do Win+V. Devolve false se estiver desligado ou o Windows não deixar (aí vale a lista da ilha).
    static async Task<bool> DoWindows()
    {
        try
        {
            if (!WinClip.Clipboard.IsHistoryEnabled())
            {
                if (!avisouSemHistorico) { avisouSemHistorico = true; Dados.Log("copiados: histórico do Windows (Win+V) desligado; usando a lista da ilha"); }
                usandoWindows = false; return false;
            }
            var r = await WinClip.Clipboard.GetHistoryItemsAsync();
            if (r.Status != WinClip.ClipboardHistoryItemsResultStatus.Success)
            {
                if (!avisouSemHistorico) { avisouSemHistorico = true; Dados.Log("copiados: o Windows não deixou ler o histórico (" + r.Status + ")"); }
                usandoWindows = false; return false;
            }
            var novos = new List<Item>();
            var mapa = new Dictionary<string, WinClip.ClipboardHistoryItem>();
            foreach (var h in r.Items)
            {
                var v = h.Content; string id = "w:" + h.Id;
                mapa[id] = h;
                var it = new Item { id = id, quando = h.Timestamp.ToUnixTimeMilliseconds() };
                try
                {
                    if (v.Contains(WinClip.StandardDataFormats.Text))
                    {
                        string t = await v.GetTextAsync(); if (string.IsNullOrWhiteSpace(t)) continue;
                        if (t.Length > 5000) t = t[..5000];
                        bool link = Uri.TryCreate(t.Trim(), UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https") && !t.Trim().Contains(' ');
                        it.tipo = link ? "link" : "texto"; it.texto = t;
                    }
                    else if (v.Contains(WinClip.StandardDataFormats.Bitmap))
                    {
                        Directory.CreateDirectory(Pasta);
                        string arq = Path.Combine(Pasta, "w-" + string.Concat(h.Id.Where(char.IsLetterOrDigit)) + ".png");
                        var antigo = itens.FirstOrDefault(x => x.id == id);
                        if (antigo != null && antigo.mini != "") { it.tipo = "imagem"; it.mini = antigo.mini; it.arquivo = antigo.arquivo; it.texto = antigo.texto; }
                        else
                        {
                            var rs = await v.GetBitmapAsync();
                            using var st = await rs.OpenReadAsync();
                            // a imagem do histórico pode vir num formato que o .NET não abre direto: o Windows converte para PNG
                            var dec = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(st);
                            using var sb = await dec.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied);
                            using var png = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                            var enc = await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.PngEncoderId, png);
                            enc.SetSoftwareBitmap(sb); await enc.FlushAsync();
                            png.Seek(0);
                            using var img = Image.FromStream(png.AsStreamForRead());
                            img.Save(arq, ImageFormat.Png);
                            it.tipo = "imagem"; it.arquivo = arq; it.mini = Mini(img); it.texto = $"{img.Width} × {img.Height}";
                        }
                    }
                    else continue;
                }
                catch (Exception e) { if (falhas++ < 10) Dados.Log("copiados (Win+V): item " + string.Join(",", v.AvailableFormats.Take(4)) + " não deu: " + e.Message); continue; }
                novos.Add(it);
            }
            lock (itens)
            {
                // fixados da ilha ficam; o resto vem do Windows
                var fixos = itens.Where(i => i.fixo).ToList();
                foreach (var n in novos) { var f = fixos.FirstOrDefault(x => x.tipo != "imagem" && x.texto == n.texto); if (f != null) { f.quando = Math.Max(f.quando, n.quando); n.id = ""; } }
                itens.Clear(); itens.AddRange(fixos); itens.AddRange(novos.Where(n => n.id != ""));
                doWindows.Clear(); foreach (var kv in mapa) doWindows[kv.Key] = kv.Value;
            }
            usandoWindows = true;
            Mudou?.Invoke();
            return true;
        }
        catch (Exception e) { if (!avisouSemHistorico) { avisouSemHistorico = true; Dados.Log("copiados (Win+V): " + e.Message); } usandoWindows = false; return false; }
    }

    public static void Recarregar() { if (usandoWindows) _ = DoWindows(); }
    public static List<Item> Lista() { lock (itens) return itens.OrderByDescending(i => i.fixo).ThenByDescending(i => i.quando).ToList(); }

    // o Windows leva um instante para pôr o item novo no histórico dele
    static async void Atualizar()
    {
        try
        {
            await Task.Delay(250);
            if (await DoWindows()) { await Task.Delay(1200); await DoWindows(); return; }
            Leu();
        }
        catch (Exception e) { Dados.Log("copiados: " + e.Message); }
    }

    static void Leu()
    {
        var d = Clipboard.GetDataObject(); if (d == null) return;
        // quem copiou pediu para não guardar (senha, por exemplo)
        if (d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || d.GetDataPresent("Clipboard Viewer Ignore")) return;
        if (d.GetDataPresent("CanIncludeInClipboardHistory") && d.GetData("CanIncludeInClipboardHistory") is MemoryStream ms && ms.Length >= 4 && BitConverter.ToInt32(ms.ToArray(), 0) == 0) return;
        Item novo = null;
        if (Clipboard.ContainsText())
        {
            string t = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(t)) return;
            if (t.Length > 5000) t = t[..5000];
            if (t == ignorar) { ignorar = null; return; }
            bool link = Uri.TryCreate(t.Trim(), UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https") && !t.Trim().Contains(' ');
            novo = new Item { tipo = link ? "link" : "texto", texto = t };
        }
        else if (Clipboard.ContainsImage())
        {
            using var img = Clipboard.GetImage(); if (img == null) return;
            Directory.CreateDirectory(Pasta);
            string arq = Path.Combine(Pasta, DateTime.Now.Ticks + ".png");
            img.Save(arq, ImageFormat.Png);
            novo = new Item { tipo = "imagem", arquivo = arq, mini = Mini(img), texto = $"{img.Width} × {img.Height}" };
        }
        if (novo == null) return;
        novo.id = "i:" + DateTime.Now.Ticks; novo.quando = DateTimeOffset.Now.ToUnixTimeMilliseconds();
        lock (itens)
        {
            // o mesmo texto de novo: sobe para o topo (não repete)
            var igual = novo.tipo != "imagem" ? itens.FirstOrDefault(i => i.tipo != "imagem" && i.texto == novo.texto) : null;
            if (igual != null) { igual.quando = novo.quando; }
            else
            {
                itens.Add(novo);
                var soltos = itens.Where(i => !i.fixo).OrderByDescending(i => i.quando).Skip(MAX).ToList();
                foreach (var v in soltos) { itens.Remove(v); Apagar(v); }
            }
        }
        SalvarSessao();
        Mudou?.Invoke();
    }

    static string Mini(Image img)
    {
        double esc = Math.Min(1, 320.0 / Math.Max(img.Width, img.Height));
        using var b = new Bitmap(Math.Max(1, (int)(img.Width * esc)), Math.Max(1, (int)(img.Height * esc)));
        using (var g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(img, 0, 0, b.Width, b.Height); }
        using var ms = new MemoryStream(); b.Save(ms, ImageFormat.Jpeg);
        return "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray());
    }

    static void Apagar(Item i) { if (i.arquivo != "") try { File.Delete(i.arquivo); } catch { } }
    static void SalvarFixos() { try { lock (itens) File.WriteAllText(ArquivoFixos, JsonSerializer.Serialize(itens.Where(i => i.fixo).ToList())); } catch { } }

    // chamados pela página (na linha da interface)
    public static async void Copiar(string id)
    {
        Item i; lock (itens) i = itens.FirstOrDefault(x => x.id == id); if (i == null) return;
        try
        {
            if (doWindows.TryGetValue(id, out var h)) { WinClip.Clipboard.SetHistoryItemAsContent(h); return; }
            if (i.tipo == "imagem" && File.Exists(i.arquivo)) { using var img = Image.FromFile(i.arquivo); Clipboard.SetImage(img); }
            else { ignorar = usandoWindows ? null : i.texto; Clipboard.SetText(i.texto); }
            i.quando = DateTimeOffset.Now.ToUnixTimeMilliseconds();
        }
        catch (Exception e) { Dados.Log("copiados (copiar): " + e.Message); }
        await Task.Yield();
        Mudou?.Invoke();
    }
    // imagem fixada vai junto para a pasta dos fixados (no Drive, quando ligado)
    static void LevarImagem(Item i)
    {
        try
        {
            var d = PastaFixos; if (d == null || i.tipo != "imagem" || i.arquivo == "" || !File.Exists(i.arquivo)) return;
            if (Path.GetDirectoryName(i.arquivo).Equals(d, StringComparison.OrdinalIgnoreCase)) return;
            string novo = Path.Combine(d, "img-" + DateTime.Now.Ticks + ".png"); File.Copy(i.arquivo, novo); i.arquivo = novo;
        }
        catch (Exception e) { Dados.Log("copiados (levar imagem): " + e.Message); }
    }
    public static void Fixar(string id)
    {
        lock (itens) { var i = itens.FirstOrDefault(x => x.id == id); if (i != null) { i.fixo = !i.fixo; if (i.fixo && i.id.StartsWith("w:")) i.id = "f:" + DateTime.Now.Ticks; if (i.fixo) LevarImagem(i); } }
        SalvarFixos(); SalvarSessao(); Mudou?.Invoke();
    }
    public static void Tirar(string id)
    {
        lock (itens) { var i = itens.FirstOrDefault(x => x.id == id); if (i != null) { itens.Remove(i); Apagar(i); } }
        if (doWindows.TryGetValue(id, out var h)) { try { WinClip.Clipboard.DeleteItemFromHistory(h); } catch { } doWindows.Remove(id); }
        SalvarFixos(); SalvarSessao(); Mudou?.Invoke();
    }
    public static void Limpar()
    {
        lock (itens) { foreach (var i in itens.Where(x => !x.fixo).ToList()) { itens.Remove(i); Apagar(i); } }
        if (usandoWindows) { try { WinClip.Clipboard.ClearHistory(); } catch { } doWindows.Clear(); }
        SalvarSessao(); Mudou?.Invoke();
    }
}
