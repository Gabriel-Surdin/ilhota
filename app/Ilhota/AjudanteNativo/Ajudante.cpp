// O ajudante da Ilhota: a única parte que roda como administrador, e só se a pessoa ligar.
//
// A Ilhota continua um programa comum. Ela pede e este programa faz, de uma lista fechada: medir e esvaziar pastas de
// sobra do Windows, liberar memória e avisar da tecla Windows. Nunca recebe um caminho nem um comando pelo pedido.
//
//   --instalar <SID>            copia para Arquivos de Programas e cria a tarefa que o abre sem perguntar de novo
//   --remover                   desfaz
//   --servir                    fica atendendo (aberto pela tarefa); fecha sozinho quando a Ilhota fecha
//   --liberar <SID> <pasta>     dá à pessoa a leitura de uma pasta protegida (sempre com a autorização do Windows)
//
// Só usa bibliotecas que o Windows carrega da pasta dele, para ninguém trocar uma por outra ao lado do programa.
#define NTDDI_VERSION 0x0A000005
#include <windows.h>
#include <psapi.h>
#include <shlobj.h>
#include <sddl.h>
#include <aclapi.h>
#include <tlhelp32.h>
#include <string>
#include <vector>
#include <thread>
#include <atomic>
#include <functional>

static const int VERSAO = 1; // muda só quando este programa muda: aí a Ilhota pede para atualizar (a mesma em Ajudante.cs)
static const wchar_t* TAREFA = L"Ilhota (ajudante)";
static const wchar_t* JANELA = L"Ilhota";
typedef std::wstring W;

static W Pasta(REFKNOWNFOLDERID id) { PWSTR p = nullptr; W r; if (SHGetKnownFolderPath(id, 0, nullptr, &p) == S_OK) r = p; CoTaskMemFree(p); return r; }
static W PastaWindows() { wchar_t b[MAX_PATH]; UINT n = GetSystemWindowsDirectoryW(b, MAX_PATH); return n && n < MAX_PATH ? W(b, n) : W(); }
static W Eu() { std::vector<wchar_t> b(32768); DWORD n = GetModuleFileNameW(nullptr, b.data(), (DWORD)b.size()); return W(b.data(), n); }
static W Casa() { return Pasta(FOLDERID_ProgramFiles) + L"\\Ilhota"; }
static W Instalado() { return Casa() + L"\\IlhotaAjudante.exe"; }

static bool Elevado()
{
    HANDLE t; if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &t)) return false;
    TOKEN_ELEVATION e{}; DWORD n; bool r = GetTokenInformation(t, TokenElevation, &e, sizeof e, &n) && e.TokenIsElevated; CloseHandle(t); return r;
}
static bool Privilegio(const wchar_t* nome)
{
    HANDLE t; if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, &t)) return false;
    TOKEN_PRIVILEGES p{ 1 }; p.Privileges[0].Attributes = SE_PRIVILEGE_ENABLED;
    bool r = LookupPrivilegeValueW(nullptr, nome, &p.Privileges[0].Luid) && AdjustTokenPrivileges(t, FALSE, &p, 0, nullptr, nullptr) && GetLastError() == ERROR_SUCCESS;
    CloseHandle(t); return r;
}
static W MeuSid()
{
    HANDLE t; W r; if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &t)) return r;
    BYTE b[256]; DWORD n; LPWSTR s; if (GetTokenInformation(t, TokenUser, b, sizeof b, &n) && ConvertSidToStringSidW(((TOKEN_USER*)b)->User.Sid, &s)) { r = s; LocalFree(s); } CloseHandle(t); return r;
}
static bool SidBom(const W& s) { PSID p; if (s.size() > 190 || !ConvertStringSidToSidW(s.c_str(), &p)) return false; LocalFree(p); return s.find_first_not_of(L"S-0123456789") == W::npos; }
static bool Igual(const W& a, const W& b) { return CompareStringOrdinal(a.c_str(), (int)a.size(), b.c_str(), (int)b.size(), TRUE) == CSTR_EQUAL; }

// ---------------------------------------------------------------- limpar
struct Alvo { const char* id; std::vector<W> raizes; int dias; const wchar_t* so; };
static std::vector<Alvo> Alvos()
{
    W win = PastaWindows(), dados = Pasta(FOLDERID_ProgramData); if (win.empty() || dados.empty()) return {}; W disco = win.substr(0, 2);
    return {
        { "wintemp", { win + L"\\Temp" }, 1, nullptr },
        { "atualizacoes", { win + L"\\SoftwareDistribution\\Download", win + L"\\ServiceProfiles\\NetworkService\\AppData\\Local\\Microsoft\\Windows\\DeliveryOptimization\\Cache" }, 10, nullptr },
        { "winerros", { dados + L"\\Microsoft\\Windows\\WER\\ReportArchive", dados + L"\\Microsoft\\Windows\\WER\\ReportQueue", win + L"\\Minidump", win + L"\\LiveKernelReports" }, 7, nullptr },
        { "winlogs", { win + L"\\Logs\\CBS", win + L"\\Logs\\DISM", win + L"\\Logs\\WindowsUpdate", win + L"\\Panther" }, 7, nullptr },
        { "drivers", { disco + L"\\NVIDIA", disco + L"\\AMD", dados + L"\\NVIDIA Corporation\\Downloader" }, 7, nullptr },
        { "prefetch", { win + L"\\Prefetch" }, 1, L".pf" },
    };
}
static W Final(HANDLE h) { std::vector<wchar_t> b(33000); DWORD n = GetFinalPathNameByHandleW(h, b.data(), (DWORD)b.size(), FILE_NAME_NORMALIZED | VOLUME_NAME_DOS); return n && n < b.size() ? W(b.data(), n) : W(); }
static ULONGLONG Agora() { FILETIME f; GetSystemTimeAsFileTime(&f); return ((ULONGLONG)f.dwHighDateTime << 32) | f.dwLowDateTime; }
static ULONGLONG Hora(FILETIME f) { return ((ULONGLONG)f.dwHighDateTime << 32) | f.dwLowDateTime; }

// Apaga pelo próprio arquivo aberto, e só depois de o Windows dizer que ele está mesmo dentro da pasta da lista. Se alguém
// trocar uma pasta por um atalho para outro lugar no meio do caminho, o lugar de verdade não confere e nada é apagado.
static bool Apagar(const W& caminho, const W& raiz)
{
    HANDLE h = CreateFileW(caminho.c_str(), DELETE | FILE_READ_ATTRIBUTES, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, nullptr, OPEN_EXISTING, FILE_FLAG_OPEN_REPARSE_POINT | FILE_FLAG_BACKUP_SEMANTICS, nullptr);
    if (h == INVALID_HANDLE_VALUE) return false;
    W onde = Final(h), dentro = raiz + L"\\"; bool ok = false;
    if (onde.size() > dentro.size() && Igual(onde.substr(0, dentro.size()), dentro))
    {
        FILE_DISPOSITION_INFO_EX x{ FILE_DISPOSITION_FLAG_DELETE | FILE_DISPOSITION_FLAG_POSIX_SEMANTICS | FILE_DISPOSITION_FLAG_IGNORE_READONLY_ATTRIBUTE };
        ok = SetFileInformationByHandle(h, (FILE_INFO_BY_HANDLE_CLASS)21 /* FileDispositionInfoEx */, &x, sizeof x);
        if (!ok) { FILE_DISPOSITION_INFO y{ TRUE }; ok = SetFileInformationByHandle(h, FileDispositionInfo, &y, sizeof y); }
    }
    CloseHandle(h); return ok;
}
static ULONGLONG Andar(const W& pasta, const W& raiz, ULONGLONG limite, const wchar_t* so, bool apagar, int fundo)
{
    if (fundo > 60) return 0; ULONGLONG soma = 0; WIN32_FIND_DATAW d;
    HANDLE f = FindFirstFileExW((pasta + L"\\*").c_str(), FindExInfoBasic, &d, FindExSearchNameMatch, nullptr, FIND_FIRST_EX_LARGE_FETCH); if (f == INVALID_HANDLE_VALUE) return 0;
    do
    {
        W nome = d.cFileName; if (nome == L"." || nome == L"..") continue; W c = pasta + L"\\" + nome;
        if (d.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT) continue; // atalho para outro lugar: nem mede nem entra
        bool velho = Hora(d.ftLastWriteTime) < limite && Hora(d.ftCreationTime) < limite;
        if (d.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY)
        {
            if (so) continue; soma += Andar(c, raiz, limite, so, apagar, fundo + 1);
            if (apagar && velho) Apagar(c, raiz); // só sai se ficou vazia
        }
        else if (velho && (!so || (nome.size() > wcslen(so) && Igual(nome.substr(nome.size() - wcslen(so)), so))))
        {
            ULONGLONG n = ((ULONGLONG)d.nFileSizeHigh << 32) | d.nFileSizeLow; if (!apagar || Apagar(c, raiz)) soma += n;
        }
    } while (FindNextFileW(f, &d));
    FindClose(f); return soma;
}
static ULONGLONG Fazer(const Alvo& a, bool apagar)
{
    ULONGLONG soma = 0, limite = Agora() - (ULONGLONG)a.dias * 864000000000ULL;
    for (auto& r : a.raizes)
    {
        HANDLE h = CreateFileW((L"\\\\?\\" + r).c_str(), FILE_READ_ATTRIBUTES | FILE_LIST_DIRECTORY, FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr, OPEN_EXISTING, FILE_FLAG_OPEN_REPARSE_POINT | FILE_FLAG_BACKUP_SEMANTICS, nullptr);
        if (h == INVALID_HANDLE_VALUE) continue; W f = Final(h); BY_HANDLE_FILE_INFORMATION i{}; GetFileInformationByHandle(h, &i);
        if (Igual(f, L"\\\\?\\" + r) && (i.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) && !(i.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT)) soma += Andar(f, f, limite, a.so, apagar, 0);
        CloseHandle(h);
    }
    return soma;
}

// ---------------------------------------------------------------- memória
static ULONGLONG Livre() { MEMORYSTATUSEX m{ sizeof m }; GlobalMemoryStatusEx(&m); return m.ullAvailPhys; }
static void LiberarMemoria()
{
    typedef LONG(NTAPI* Pedir)(int, void*, ULONG); auto nt = (Pedir)GetProcAddress(GetModuleHandleW(L"ntdll.dll"), "NtSetSystemInformation");
    Privilegio(SE_DEBUG_NAME); Privilegio(SE_PROF_SINGLE_PROCESS_NAME); Privilegio(SE_INCREASE_QUOTA_NAME);
    DWORD frente = 0; GetWindowThreadProcessId(GetForegroundWindow(), &frente); // o programa em uso fica como está, para não engasgar
    HANDLE s = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0); PROCESSENTRY32W p{ sizeof p };
    if (s != INVALID_HANDLE_VALUE)
    {
        for (BOOL ha = Process32FirstW(s, &p); ha; ha = Process32NextW(s, &p))
        {
            if (p.th32ProcessID < 8 || p.th32ProcessID == frente || p.th32ParentProcessID == frente || !_wcsicmp(p.szExeFile, L"dwm.exe") || !_wcsicmp(p.szExeFile, L"audiodg.exe")) continue;
            HANDLE h = OpenProcess(PROCESS_SET_QUOTA | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, p.th32ProcessID); if (h) { K32EmptyWorkingSet(h); CloseHandle(h); }
        }
        CloseHandle(s);
    }
    if (nt) for (int c : { 3 /* grava o que mudou */, 4 /* esvazia a reserva */ }) nt(80 /* SystemMemoryListInformation */, &c, sizeof c);
}

// ---------------------------------------------------------------- tecla Windows com um programa de administrador na frente
// O Windows não conta essas teclas para programas comuns. Aqui só se olha a tecla Windows sozinha; nenhuma outra é guardada nem repassada.
static std::atomic<bool> tecla{ false }; static bool winDesceu, outra; static HHOOK gancho; static DWORD linhaTecla; static UINT avisoBusca;
static bool FrenteElevada()
{
    DWORD id = 0; GetWindowThreadProcessId(GetForegroundWindow(), &id); HANDLE p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, id); if (!p) return false;
    HANDLE t; bool r = false; if (OpenProcessToken(p, TOKEN_QUERY, &t)) { TOKEN_ELEVATION e{}; DWORD n; r = GetTokenInformation(t, TokenElevation, &e, sizeof e, &n) && e.TokenIsElevated; CloseHandle(t); }
    CloseHandle(p); return r;
}
static LRESULT CALLBACK Gancho(int c, WPARAM w, LPARAM l)
{
    if (c == HC_ACTION && tecla)
    {
        auto k = (KBDLLHOOKSTRUCT*)l; bool win = k->vkCode == VK_LWIN || k->vkCode == VK_RWIN, desce = w == WM_KEYDOWN || w == WM_SYSKEYDOWN;
        if (!(k->flags & LLKHF_INJECTED))
        {
            if (win && desce) { if (!winDesceu) { winDesceu = true; outra = false; } }
            else if (desce) outra = true;
            else if (win && winDesceu)
            {
                winDesceu = false;
                if (!outra && FrenteElevada() && FindWindowW(nullptr, JANELA)) { keybd_event(0xE8, 0, 0, 0); keybd_event(0xE8, 0, KEYEVENTF_KEYUP, 0); PostThreadMessageW(linhaTecla, WM_APP, 0, 0); } // assim o Iniciar não abre
            }
        }
    }
    return CallNextHookEx(gancho, c, w, l);
}
static void AbrirBusca()
{
    HWND j = FindWindowW(nullptr, JANELA); if (!j) return; DWORD dela = 0; GetWindowThreadProcessId(j, &dela);
    DWORD a = GetWindowThreadProcessId(GetForegroundWindow(), nullptr), eu = GetCurrentThreadId(); bool junto = a && a != eu && AttachThreadInput(eu, a, TRUE);
    AllowSetForegroundWindow(dela); SetForegroundWindow(j); if (junto) AttachThreadInput(eu, a, FALSE); PostMessageW(j, avisoBusca, 0, 0);
}
static void LinhaTecla()
{
    linhaTecla = GetCurrentThreadId(); avisoBusca = RegisterWindowMessageW(L"Ilhota.AbrirBusca"); gancho = SetWindowsHookExW(WH_KEYBOARD_LL, Gancho, GetModuleHandleW(nullptr), 0);
    MSG m; while (GetMessageW(&m, nullptr, 0, 0) > 0) if (m.message == WM_APP) AbrirBusca();
}

// ---------------------------------------------------------------- atender
static std::string Atender(const std::string& pedido)
{
    std::vector<std::string> p; for (size_t i = 0; i < pedido.size();) { size_t f = pedido.find(' ', i); if (f == std::string::npos) f = pedido.size(); if (f > i) p.push_back(pedido.substr(i, f - i)); i = f + 1; }
    if (p.empty()) return "erro"; auto n = [](ULONGLONG v) { return std::to_string(v); };
    if (p[0] == "ola") return "ok " + std::to_string(VERSAO);
    if (p[0] == "medir") { std::string r = "ok"; for (auto& a : Alvos()) r += std::string(" ") + a.id + "=" + n(Fazer(a, false)); return r; }
    if (p[0] == "limpar" && p.size() == 2) { for (auto& a : Alvos()) if (p[1] == a.id) return "ok " + n(Fazer(a, true)); return "erro"; }
    if (p[0] == "memoria") { ULONGLONG antes = Livre(); LiberarMemoria(); Sleep(400); return "ok " + n(antes) + " " + n(Livre()); }
    if (p[0] == "tecla" && p.size() == 2) { tecla = p[1] == "1"; return "ok"; }
    return "erro";
}
static int Servir()
{
    if (!Elevado()) return 2;
    DWORD sessao = 0; ProcessIdToSessionId(GetCurrentProcessId(), &sessao); W nome = L"\\\\.\\pipe\\Ilhota.Ajudante." + std::to_wstring(sessao);
    // só a própria pessoa (e não pela rede); a última parte deixa um programa comum falar com este
    W regra = L"D:P(A;;0x12019F;;;" + MeuSid() + L")S:(ML;;NW;;;ME)"; SECURITY_ATTRIBUTES sa{ sizeof sa };
    if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(regra.c_str(), SDDL_REVISION_1, &sa.lpSecurityDescriptor, nullptr)) return 3;
    HANDLE c = CreateNamedPipeW(nome.c_str(), PIPE_ACCESS_DUPLEX | FILE_FLAG_FIRST_PIPE_INSTANCE | FILE_FLAG_OVERLAPPED, PIPE_TYPE_BYTE | PIPE_WAIT | PIPE_REJECT_REMOTE_CLIENTS, 1, 4096, 4096, 0, &sa);
    if (c == INVALID_HANDLE_VALUE) return 4;
    std::thread(LinhaTecla).detach(); int sem = 0; HANDLE ev = CreateEventW(nullptr, TRUE, FALSE, nullptr);
    auto espera = [&](OVERLAPPED& o, BOOL feito, DWORD ms, DWORD& n) { if (!feito && GetLastError() != ERROR_IO_PENDING) return false; if (WaitForSingleObject(o.hEvent, ms) != WAIT_OBJECT_0) { CancelIoEx(c, &o); GetOverlappedResult(c, &o, &n, TRUE); return false; } return GetOverlappedResult(c, &o, &n, FALSE) != 0; };
    for (;;)
    {
        OVERLAPPED o{}; o.hEvent = ev; ResetEvent(ev); DWORD n = 0; bool veio = ConnectNamedPipe(c, &o) != 0; if (!veio) { DWORD e = GetLastError(); veio = e == ERROR_PIPE_CONNECTED; if (!veio && e != ERROR_IO_PENDING) { DisconnectNamedPipe(c); Sleep(200); continue; } }
        while (!veio)
        {
            if (WaitForSingleObject(ev, 5000) == WAIT_OBJECT_0) { veio = GetOverlappedResult(c, &o, &n, FALSE) != 0; break; }
            sem = FindWindowW(nullptr, JANELA) ? 0 : sem + 1; if (sem > 12) return 0; // a Ilhota fechou há um minuto
        }
        if (veio)
        {
            char b[512]; std::string t; while (t.size() < 512 && t.find('\n') == std::string::npos) { OVERLAPPED r{}; r.hEvent = ev; ResetEvent(ev); if (!espera(r, ReadFile(c, b, sizeof b, nullptr, &r), 2000, n) || !n) break; t.append(b, n); }
            size_t f = t.find('\n'); if (f != std::string::npos) { std::string s = Atender(t.substr(0, f)) + "\n"; OVERLAPPED w{}; w.hEvent = ev; ResetEvent(ev); espera(w, WriteFile(c, s.data(), (DWORD)s.size(), nullptr, &w), 2000, n); OVERLAPPED r{}; r.hEvent = ev; ResetEvent(ev); espera(r, ReadFile(c, b, 1, nullptr, &r), 2000, n); /* até o outro lado fechar */ }
        }
        DisconnectNamedPipe(c);
    }
}

// ---------------------------------------------------------------- instalar e tirar
static int Rodar(W linha)
{
    wchar_t sis[MAX_PATH]; GetSystemDirectoryW(sis, MAX_PATH); W exe = W(sis) + L"\\schtasks.exe"; linha = L"\"" + exe + L"\" " + linha; STARTUPINFOW s{ sizeof s }; PROCESS_INFORMATION p{};
    if (!CreateProcessW(exe.c_str(), linha.data(), nullptr, nullptr, FALSE, CREATE_NO_WINDOW, nullptr, sis, &s, &p)) return -1;
    WaitForSingleObject(p.hProcess, 20000); DWORD r = 1; GetExitCodeProcess(p.hProcess, &r); CloseHandle(p.hThread); CloseHandle(p.hProcess); return (int)r;
}
static void FecharOutros()
{
    HANDLE s = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0); PROCESSENTRY32W p{ sizeof p }; if (s == INVALID_HANDLE_VALUE) return;
    for (BOOL ha = Process32FirstW(s, &p); ha; ha = Process32NextW(s, &p))
        if (!_wcsicmp(p.szExeFile, L"IlhotaAjudante.exe") && p.th32ProcessID != GetCurrentProcessId()) { HANDLE h = OpenProcess(PROCESS_TERMINATE | SYNCHRONIZE, FALSE, p.th32ProcessID); if (h) { TerminateProcess(h, 0); WaitForSingleObject(h, 3000); CloseHandle(h); } }
    CloseHandle(s);
}
static int Instalar(const W& sid)
{
    if (!Elevado()) return 2; if (!SidBom(sid)) return 3; FecharOutros(); W casa = Casa(), exe = Instalado(); CreateDirectoryW(casa.c_str(), nullptr);
    DWORD a = GetFileAttributesW(casa.c_str()); if (a == INVALID_FILE_ATTRIBUTES || (a & FILE_ATTRIBUTE_REPARSE_POINT)) return 4;
    if (!CopyFileW(Eu().c_str(), exe.c_str(), FALSE)) return 5;
    W x = L"\xFEFF<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">"
        L"<RegistrationInfo><Description>Limpeza do Windows, memória e tecla Windows, a pedido da Ilhota.</Description></RegistrationInfo>"
        L"<Principals><Principal id=\"Author\"><UserId>" + sid + L"</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>"
        L"<Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowStartOnDemand>true</AllowStartOnDemand><ExecutionTimeLimit>PT0S</ExecutionTimeLimit></Settings>"
        L"<Actions Context=\"Author\"><Exec><Command>&quot;" + exe + L"&quot;</Command><Arguments>--servir</Arguments></Exec></Actions></Task>";
    W arq = casa + L"\\tarefa.xml"; HANDLE h = CreateFileW(arq.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, 0, nullptr); if (h == INVALID_HANDLE_VALUE) return 6;
    DWORD n; WriteFile(h, x.data(), (DWORD)(x.size() * 2), &n, nullptr); CloseHandle(h);
    int r = Rodar(W(L"/create /f /tn \"") + TAREFA + L"\" /xml \"" + arq + L"\""); DeleteFileW(arq.c_str()); if (r) return 7;
    return 0;
}
static int Remover()
{
    if (!Elevado()) return 2; Rodar(W(L"/delete /f /tn \"") + TAREFA + L"\""); FecharOutros(); W exe = Instalado();
    if (!DeleteFileW(exe.c_str()) && GetLastError() != ERROR_FILE_NOT_FOUND) MoveFileExW(exe.c_str(), nullptr, MOVEFILE_DELAY_UNTIL_REBOOT); RemoveDirectoryW(Casa().c_str()); return 0;
}
// O mesmo que o Explorador do Windows faz no "Continuar": a pessoa passa a poder ler a pasta. Só ler, nunca mudar.
static int Liberar(const W& sid, const W& pasta)
{
    if (!Elevado()) return 2; PSID s; if (!SidBom(sid) || !ConvertStringSidToSidW(sid.c_str(), &s)) return 3;
    // as pastas do Windows são do instalador dele, e nem um administrador muda a permissão delas sem pedir por estes dois
    Privilegio(SE_BACKUP_NAME); Privilegio(SE_RESTORE_NAME);
    HANDLE h = CreateFileW(pasta.c_str(), READ_CONTROL | WRITE_DAC | FILE_READ_ATTRIBUTES, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, nullptr, OPEN_EXISTING, FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAG_OPEN_REPARSE_POINT, nullptr);
    if (h == INVALID_HANDLE_VALUE) return 5; BY_HANDLE_FILE_INFORMATION i{}; GetFileInformationByHandle(h, &i);
    if (!(i.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) || (i.dwFileAttributes & FILE_ATTRIBUTE_REPARSE_POINT)) { CloseHandle(h); return 6; }
    PACL velha, nova; PSECURITY_DESCRIPTOR d; if (GetSecurityInfo(h, SE_FILE_OBJECT, DACL_SECURITY_INFORMATION, nullptr, nullptr, &velha, nullptr, &d)) { CloseHandle(h); return 7; }
    EXPLICIT_ACCESSW e{}; e.grfAccessPermissions = FILE_GENERIC_READ | FILE_GENERIC_EXECUTE; e.grfAccessMode = GRANT_ACCESS; e.grfInheritance = SUB_CONTAINERS_AND_OBJECTS_INHERIT; e.Trustee.TrusteeForm = TRUSTEE_IS_SID; e.Trustee.ptstrName = (LPWSTR)s;
    int r = SetEntriesInAclW(1, &e, velha, &nova) ? 8 : SetSecurityInfo(h, SE_FILE_OBJECT, DACL_SECURITY_INFORMATION, nullptr, nullptr, nova, nullptr) ? 9 : 0; CloseHandle(h); return r;
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int)
{
    SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32); int n; LPWSTR* a = CommandLineToArgvW(GetCommandLineW(), &n); if (!a || n < 2) return 1; W m = a[1];
    if (m == L"--servir") return Servir(); if (m == L"--instalar" && n == 3) return Instalar(a[2]); if (m == L"--remover") return Remover(); if (m == L"--liberar" && n == 4) return Liberar(a[2], a[3]);
    return 1;
}
