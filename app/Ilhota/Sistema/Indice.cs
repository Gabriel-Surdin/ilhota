// O que a busca encontra: todos os apps instalados (a mesma lista do menu Iniciar, inclusive os da Microsoft Store),
// com o ícone de verdade de cada um, e os arquivos abertos recentemente.
// Montado numa linha própria (os ícones do Windows precisam de uma linha "STA") e guardado em memória.
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Ilhota.Sistema;

static class Indice
{
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE tamanho, int flags, out IntPtr hbmp); }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int tipo, w, h, largura; public ushort planos, bits; public IntPtr dados; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFOHEADER { public uint tam; public int w, h; public ushort planos, bits; public uint comp, img; public int xp, yp; public uint usadas, importantes; }
    [StructLayout(LayoutKind.Sequential)] struct DIBSECTION { public BITMAP bm; public BITMAPINFOHEADER cab; public uint b1, b2, b3; public IntPtr secao; public uint deslocamento; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string caminho, IntPtr bind, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);
    [DllImport("gdi32.dll")] static extern int GetObject(IntPtr h, int n, out DIBSECTION b);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);

    public record App(string Id, string Nome, string Icone);
    static List<App> apps = new();
    static DateTime montadoEm = DateTime.MinValue;
    static bool montando, deNovo;
    public static event Action Pronto;

    public static List<App> Apps => apps;

    public static void Atualizar()
    {
        if (montando || (DateTime.Now - montadoEm).TotalMinutes < 20 && apps.Count > 0) return;
        Refazer();
    }

    static readonly object travaMontar = new();
    static void Refazer()
    {
        lock (travaMontar) { if (montando) { deNovo = true; return; } montando = true; }
        var t = new Thread(() =>
        {
            try { Montar(); montadoEm = DateTime.Now; Avisos.EsquecerApps(); Pronto?.Invoke(); }
            catch (Exception e) { Dados.Log("índice: " + e.Message); }
            finally { bool mais; lock (travaMontar) { montando = false; mais = deNovo; deNovo = false; } if (mais) Refazer(); }
        }) { IsBackground = true, Name = "Índice da busca" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
    }

    // 0.22.6: a lista só era montada ao abrir a Ilhota. App instalado, atualizado ou removido mexe nos atalhos do menu
    // Iniciar: 5 s depois da última mudança, monta de novo (nome e ícone novos sem reabrir a Ilhota).
    static readonly List<FileSystemWatcher> vigias = new();
    static System.Threading.Timer esperaVigia;
    public static void VigiarIniciar()
    {
        esperaVigia = new System.Threading.Timer(_ => { Dados.Log("busca: o menu Iniciar mudou, montando de novo"); Refazer(); });
        foreach (var onde in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
            try
            {
                var v = new FileSystemWatcher(Environment.GetFolderPath(onde), "*.lnk") { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite };
                void Mudou() => esperaVigia.Change(5000, Timeout.Infinite);
                v.Created += (s, e) => Mudou(); v.Changed += (s, e) => Mudou(); v.Deleted += (s, e) => Mudou(); v.Renamed += (s, e) => Mudou();
                v.EnableRaisingEvents = true;
                vigias.Add(v);
            }
            catch (Exception e) { Dados.Log("busca: não deu para vigiar o menu Iniciar: " + e.Message); }
    }

    // Caminho + data do arquivo: muda quando o programa é atualizado no mesmo lugar
    public static string Carimbo(string caminho)
    {
        if (string.IsNullOrEmpty(caminho)) return "";
        try { return caminho + "|" + File.GetLastWriteTimeUtc(caminho).Ticks; } catch { return caminho; }
    }

    // Ícone lido de dentro do .exe, sem passar pela memória de ícones do Windows (que também guarda o antigo)
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "PrivateExtractIconsW")]
    static extern uint PrivateExtractIcons(string arquivo, int indice, int w, int h, IntPtr[] icones, uint[] ids, uint qtd, uint opcoes);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    public static string IconeDoPrograma(string exe, int tam = 48)
    {
        var h = new IntPtr[1];
        try
        {
            uint n = PrivateExtractIcons(exe, 0, tam, tam, h, new uint[1], 1, 0);
            if (n == 0 || n == uint.MaxValue || h[0] == IntPtr.Zero) return "";
            using var ic = Icon.FromHandle(h[0]);
            using var bmp = ic.ToBitmap();
            return Png(bmp);
        }
        catch { return ""; }
        finally { if (h[0] != IntPtr.Zero) DestroyIcon(h[0]); }
    }

    static void Montar()
    {
        var novos = new List<App>();
        var tipo = Type.GetTypeFromProgID("Shell.Application")!;
        dynamic shell = Activator.CreateInstance(tipo)!;
        dynamic pasta = shell.NameSpace("shell:AppsFolder");
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        dynamic itens = pasta.Items();
        int total = itens.Count;
        for (int i = 0; i < total; i++)
        {
            dynamic item = itens.Item(i);
            string nome = item.Name, id = item.Path;
            if (string.IsNullOrWhiteSpace(nome) || string.IsNullOrWhiteSpace(id)) continue;
            string b = nome.ToLowerInvariant();
            // tira desinstaladores, leia-mes e links de site do menu Iniciar
            if (b.StartsWith("uninstall") || b.StartsWith("desinstalar") || b.Contains("readme") || b.Contains("leia-me") || id.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;
            if (!vistos.Add(nome)) continue;
            novos.Add(new App(id, nome, Icone("shell:AppsFolder\\" + id)));
        }
        Marshal.ReleaseComObject(pasta); Marshal.ReleaseComObject(shell);
        novos.Sort((a, c) => string.Compare(a.Nome, c.Nome, StringComparison.CurrentCultureIgnoreCase));
        apps = novos;
        Dados.Log("busca: " + apps.Count + " apps no índice");
    }

    // Ícone pelo próprio Windows (o mesmo do menu Iniciar), 48 px, com transparência
    public static string Icone(string caminhoShell, int tam = 48) { var b = Imagem(caminhoShell, tam, 0x1); return b == null ? "" : "data:image/png;base64," + Convert.ToBase64String(b); }
    // opcoes: 0x1 o melhor que tiver, 0x4 só o ícone, 0x8 só a miniatura (nada se não houver)
    public static byte[] Imagem(string caminhoShell, int tam, int opcoes)
    {
        IntPtr hb = IntPtr.Zero;
        try
        {
            var iid = typeof(IShellItemImageFactory).GUID;
            SHCreateItemFromParsingName(caminhoShell, IntPtr.Zero, ref iid, out var f);
            if (f.GetImage(new SIZE { cx = tam, cy = tam }, opcoes, out hb) != 0 || hb == IntPtr.Zero) return null;
            Marshal.ReleaseComObject(f);
            GetObject(hb, Marshal.SizeOf<DIBSECTION>(), out var ds);
            var bm = ds.bm;
            if (bm.bits != 32 || bm.dados == IntPtr.Zero) { using var b0 = Image.FromHbitmap(hb); return PngB(b0); }
            // De baixo para cima (altura positiva no cabeçalho) lê com passo negativo; de cima para baixo, normal
            bool deBaixo = ds.cab.h > 0;
            using var bmp = deBaixo
                ? new Bitmap(bm.w, bm.h, -bm.largura, PixelFormat.Format32bppPArgb, bm.dados + bm.largura * (bm.h - 1))
                : new Bitmap(bm.w, bm.h, bm.largura, PixelFormat.Format32bppPArgb, bm.dados);
            using var copia = new Bitmap(bmp);
            return PngB(copia);
        }
        catch { return null; }
        finally { if (hb != IntPtr.Zero) DeleteObject(hb); }
    }

    static byte[] PngB(Image i) { using var ms = new MemoryStream(); i.Save(ms, ImageFormat.Png); return ms.ToArray(); }
    static string Png(Image i) => "data:image/png;base64," + Convert.ToBase64String(PngB(i));

    public static void AbrirApp(string id)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "shell:AppsFolder\\" + id) { UseShellExecute = false }); }
        catch (Exception e) { Dados.Log("abrir app: " + e.Message); }
    }

    // Arquivos recentes (a mesma lista do "Recentes" do Explorador)
    public static List<Dictionary<string, object>> Recentes(int max = 40)
    {
        var l = new List<Dictionary<string, object>>();
        try
        {
            var pasta = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
            foreach (var f in new DirectoryInfo(pasta).GetFiles("*.lnk").OrderByDescending(f => f.LastWriteTime).Take(max))
                l.Add(new() { ["nome"] = Path.GetFileNameWithoutExtension(f.Name), ["caminho"] = f.FullName, ["quando"] = f.LastWriteTime.ToString("s") });
        }
        catch { }
        return l;
    }

    public static void Abrir(string caminho)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(caminho) { UseShellExecute = true }); }
        catch (Exception e) { Dados.Log("abrir: " + e.Message); }
    }
}
