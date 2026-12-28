; Instalador da Ilhota (Inno Setup 6). Montado pelo GitHub Actions; não precisa rodar à mão.
; Instala por usuário em %LOCALAPPDATA%\Programs\Ilhota, sem pedir administrador
; (assim as atualizações automáticas também não pedem). Aparece em Configurações > Aplicativos / Painel de Controle.
; Desinstalar: primeiro fecha a Ilhota e devolve a barra do Windows, depois apaga tudo.

#ifndef Versao
  #define Versao "0.0.0"
#endif
#ifndef Origem
  #define Origem "..\publicar"
#endif

[Setup]
AppId={{6E7C2B51-3A8D-4F0E-9B6C-1D2E3F4A5B6C}
AppName=Ilhota
AppVersion={#Versao}
AppVerName=Ilhota {#Versao}
AppPublisher=Gabriel Surdin
DefaultDirName={localappdata}\Programs\Ilhota
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputDir=..\saida
OutputBaseFilename=Ilhota-Instalador
SetupIconFile=..\interface\icone.ico
UninstallDisplayIcon={app}\Ilhota.exe
UninstallDisplayName=Ilhota
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=no
RestartApplications=no

[Languages]
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[InstallDelete]
; sobras do Assistente (até a 0.29)
Type: files; Name: "{app}\IlhotaInteracoes.*"

[Files]
Source: "{#Origem}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\Ilhota"; Filename: "{app}\Ilhota.exe"
Name: "{userprograms}\Arquivos da Ilhota"; Filename: "{app}\Ilhota.exe"; Parameters: "--pasta inicio"; IconFilename: "{app}\interface\explorador.ico"; AppUserModelID: "Ilhota.Arquivos"
Name: "{userprograms}\Devolver a barra do Windows"; Filename: "{app}\Ilhota.exe"; Parameters: "--fechar"; IconFilename: "{sys}\shell32.dll"; IconIndex: 39

[Registry]
; Abre com o Windows
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Ilhota"; ValueData: """{app}\Ilhota.exe"" --logon"; Flags: uninsdeletevalue
; O que a Ilhota guarda no registro (o --fechar da desinstalação usa antes de sair)
Root: HKCU; Subkey: "Software\Ilhota"; Flags: uninsdeletekey dontcreatekey

[Run]
; Abre a Ilhota no fim (também nas atualizações silenciosas)
Filename: "{app}\Ilhota.exe"; Flags: nowait

[UninstallRun]
; Antes de apagar qualquer coisa: fecha a Ilhota e devolve a barra do Windows
Filename: "{app}\Ilhota.exe"; Parameters: "--fechar"; Flags: waituntilterminated runhidden; RunOnceId: "FecharIlhota"
; Tira a tarefa de início rápido (criada pela própria Ilhota)
Filename: "schtasks.exe"; Parameters: "/delete /f /tn ""Ilhota (início rápido)"""; Flags: waituntilterminated runhidden; RunOnceId: "TirarInicioRapido"

[UninstallDelete]
Type: filesandordirs; Name: "{app}"
Type: filesandordirs; Name: "{userappdata}\Ilhota"
Type: filesandordirs; Name: "{localappdata}\Ilhota"

[Code]
// Antes de instalar por cima: fecha a Ilhota aberta (e o Guardião) e devolve a barra.
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Codigo: Integer;
  Exe: String;
begin
  Result := '';
  Exe := ExpandConstant('{app}\Ilhota.exe');
  if FileExists(Exe) then
    Exec(Exe, '--fechar', '', SW_HIDE, ewWaitUntilTerminated, Codigo);
  // Até a 0.29, um ajudante do Assistente podia ficar aberto e prender os arquivos: a instalação silenciosa
  // desistiria no meio, com a Ilhota já fechada.
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/f /im IlhotaInteracoes.exe', '', SW_HIDE, ewWaitUntilTerminated, Codigo);
  Sleep(500);
end;

// O ajudante (se a pessoa ligou) mora em Arquivos de Programas: tirar pede a autorização do Windows, uma vez.
procedure CurUninstallStepChanged(Passo: TUninstallStep);
var
  Codigo: Integer;
begin
  if (Passo = usUninstall) and FileExists(ExpandConstant('{commonpf64}\Ilhota\IlhotaAjudante.exe')) then
    ShellExec('runas', ExpandConstant('{app}\IlhotaAjudante.exe'), '--remover', '', SW_HIDE, ewWaitUntilTerminated, Codigo);
end;
