// 0.28: a dock guarda o espaço dela embaixo. O Windows aceita uma reserva por janela, e a da ilha já usa a da janela
// principal: esta é uma janelinha invisível só para isso.
using System.Runtime.InteropServices;

namespace Ilhota;

sealed class BarraDaDock : NativeWindow
{
    const int MSG = 0x0400 + 0x102;
    Rectangle tela; int px; bool registrada;
    public BarraDaDock() => CreateHandle(new CreateParams { Caption = "Ilhota (dock)", ExStyle = 0x80 | 0x08000000, Style = unchecked((int)0x80000000) }); // de ferramenta, sem foco, nunca mostrada

    Nativo.APPBARDATA Nova() { var d = new Nativo.APPBARDATA(); d.cbSize = Marshal.SizeOf(d); d.hWnd = Handle; return d; }
    public void Reservar(Rectangle monitor, int altura)
    {
        tela = monitor; px = altura;
        if (px <= 0) { Sair(); return; }
        try
        {
            if (!registrada) { var n = Nova(); n.uCallbackMessage = MSG; registrada = Nativo.SHAppBarMessage(0, ref n) != IntPtr.Zero; if (!registrada) { Dados.Log("dock: o Windows recusou registrar o espaço"); return; } }
            var d = Nova(); d.uEdge = 3; d.rc.L = tela.Left; d.rc.R = tela.Right; d.rc.B = tela.Bottom; d.rc.T = tela.Bottom - px;
            Nativo.SHAppBarMessage(2, ref d); d.rc.T = d.rc.B - px; Nativo.SHAppBarMessage(3, ref d);
        }
        catch (Exception e) { Dados.Log("dock (espaço): " + e.Message); }
    }
    void Sair() { if (!registrada) return; registrada = false; try { var d = Nova(); Nativo.SHAppBarMessage(1, ref d); } catch { } }
    public void Esquecer() => registrada = false; // o Explorer reiniciou: ele não lembra mais
    public void Tirar() { Sair(); DestroyHandle(); }
    protected override void WndProc(ref Message m) { if (m.Msg == MSG && m.WParam.ToInt32() == 1) { if (px > 0) Reservar(tela, px); return; } base.WndProc(ref m); }
}
