// Bandeja: os ícones dos apps que rodam escondidos (Discord, Steam, OneDrive, antivírus…), o "cantinho do relógio".
//
// Como funciona: quando um app quer pôr, mudar ou tirar o ícone dele, o Windows procura a janela "Shell_TrayWnd"
// (a barra) e manda os dados para ela. A Ilhota cria a própria "Shell_TrayWnd", sempre por cima da do Explorer,
// então os dados chegam primeiro aqui. Tudo é repassado na hora para a barra de verdade do Explorer, que continua
// sabendo de tudo: se a Ilhota fechar ou travar, a janela dela some junto e os apps voltam a falar só com o Explorer,
// sem perder nenhum ícone. Ao ligar, a Ilhota avisa "a barra foi recriada" (TaskbarCreated) e os apps mandam os
// ícones de novo. É o mesmo jeito que outros substitutos da barra (Cairo, por exemplo) usam.
// Roda numa linha própria: os apps esperam a resposta, então a tela da Ilhota ocupada não pode travar ninguém.
using System.Runtime.InteropServices;
using System.Text;

namespace Ilhota.Sistema;

static class Bandeja
{
    delegate IntPtr WndProc(IntPtr h, uint msg, IntPtr w, IntPtr l);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WNDCLASSEX { public int cbSize; public uint style; public WndProc lpfnWndProc; public int cbClsExtra, cbWndExtra; public IntPtr hInstance, hIcon, hCursor, hbrBackground; public string lpszMenuName, lpszClassName; public IntPtr hIconSm; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct COPYDATASTRUCT { public IntPtr dwData; public int cbData; public IntPtr lpData; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern ushort RegisterClassEx(ref WNDCLASSEX c);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint acesso, bool herda, uint pid);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool DuplicateHandle(IntPtr deProc, IntPtr h, IntPtr paraProc, out IntPtr novo, uint acesso, bool herda, uint opcoes);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(uint ex, string cls, string nome, uint estilo, int x, int y, int w, int h, IntPtr pai, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr res);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int w, int hh, uint flags);
    [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr fn);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("user32.dll")] static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint msg, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string nome);

    const uint WM_COPYDATA = 0x4A, WM_TIMER = 0x113, WM_QUIT = 0x12, WM_COMMAND = 0x111;
    const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2, NIM_SETFOCUS = 3, NIM_SETVERSION = 4;
    const uint NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4, NIF_STATE = 8, NIF_GUID = 0x20;
    const uint NIS_HIDDEN = 1;

    public sealed class Icone
    {
        public IntPtr Dono; public uint Id; public Guid Guid; public uint Mensagem; public uint Versao;
        public string Dica = ""; public string Png = ""; public bool Escondido; public uint Pid; public bool Anotado; public int SemJanela;
        public string Chave => Guid != Guid.Empty ? Guid.ToString() : Dono.ToInt64() + "_" + Id;
    }

    static readonly object trava = new(), travaLinha = new();
    static readonly List<Icone> icones = new();
    static WndProc proc; // guardado: o Windows chama de volta
    static IntPtr janela;
    static uint linhaId;
    static Thread linha;
    static Action mudou;
    static int mudancas;
    static volatile bool desejada;
    static long tentarLinhaEm;
    static uint msgBarraCriada;
    // Estado da recuperação pertence exclusivamente à thread da bandeja.
    static IntPtr ultimoExplorer;
    static long perdeuDesde, proximaReinscricao, proximaVazia;
    static bool reinscrever, perdaCurta;
    static long ultimaReinscricao;
    const long EsperaPerdaCurta = 600000; // perda corrigida na hora: no máximo um pedido a cada 10 min
    static long intervaloVazio;
    const long IntervaloReinscricao = 30000; // não incomoda todos os apps com avisos repetidos
    public static DateTime IgnorarBarraRecriadaAte = DateTime.MinValue;

    // Sem os do próprio Explorer (volume, bateria, rede, "remover hardware"): esses ficam nos Controles
    static readonly Dictionary<uint, bool> doExplorer = new();
    static bool DoExplorer(uint pid)
    {
        lock (doExplorer)
        {
            if (doExplorer.TryGetValue(pid, out bool r)) return r;
            try { using var p = System.Diagnostics.Process.GetProcessById((int)pid); r = p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase); } catch { r = false; }
            doExplorer[pid] = r; return r;
        }
    }
    // Do Explorer, só o "Dispositivos Bluetooth" (o resto é bateria do fone, microfone em uso etc.)
    // A UI recebe cópias: a thread de mensagens pode modificar o ícone enquanto o JSON é montado.
    public static List<Icone> Lista()
    {
        if (!desejada) return new();
        lock (trava) return icones.Where(i => !i.Escondido && i.Png != "" && (!DoExplorer(i.Pid) || i.Dica.StartsWith("Dispositivos Bluetooth") || i.Dica.StartsWith("Bluetooth")))
            .Select(i => new Icone { Dono = i.Dono, Id = i.Id, Guid = i.Guid, Dica = i.Dica, Png = i.Png }).ToList();
    }

    public static void Comecar(Action aoMudar)
    {
        lock (travaLinha) { mudou = aoMudar; desejada = true; tentarLinhaEm = 0; Garantir(); }
    }

    // Chamado pelo relógio da UI. Uma falha de criação ou uma thread encerrada não deixa a opção
    // travada em "ligada" para sempre; nunca há duas Shell_TrayWnd nossas ao mesmo tempo.
    public static void Garantir()
    {
        lock (travaLinha)
        {
            if (!desejada || linha != null || Environment.TickCount64 < tentarLinhaEm) return;
            tentarLinhaEm = Environment.TickCount64 + 5000;
            linha = new Thread(Rodar) { IsBackground = true, Name = "bandeja" };
            try { linha.SetApartmentState(ApartmentState.STA); linha.Start(); }
            catch (Exception e) { linha = null; Dados.Log("bandeja: não iniciei a thread: " + e.Message); }
        }
    }

    public static void Parar()
    {
        lock (travaLinha)
        {
            desejada = false;
            try { if (linhaId != 0) PostThreadMessage(linhaId, WM_QUIT, IntPtr.Zero, IntPtr.Zero); } catch { }
        }
        lock (trava) { icones.Clear(); ondeClicou.Clear(); }
    }

    static void Rodar()
    {
        try
        {
            proc ??= Proc; // mantém o mesmo delegado vivo enquanto a classe registrada existir
            var c = new WNDCLASSEX { cbSize = Marshal.SizeOf<WNDCLASSEX>(), lpfnWndProc = proc, hInstance = GetModuleHandle(null), lpszClassName = "Shell_TrayWnd" };
            if (RegisterClassEx(ref c) == 0 && Marshal.GetLastWin32Error() != 1410 /* já registrada (ligou de novo) */) { Dados.Log("bandeja: não registrei a classe"); return; }
            msgBarraCriada = RegisterWindowMessage("TaskbarCreated");
            janela = CreateWindowEx(0x80 | 0x8 /* ferramenta, por cima */, "Shell_TrayWnd", "", 0x80000000 /* WS_POPUP, invisível */, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, c.hInstance, IntPtr.Zero);
            if (janela == IntPtr.Zero) { Dados.Log("bandeja: não criei a janela"); return; }
            // CreateWindowEx já criou a fila de mensagens: agora Parar pode mandar WM_QUIT com segurança.
            lock (travaLinha) { linhaId = GetCurrentThreadId(); if (!desejada) return; }
            ultimoExplorer = IntPtr.Zero; perdeuDesde = 0; proximaReinscricao = 0;
            intervaloVazio = IntervaloReinscricao; proximaVazia = Environment.TickCount64 + 12000; reinscrever = true;
            PorCima();
            if (SetTimer(janela, (IntPtr)1, 1000, IntPtr.Zero) == IntPtr.Zero ||
                SetTimer(janela, (IntPtr)2, 100, IntPtr.Zero) == IntPtr.Zero) { Dados.Log("bandeja: não criei o relógio de recuperação"); return; }
            ConferirRecepcao(true);
            Dados.Log("bandeja: ligada");
            while (GetMessage(out var m, IntPtr.Zero, 0, 0) > 0) { TranslateMessage(ref m); DispatchMessage(ref m); }
        }
        catch (Exception e) { Dados.Log("bandeja: " + e.Message); }
        finally
        {
            if (janela != IntPtr.Zero) { DestroyWindow(janela); janela = IntPtr.Zero; }
            lock (travaLinha) { linhaId = 0; linha = null; }
        }
    }

    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Nativo.RECT r);
    // Fica por cima da do Explorer e com o mesmo tamanho e lugar dela (partes do Windows que perguntam
    // "onde está a barra?" para posicionar menus continuam recebendo a resposta certa)
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowW")] static extern IntPtr FindWindowCls(string c, string t);
    static int perdeuLugar, perdeuAnotado;
    static void PorCima()
    {
        var e = Nativo.BarraDoExplorer();
        if (e != IntPtr.Zero && GetWindowRect(e, out var r)) SetWindowPos(janela, new IntPtr(-1), r.L, r.T, r.R - r.L, r.B - r.T, 0x10 | 0x200);
        else SetWindowPos(janela, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x200);
    }

    // Ao recuperar a primeira posição, ou quando o Explorer foi recriado, pede aos apps os
    // ícones perdidos. Só avisa quando a nossa janela já está realmente na frente e o Explorer existe.
    static void ConferirRecepcao(bool umSegundo)
    {
        if (!desejada) { PostThreadMessage(GetCurrentThreadId(), WM_QUIT, IntPtr.Zero, IntPtr.Zero); return; }
        long agora = Environment.TickCount64;
        if (FindWindowCls("Shell_TrayWnd", null) != janela)
        {
            if (perdeuDesde == 0) { perdeuDesde = agora; perdeuLugar++; }
            PorCima();
            if (FindWindowCls("Shell_TrayWnd", null) != janela) return;
        }
        if (perdeuDesde != 0)
        {
            // 0.16.29: o Explorer passa na frente por um instante a cada ícone dele (ex.: "usando o microfone")
            // e também em resposta ao nosso próprio pedido. Pedir tudo de novo a cada vez fazia Steam, Drive e
            // ChatGPT saírem e voltarem a cada 30 s. Perda longa pede já; perda curta espera e é agrupada.
            if (agora - perdeuDesde >= 500) reinscrever = true;
            else if (agora - ultimaReinscricao > 10000) perdaCurta = true;
            perdeuDesde = 0;
        }
        if (!umSegundo) return;
        var explorer = Nativo.BarraDoExplorer();
        if (explorer != ultimoExplorer) { ultimoExplorer = explorer; reinscrever = true; }
        if (explorer == IntPtr.Zero) return;
        // Se a coleta permanecer vazia, recupera automaticamente, inclusive depois da
        // primeira tentativa. Backoff evita uma chuva de TaskbarCreated em um PC sem apps.
        if (Lista().Count > 0) { intervaloVazio = IntervaloReinscricao; proximaVazia = agora + 12000; }
        else if (agora >= proximaVazia) {
            reinscrever = true;
            proximaVazia = agora + intervaloVazio;
            intervaloVazio = Math.Min(intervaloVazio * 2, 300000);
        }
        if (perdaCurta && agora - ultimaReinscricao >= EsperaPerdaCurta) reinscrever = true;
        if (!reinscrever || agora < proximaReinscricao || msgBarraCriada == 0) return;
        proximaReinscricao = agora + IntervaloReinscricao;
        IgnorarBarraRecriadaAte = DateTime.Now.AddSeconds(5);
        if (PostMessage((IntPtr)0xFFFF, msgBarraCriada, IntPtr.Zero, IntPtr.Zero))
        {
            reinscrever = perdaCurta = false; ultimaReinscricao = agora;
            Dados.Log("bandeja: solicitei novamente os ícones aos apps");
        }
        else Dados.Log("bandeja: aviso de recuperação não foi entregue; tentarei novamente");
    }

    static IntPtr Proc(IntPtr h, uint msg, IntPtr w, IntPtr l)
    {
        try
        {
            if (msg == WM_COPYDATA)
            {
                var cds = Marshal.PtrToStructure<COPYDATASTRUCT>(l);
                IntPtr res = IntPtr.Zero;
                var explorer = Nativo.BarraDoExplorer();
                if (cds.dwData == IntPtr.Zero) return RepassarAppBar(explorer, w, l, cds); // reserva de espaço (a da própria Ilhota também)
                if (cds.dwData == (IntPtr)3) return OndeEstaOIcone(cds); // "onde está meu ícone?" (para o app abrir o menu/painel perto dele)
                bool repassou = explorer != IntPtr.Zero && SendMessageTimeout(explorer, WM_COPYDATA, w, l, 0x2 /* SMTO_ABORTIFHUNG */, 3000, out res) != IntPtr.Zero;
                if (cds.dwData == (IntPtr)1 && desejada)
                {
                    bool ok = Receber(cds);
                    if (!repassou) return ok ? (IntPtr)1 : IntPtr.Zero;
                }
                return res;
            }
            if (msg == WM_TIMER)
            {
                if (w == (IntPtr)2) { ConferirRecepcao(false); return IntPtr.Zero; }
                Limpar(); ConferirRecepcao(true); PorCima();
                if (perdeuLugar > 0 && perdeuLugar != perdeuAnotado) { perdeuAnotado = perdeuLugar; Dados.Log("bandeja: o Explorer passou na frente " + perdeuLugar + "x (corrigido)"); }
                return IntPtr.Zero;
            }
            // Não reenvia TaskbarCreated ao Explorer: já é um broadcast. Um aviso externo pede
            // recuperação; o aviso emitido por nós próprios não provoca outro aviso em ciclo.
            if (msgBarraCriada != 0 && msg == msgBarraCriada)
            {
                if (DateTime.Now >= IgnorarBarraRecriadaAte) reinscrever = true;
                return IntPtr.Zero;
            }
            if (msg == 0x0002 /* WM_DESTROY */)
            {
                PostThreadMessage(GetCurrentThreadId(), WM_QUIT, IntPtr.Zero, IntPtr.Zero);
                return IntPtr.Zero;
            }
            // Outros recados para a "barra" (comandos de apps): vão para a do Explorer
            if (msg == WM_COMMAND || msg >= 0x400)
            {
                var explorer = Nativo.BarraDoExplorer();
                if (explorer != IntPtr.Zero) PostMessage(explorer, msg, w, l);
                return IntPtr.Zero;
            }
        }
        catch (Exception e) { Dados.Log("bandeja (mensagem): " + e.Message); }
        return DefWindowProc(h, msg, w, l);
    }

    // Pedidos de reserva de espaço (SHAppBarMessage). Foi aqui que a 0.5.9 quebrou: o pedido leva uma "alça" de memória
    // que o Windows prepara para a janela da barra — e essa janela agora é a nossa, não a do Explorer. Então a alça é
    // copiada para dentro do Explorer antes de repassar. Tudo vai para o registro, para conferir no PC de verdade.
    static int logsAppBar;
    static IntPtr RepassarAppBar(IntPtr explorer, IntPtr w, IntPtr l, COPYDATASTRUCT cds)
    {
        // Conferido no PC de verdade (0.5.13): o pedido leva o endereço dos dados dentro do app que pediu + o número do
        // processo dele, e o Explorer lê/escreve direto lá. Então repassar como veio funciona; só anota se falhar.
        IntPtr res = IntPtr.Zero;
        if (explorer == IntPtr.Zero) return res;
        var ok = SendMessageTimeout(explorer, WM_COPYDATA, w, l, 0x2, 3000, out res);
        if (ok == IntPtr.Zero && logsAppBar++ < 40) Dados.Log("bandeja/appbar: o Explorer não respondeu a um pedido de reserva");
        return res;
    }

    // Os dados chegam no formato de 32 bits do Windows (mesmo em PC de 64 bits):
    // assinatura, comando, e o NOTIFYICONDATA com as alças (janela, ícone) em 4 bytes.
    static bool Receber(COPYDATASTRUCT cds)
    {
        if (cds.cbData < 8 + 24 || cds.cbData > 65536 || cds.lpData == IntPtr.Zero) return false;
        var b = new byte[cds.cbData];
        Marshal.Copy(cds.lpData, b, 0, cds.cbData);
        uint comando = BitConverter.ToUInt32(b, 4);
        int o = 8; // NOTIFYICONDATA
        IntPtr dono = new IntPtr(BitConverter.ToInt32(b, o + 4));
        uint id = BitConverter.ToUInt32(b, o + 8), flags = BitConverter.ToUInt32(b, o + 12), mensagem = BitConverter.ToUInt32(b, o + 16);
        IntPtr hIcon = new IntPtr(BitConverter.ToInt32(b, o + 20));
        string dica = Texto(b, o + 24, 128);
        int depoisDica = o + 24 + 256;
        uint estado = Le(b, depoisDica), mascara = Le(b, depoisDica + 4);
        int versaoEm = depoisDica + 8 + 512; // depois do szInfo[256]
        uint versao = Le(b, versaoEm);
        int guidEm = versaoEm + 4 + 128 + 4; // depois do szInfoTitle[64] e do dwInfoFlags
        var guid = (flags & NIF_GUID) != 0 && b.Length >= guidEm + 16 ? new Guid(b.AsSpan(guidEm, 16)) : Guid.Empty;

        lock (trava)
        {
            if (!desejada) return false;
            var ic = icones.FirstOrDefault(i => guid != Guid.Empty ? i.Guid == guid : i.Dono == dono && i.Id == id);
            // Alguns apps passam do identificador antigo para GUID; não duplique o mesmo ícone.
            if (ic == null && guid != Guid.Empty && dono != IntPtr.Zero && (comando == NIM_ADD || comando == NIM_MODIFY))
            {
                ic = icones.FirstOrDefault(i => i.Guid == Guid.Empty && i.Dono == dono && i.Id == id);
                if (ic != null) ic.Guid = guid;
            }
            switch (comando)
            {
                case NIM_ADD:
                case NIM_MODIFY:
                    if (ic == null)
                    {
                        if (comando == NIM_MODIFY && (flags & NIF_ICON) == 0) return false;
                        ic = new Icone { Dono = dono, Id = id, Guid = guid };
                        GetWindowThreadProcessId(dono, out ic.Pid);
                        icones.Add(ic);
                    }
                    else if (comando == NIM_ADD) ic.Escondido = false; // novo cadastro não herda estado oculto antigo
                    if ((flags & NIF_MESSAGE) != 0) ic.Mensagem = mensagem;
                    if ((flags & NIF_TIP) != 0) ic.Dica = dica;
                    if ((flags & NIF_STATE) != 0 && (mascara & NIS_HIDDEN) != 0) ic.Escondido = (estado & NIS_HIDDEN) != 0;
                    if ((flags & NIF_ICON) != 0 && hIcon != IntPtr.Zero)
                    {
                        string imagem = Png(hIcon);
                        // Falha transitória na conversão não apaga a última imagem válida.
                        if (imagem != "") ic.Png = imagem;
                    }
                    if (!ic.Anotado) { ic.Anotado = true; Dados.Log($"bandeja/ícone: \"{ic.Dica.Split('\n')[0]}\" (processo {ic.Pid}){(ic.Escondido ? " escondido" : "")}{(ic.Png == "" ? " sem imagem" : "")}"); }
                    if (dono != IntPtr.Zero)
                    {
                        if (ic.Dono != dono || comando == NIM_ADD || (flags & NIF_MESSAGE) != 0) ic.Id = id;
                        ic.Dono = dono;
                        if (GetWindowThreadProcessId(dono, out uint novoPid) != 0) { ic.Pid = novoPid; ic.SemJanela = 0; }
                    } // aviso sem janela (só pelo GUID) não apaga a que já sabemos
                    break;
                case NIM_DELETE:
                    if (ic == null) return false;
                    icones.Remove(ic);
                    Dados.Log($"bandeja/ícone saiu: \"{ic.Dica.Split('\n')[0]}\"");
                    break;
                case NIM_SETVERSION:
                    if (ic == null) return false;
                    ic.Versao = versao;
                    Dados.Log($"bandeja/versão: \"{ic.Dica.Split('\n')[0]}\" usa a versão {versao}");
                    break;
                case NIM_SETFOCUS:
                    return true;
                default:
                    return false;
            }
        }
        Avisar();
        return true;
    }

    static uint Le(byte[] b, int i) => i + 4 <= b.Length ? BitConverter.ToUInt32(b, i) : 0;
    static string Texto(byte[] b, int i, int chars)
    {
        int n = Math.Min(chars * 2, b.Length - i); if (n <= 0) return "";
        var s = Encoding.Unicode.GetString(b, i, n); int z = s.IndexOf('\0');
        return (z >= 0 ? s[..z] : s).Trim();
    }

    static string Png(IntPtr hIcon)
    {
        try
        {
            using var ic = Icon.FromHandle(hIcon);
            using var bmp = ic.ToBitmap();
            using var ms = new MemoryStream();
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            return "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
        }
        catch { return ""; }
    }

    // App que fechou sem tirar o ícone: some da lista
    static void Limpar()
    {
        bool tirou;
        lock (trava)
        {
            foreach (var i in icones)
            {
                bool viva = IsWindow(i.Dono) && GetWindowThreadProcessId(i.Dono, out uint pid) != 0 && pid == i.Pid;
                i.SemJanela = viva ? 0 : i.SemJanela + 1;
            }
            var mortos = icones.Where(i => i.SemJanela >= 3).ToList();
            foreach (var m in mortos) Dados.Log($"bandeja/ícone saiu (app fechou): \"{m.Dica.Split('\n')[0]}\"");
            tirou = icones.RemoveAll(i => i.SemJanela >= 3) > 0;
        }
        if (tirou) Avisar();
    }

    // Junta várias mudanças seguidas (ícone animado, por exemplo) num aviso só para a tela
    static void Avisar()
    {
        if (Interlocked.Increment(ref mudancas) > 1) return;
        Task.Delay(300).ContinueWith(_ => { Interlocked.Exchange(ref mudancas, 0); try { mudou?.Invoke(); } catch { } });
    }

    // Clique no ícone dentro da ilha: manda para o app o mesmo recado que a barra do Windows mandaria.
    // x, y: ponto da tela (pixels) onde o ícone está (apps novos abrem o menu ali; os antigos, onde está o mouse, que é o mesmo lugar).
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string t);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    // O app abriu algo? (um menu na tela, ou uma janela dele veio para a frente)
    static bool AppReagiu(uint pid)
    {
        var menu = FindWindow("#32768", null);
        if (menu != IntPtr.Zero && IsWindowVisible(menu)) return true;
        GetWindowThreadProcessId(GetForegroundWindow(), out uint frente);
        return frente != (uint)Environment.ProcessId; // qualquer coisa que não seja a ilha veio para a frente (a Steam abre o menu por outro processo)
    }

    // Shell_NotifyIconGetRect: o app pergunta onde o ícone dele está na tela. A barra do Windows está escondida, então a
    // resposta dela não serve; quem responde é a Ilhota, com o lugar do ícone dentro da caixa (o último clique nele).
    // Formato: assinatura, pergunta (1 = canto de cima/esquerda, 2 = canto de baixo/direita), tamanho, janela, id, GUID.
    static readonly Dictionary<string, (int x, int y)> ondeClicou = new();
    static IntPtr OndeEstaOIcone(COPYDATASTRUCT cds)
    {
        try
        {
            if (cds.cbData < 32) return IntPtr.Zero;
            var b = new byte[cds.cbData]; Marshal.Copy(cds.lpData, b, 0, cds.cbData);
            uint pergunta = BitConverter.ToUInt32(b, 4);
            IntPtr dono = new IntPtr(BitConverter.ToInt32(b, 12)); uint id = BitConverter.ToUInt32(b, 16);
            var guid = new Guid(b.AsSpan(20, 16));
            Icone ic;
            lock (trava) ic = icones.FirstOrDefault(i => guid != Guid.Empty && i.Guid == guid) ?? icones.FirstOrDefault(i => i.Dono == dono && i.Id == id);
            (int x, int y) c;
            if (ic == null || !ondeClicou.TryGetValue(ic.Chave, out c)) { Nativo.GetCursorPos(out var p); c = (p.X, p.Y); }
            int l = c.x - 16, t = c.y - 16, r = c.x + 16, bb = c.y + 16;
            Dados.Log($"bandeja/onde: \"{ic?.Dica.Split('\n')[0] ?? "?"}\" perguntou ({pergunta}) → {c.x},{c.y}");
            return pergunta == 1 ? (IntPtr)((t << 16) | (l & 0xFFFF)) : (IntPtr)((bb << 16) | (r & 0xFFFF));
        }
        catch (Exception e) { Dados.Log("bandeja/onde: " + e.Message); return IntPtr.Zero; }
    }
    [DllImport("user32.dll", SetLastError = true, EntryPoint = "PostMessageW")] static extern bool PostMessageErro(IntPtr h, uint msg, IntPtr w, IntPtr l);
    // Devolve o processo do app (0 se não achou), para a ilha acompanhar o menu dele
    public static uint Clicar(string chave, string botao, int x, int y)
    {
        Icone ic;
        lock (trava) ic = icones.FirstOrDefault(i => i.Chave == chave);
        // Segurança do Windows não responde a cliques repassados: (nem tem janela para receber): qualquer clique abre o app dela
        try
        {
            string dc = ic?.Dica ?? "";
            bool seg = dc.StartsWith("Segurança do Windows") || dc.StartsWith("Windows Security");
            if (!seg && ic != null) { try { using var pr = System.Diagnostics.Process.GetProcessById((int)ic.Pid); seg = pr.ProcessName.Equals("SecurityHealthSystray", StringComparison.OrdinalIgnoreCase); } catch { } }
            if (seg)
            { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("windowsdefender:") { UseShellExecute = true }); Dados.Log("bandeja/clique: abri a Segurança do Windows"); return 1; }
        }
        catch { }
        if (ic == null || ic.Mensagem == 0 || !IsWindow(ic.Dono) || GetWindowThreadProcessId(ic.Dono, out uint pidAtual) == 0 || pidAtual != ic.Pid) { Dados.Log("bandeja/clique: ícone sem janela (" + (ic?.Dica ?? chave) + ")"); return 0; }
        AllowSetForegroundWindow(ic.Pid); // para o app conseguir vir para a frente e abrir o menu dele
        lock (trava) ondeClicou[ic.Chave] = (x, y);
        IntPtr W(uint m) => ic.Versao >= 4 ? (IntPtr)((y << 16) | (x & 0xFFFF)) : (IntPtr)ic.Id;
        IntPtr L(uint m) => ic.Versao >= 4 ? (IntPtr)(((int)ic.Id << 16) | (int)m) : (IntPtr)m;
        int erros = 0, ultimoErro = 0;
        void Mandar(uint m) { if (!PostMessageErro(ic.Dono, ic.Mensagem, W(m), L(m))) { erros++; ultimoErro = Marshal.GetLastWin32Error(); } }
        switch (botao)
        {
            case "dir":
                Mandar(0x204); Mandar(0x205); // botão direito desce e sobe
                if (ic.Versao >= 4) Mandar(0x7B); // WM_CONTEXTMENU
                break;
            case "duplo":
                Mandar(0x201); Mandar(0x202); Mandar(0x203); Mandar(0x202);
                break;
            default:
                Mandar(0x201); Mandar(0x202); // botão esquerdo desce e sobe
                if (ic.Versao >= 4) Mandar(0x400); // NIN_SELECT
                break;
        }
        // Plano B: alguns apps (Sunshine, Google Drive) dizem que usam o jeito antigo mas só respondem ao novo
        // (ou trocaram de jeito antes da Ilhota ligar). Se em 0,4 s nada abriu, manda de novo no formato novo.
        if (ic.Versao < 4 && erros == 0)
        {
            var icone = ic; string b2 = botao;
            Task.Run(async () =>
            {
                await Task.Delay(400);
                if (AppReagiu(icone.Pid)) return;
                AllowSetForegroundWindow(icone.Pid);
                IntPtr wn = (IntPtr)((y << 16) | (x & 0xFFFF));
                void Novo(uint m) => PostMessage(icone.Dono, icone.Mensagem, wn, (IntPtr)(((int)icone.Id << 16) | (int)m));
                if (b2 == "dir") { Novo(0x204); Novo(0x205); Novo(0x7B); } else { Novo(0x201); Novo(0x202); Novo(0x400); }
                Dados.Log($"bandeja/clique: \"{icone.Dica.Split('\n')[0]}\" não reagiu; mandei no formato novo");
            });
        }
        string nome = ""; try { using var p = System.Diagnostics.Process.GetProcessById((int)ic.Pid); nome = p.ProcessName; } catch { }
        Dados.Log($"bandeja/clique: {botao} em \"{ic.Dica.Split('\n')[0]}\" ({nome}), versão {ic.Versao}, mensagem {ic.Mensagem:X}, id {ic.Id}" +
            (erros > 0 ? $", NÃO ENTREGOU ({erros}x, erro {ultimoErro}{(ultimoErro == 5 ? ": app rodando como administrador" : "")})" : ", entregue"));
        return ic.Pid;
    }
}
