// O Guardião: um segundo processo bem pequeno (o mesmo Ilhota.exe com --guardiao <pid>) que só cuida da barra.
//  - Se a Ilhota fechar de qualquer jeito, devolve a barra.
//  - Se a Ilhota travar (não responde por ~30 s), fecha ela, devolve a barra e abre de novo (com folga ao voltar da suspensão).
//  - Ctrl + Alt + Shift + B: emergência. Fecha a Ilhota e devolve a barra, mesmo com ela travada.
using System.Diagnostics;

namespace Ilhota;

static class Guardiao
{
    public static void Iniciar()
    {
        try
        {
            var psi = new ProcessStartInfo(Environment.ProcessPath!, "--guardiao " + Environment.ProcessId) { UseShellExecute = false, CreateNoWindow = true };
            Process.Start(psi);
        }
        catch (Exception e) { Dados.Log("guardião (iniciar): " + e.Message); }
    }

    public static int Rodar(int pid)
    {
        Process alvo;
        try { alvo = Process.GetProcessById(pid); }
        catch { Barra.Devolver(); return 0; }
        Application.Run(new Vigia(alvo));
        return 0;
    }

    sealed class Vigia : Form
    {
        const int ATALHO = 0x4201;
        readonly Process alvo;
        readonly System.Windows.Forms.Timer relogio = new() { Interval = 2000 };
        int semResposta;
        DateTime ultimaConferida = DateTime.Now, folgaAte = DateTime.MinValue;

        public Vigia(Process alvo)
        {
            this.alvo = alvo;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            Opacity = 0;
            Size = new Size(1, 1);
            relogio.Tick += (s, e) => Conferir();
        }

        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x80; return c; } } // fora do Alt+Tab

        protected override void SetVisibleCore(bool value)
        {
            if (!IsHandleCreated) { CreateHandle(); Ligar(); }
            base.SetVisibleCore(false);
        }

        void Ligar()
        {
            if (!Nativo.RegisterHotKey(Handle, ATALHO, Nativo.MOD_CONTROL | Nativo.MOD_ALT | Nativo.MOD_SHIFT | Nativo.MOD_NOREPEAT, (uint)Keys.B))
                Dados.Log("guardião: não consegui registrar Ctrl+Alt+Shift+B (outro programa usa?)");
            relogio.Start();
        }

        void Conferir()
        {
            alvo.Refresh();
            if (alvo.HasExited) { Encerrar("a Ilhota fechou"); return; }
            // PC voltando da suspensão: o relógio pula e tudo demora para acordar. Dá 1 minuto de folga.
            var agora = DateTime.Now;
            if ((agora - ultimaConferida).TotalSeconds > 8) { folgaAte = agora.AddSeconds(60); semResposta = 0; Dados.Log("guardião: o PC voltou da suspensão, esperando a Ilhota acordar"); }
            ultimaConferida = agora;
            if (agora < folgaAte) return;
            var janela = Nativo.FindWindow(null, Janela.Titulo);
            if (janela == IntPtr.Zero) { semResposta = 0; return; } // ainda abrindo
            var r = Nativo.SendMessageTimeout(janela, Nativo.WM_NULL, IntPtr.Zero, IntPtr.Zero, 0x2 /* SMTO_ABORTIFHUNG */, 2000, out _);
            semResposta = r == IntPtr.Zero ? semResposta + 1 : 0;
            if (semResposta >= 8) { Matar(); Encerrar("a Ilhota travou (sem responder por ~30 s)"); Reabrir(); }
        }

        void Matar()
        {
            try { if (!alvo.HasExited) alvo.Kill(); } catch (Exception e) { Dados.Log("guardião (fechar): " + e.Message); }
        }

        void Encerrar(string motivo)
        {
            relogio.Stop();
            Barra.Devolver(); try { Sistema.Encaixe.DevolverBeiras(); } catch { }
            Dados.Log("guardião: " + motivo + ", barra do Windows devolvida");
            Application.Exit();
        }

        // Travou de verdade: abre a Ilhota de novo (no máximo 3 vezes em 10 minutos, para não ficar num ciclo)
        static void Reabrir()
        {
            try
            {
                var arq = Path.Combine(Dados.Pasta, "reaberturas.txt");
                var recentes = (File.Exists(arq) ? File.ReadAllLines(arq) : Array.Empty<string>())
                    .Select(l => DateTime.TryParse(l, out var d) ? d : DateTime.MinValue).Where(d => (DateTime.Now - d).TotalMinutes < 10).ToList();
                if (recentes.Count >= 3) { Dados.Log("guardião: travou 3 vezes em 10 minutos, não vou abrir de novo sozinho"); return; }
                recentes.Add(DateTime.Now);
                File.WriteAllLines(arq, recentes.Select(d => d.ToString("s")));
                Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--logon") { UseShellExecute = false });
                Dados.Log("guardião: abri a Ilhota de novo");
            }
            catch (Exception e) { Dados.Log("guardião (reabrir): " + e.Message); }
        }

        protected override void WndProc(ref Message m)
        {
            // Suspensão: pausa a vigia; ao voltar, dá folga (WM_POWERBROADCAST: 4 = vai suspender, 7/0x12 = voltou)
            if (m.Msg == 0x0218)
            {
                int ev = m.WParam.ToInt32();
                if (ev == 4) { relogio.Stop(); Dados.Log("guardião: o PC vai suspender"); }
                else if (ev == 7 || ev == 0x12) { folgaAte = DateTime.Now.AddSeconds(60); semResposta = 0; ultimaConferida = DateTime.Now; relogio.Start(); }
            }
            if (m.Msg == Nativo.WM_HOTKEY && m.WParam.ToInt32() == ATALHO) { Matar(); Encerrar("atalho de emergência"); return; }
            base.WndProc(ref m);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Nativo.UnregisterHotKey(Handle, ATALHO);
            base.OnFormClosed(e);
        }
    }
}
