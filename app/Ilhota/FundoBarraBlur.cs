// Fundo de desfoque do compositor do Windows, recortado ao desenho visível da Ilhota.
// A janela principal DirectComposition permanece dona dos cliques.
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;

namespace Ilhota;

// Núcleo da pílula dentro da janela auxiliar; raio e abas em pixels físicos.
readonly record struct RecorteBlur(int X, int Largura, int Raio, int Aba, bool Integrada, bool Baixo);

sealed class FundoBarraBlur : NativeWindow, IDisposable
{
    const int WS_POPUP = unchecked((int)0x80000000);
    const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOPMOST = 8;
    const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
    const uint SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40, SWP_NOOWNERZORDER = 0x200;
    // DLL própria, embarcada com a Ilhota. Procura apenas no diretório do EXE.
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport("IlhotaBlur.dll")] static extern int IlhotaBlurCreate(IntPtr hwnd, int percent, out IntPtr estado);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport("IlhotaBlur.dll")] static extern int IlhotaBlurSetAmount(IntPtr estado, int percent);
    [DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory)]
    [DllImport("IlhotaBlur.dll")] static extern void IlhotaBlurDestroy(IntPtr estado);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr hwnd, IntPtr rgn, bool redraw);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);

    public static bool Disponivel
    {
        get
        {
            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) || SystemInformation.HighContrast ||
                !File.Exists(Path.Combine(AppContext.BaseDirectory, "IlhotaBlur.dll"))) return false;
            try
            {
                // Respeita a preferência do usuário do Windows; lê, nunca muda.
                return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1) is not int v || v != 0;
            }
            catch { return false; }
        }
    }

    IntPtr efeito;
    Rectangle ultimo;
    RecorteBlur ultimoRecorte;
    bool recorteAplicado;
    int ultimaIntensidade;
    bool visivel;

    public FundoBarraBlur(int intensidade)
    {
        if (!Disponivel) throw new PlatformNotSupportedException();
        // A camada só possui composição, não redirection bitmap nem pintura GDI.
        // Sem dono, appbar, foco ou entrada no Alt+Tab; inicialmente invisível.
        CreateHandle(new CreateParams
        {
            Caption = "", Style = WS_POPUP,
            ExStyle = WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT | WS_EX_TOPMOST | WS_EX_NOREDIRECTIONBITMAP,
            Width = 1, Height = 1
        });
        try
        {
            int semCanto = 1;
            Nativo.DwmSetWindowAttribute(Handle, 33, ref semCanto, 4);
            Marshal.ThrowExceptionForHR(IlhotaBlurCreate(Handle, intensidade, out efeito));
            if (efeito == IntPtr.Zero) throw new InvalidOperationException("Compositor de blur indisponível.");
            ultimaIntensidade = intensidade;
        }
        catch { Dispose(); throw; }
    }

    public void Mostrar(IntPtr ilha, Rectangle ret, int intensidade, RecorteBlur recorte)
    {
        if (Handle == IntPtr.Zero || !Nativo.IsWindowVisible(ilha) || intensidade < 1 || intensidade > 100) { Esconder(); return; }
        if (intensidade != ultimaIntensidade)
        {
            // Ajusta uma propriedade do mesmo efeito, sem recriar janela/brush.
            Marshal.ThrowExceptionForHR(IlhotaBlurSetAmount(efeito, intensidade));
            ultimaIntensidade = intensidade;
        }
        if (!recorteAplicado || ret.Size != ultimo.Size || recorte != ultimoRecorte)
        {
            Esconder();
            AplicarRecorte(ret.Size, recorte);
            ultimoRecorte = recorte;
            recorteAplicado = true;
        }
        if (visivel && ret == ultimo && GetWindow(ilha, 2 /* GW_HWNDNEXT */) == Handle && Nativo.IsWindowVisible(Handle)) return;
        if (!Nativo.SetWindowPos(Handle, ilha, ret.X, ret.Y, ret.Width, ret.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_NOOWNERZORDER))
            throw new InvalidOperationException("O Windows recusou posicionar o blur.");
        ultimo = ret;
        visivel = true;
    }

    // Atrás de todos os programas, só à frente do papel de parede: o que passar por cima continua nítido.
    public void MostrarAtras(Rectangle ret, int intensidade)
    {
        if (Handle == IntPtr.Zero || ret.Width < 1 || ret.Height < 1) { Esconder(); return; }
        intensidade = Math.Clamp(intensidade, 1, 100);
        if (intensidade != ultimaIntensidade) { Marshal.ThrowExceptionForHR(IlhotaBlurSetAmount(efeito, intensidade)); ultimaIntensidade = intensidade; }
        if (visivel && ret == ultimo && Nativo.IsWindowVisible(Handle)) return;
        if (!Nativo.SetWindowPos(Handle, new IntPtr(1) /* HWND_BOTTOM */, ret.X, ret.Y, ret.Width, ret.Height, SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_NOOWNERZORDER))
            throw new InvalidOperationException("O Windows recusou posicionar a faixa.");
        ultimo = ret; visivel = true;
    }

    // A região é independente da região de cliques (que tem folgas extras).
    // Retângulo na barra, quatro cantos na pílula e duas abas côncavas na Integrada.
    void AplicarRecorte(Size tamanho, RecorteBlur forma)
    {
        if (forma.Raio == 0 && forma.Aba == 0)
        {
            // Retira qualquer região antiga ao passar à barra completa.
            if (recorteAplicado && (ultimoRecorte.Raio != 0 || ultimoRecorte.Aba != 0) &&
                SetWindowRgn(Handle, IntPtr.Zero, false) == 0)
                throw new InvalidOperationException("Não foi possível limpar o recorte do blur.");
            return;
        }

        int x = forma.X, w = forma.Largura, h = tamanho.Height;
        int r = Math.Min(forma.Raio, Math.Min(w, h) / 2);
        using var regiao = new Region(new Rectangle(x, 0, w, h));
        void Cortar(int sx, int sy, int ex, int ey)
        {
            if (r <= 0) return;
            using var fora = new Region(new Rectangle(sx, sy, r, r));
            using var circulo = new GraphicsPath();
            circulo.AddEllipse(ex, ey, 2 * r, 2 * r);
            fora.Exclude(circulo);
            regiao.Exclude(fora);
        }
        if (!forma.Integrada || forma.Baixo)
        {
            Cortar(x, 0, x, 0);
            Cortar(x + w - r, 0, x + w - 2 * r, 0);
        }
        if (!forma.Integrada || !forma.Baixo)
        {
            Cortar(x, h - r, x, h - 2 * r);
            Cortar(x + w - r, h - r, x + w - 2 * r, h - 2 * r);
        }
        int f = forma.Aba;
        if (forma.Integrada && f > 0)
        {
            int y = forma.Baixo ? h - f : 0;
            int centroY = forma.Baixo ? h - f : f;
            void UnirAba(int sx, int centroX)
            {
                using var aba = new Region(new Rectangle(sx, y, f, f));
                using var circulo = new GraphicsPath();
                circulo.AddEllipse(centroX - f, centroY - f, 2 * f, 2 * f);
                aba.Exclude(circulo);
                regiao.Union(aba);
            }
            UnirAba(x - f, x - f);
            UnirAba(x + w, x + w + f);
        }
        regiao.Intersect(new Rectangle(Point.Empty, tamanho));
        using var grafico = Graphics.FromHwnd(Handle);
        grafico.PageUnit = GraphicsUnit.Pixel;
        IntPtr hrgn = regiao.GetHrgn(grafico);
        if (hrgn == IntPtr.Zero) throw new InvalidOperationException("Recorte de blur inválido.");
        // SetWindowRgn assume a propriedade de HRGN só em caso de sucesso.
        if (SetWindowRgn(Handle, hrgn, false) == 0)
        {
            DeleteObject(hrgn);
            throw new InvalidOperationException("Não foi possível recortar o blur.");
        }
    }

    public void Esconder()
    {
        if (Handle != IntPtr.Zero && visivel) Nativo.ShowWindow(Handle, 0 /* SW_HIDE */);
        visivel = false;
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84 /* WM_NCHITTEST */) { m.Result = new IntPtr(-1 /* HTTRANSPARENT */); return; }
        if (m.Msg == 0x21 /* WM_MOUSEACTIVATE */) { m.Result = new IntPtr(4 /* MA_NOACTIVATEANDEAT */); return; }
        if (m.Msg == 0x14 /* WM_ERASEBKGND */) { m.Result = new IntPtr(1); return; }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        Esconder();
        if (efeito != IntPtr.Zero)
        {
            var e = efeito; efeito = IntPtr.Zero;
            IlhotaBlurDestroy(e);
        }
        if (Handle != IntPtr.Zero) DestroyHandle();
    }
}
