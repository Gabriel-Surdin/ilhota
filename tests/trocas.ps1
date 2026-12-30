# Chamado de dentro do real.ps1 (usa as funções de lá), com a Ilhota aberta e as duas janelas de teste.
Add-Type -Namespace T -Name M -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y); [DllImport("user32.dll")] public static extern void mouse_event(uint f,int x,int y,uint d,UIntPtr e); [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, int[] r); [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int c); [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d); [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);'
function Botao($n) { [T.M]::mouse_event($n, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 120 }
function Vai($x, $y, $de) { for ($i = 1; $i -le 12; $i++) { [T.M]::SetCursorPos([int]($de[0] + ($x - $de[0]) * $i / 12), [int]($de[1] + ($y - $de[1]) * $i / 12)) | Out-Null; Start-Sleep -Milliseconds 35 } }
function Clica($p) { for ($v = 0; $v -lt 3; $v++) { Clica1 $p; $p.Refresh(); if ((Frente) -eq $p.MainWindowTitle) { return }; Start-Sleep 1 } }
# outra janela da máquina de teste pode estar por cima: sobe a nossa antes de clicar
Add-Type -Namespace T -Name Z -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr d, int x, int y, int w, int a, uint f);'
function Clica1($p) { foreach ($z in -1, -2) { [T.Z]::SetWindowPos($p.MainWindowHandle, [IntPtr]$z, 0, 0, 0, 0, 0x13) | Out-Null }; $r = Ret $p.MainWindowHandle; [T.M]::SetCursorPos($r[0] + 180, $r[1] + 14) | Out-Null; Start-Sleep -Milliseconds 150; Botao 2; Botao 4; Start-Sleep 1; Write-Host "cliquei em $($p.MainWindowTitle), na frente: $(Frente)" }
function Ret($h) { $r = New-Object 'int[]' 4; [T.M]::GetWindowRect($h, $r) | Out-Null; $r }
function Troca($n) { node "$PSScriptRoot/trocas.cjs" $n $args[0]; $c = $LASTEXITCODE; Foto $n; if ($c -ne 0) { throw "FALHOU: $n" } }
function Combina { foreach ($v in $args) { Tecla $v }; [array]::Reverse($args); foreach ($v in $args) { Tecla $v 1 } }
$tela = [Windows.Forms.Screen]::PrimaryScreen; $um = Get-Process jan | Where-Object MainWindowTitle -eq 'Janela Um'; $dois = Get-Process jan | Where-Object MainWindowTitle -eq 'Janela Dois'
# lugares fixos: uma não pode nascer embaixo da outra
Add-Type -Namespace T -Name L -MemberDefinition '[DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int a, bool r);'
[T.L]::MoveWindow($um.MainWindowHandle, 40, 90, 500, 320, $true) | Out-Null; [T.L]::MoveWindow($dois.MainWindowHandle, 480, 330, 500, 320, $true) | Out-Null; Start-Sleep 1

[T.M]::SystemParametersInfo(0x25, 1, [IntPtr]::Zero, 2) | Out-Null # arrastar mostrando a janela, como em todo PC comum
Clica $dois
# print: teclado e mouse do Windows
Combina 0x5B 0x10 0x53; Start-Sleep 2; Troca 'print'; [T.M]::SetCursorPos(200, 200) | Out-Null; Botao 2; Vai 620 480 @(200, 200); Botao 4; Start-Sleep 1; Troca 'printsel'
$p = Get-ChildItem "$([Environment]::GetFolderPath('MyPictures'))\Capturas da Ilhota" -Filter *.png -ErrorAction SilentlyContinue | Select-Object -First 1; Exige $p 'o print foi salvo'; $i = [Drawing.Image]::FromFile($p.FullName); Exige ([Math]::Abs($i.Width - 420) -lt 6 -and [Math]::Abs($i.Height - 280) -lt 6) "do tamanho escolhido ($($i.Width)x$($i.Height))"; $i.Dispose(); Exige ([Windows.Forms.Clipboard]::ContainsImage()) 'e copiado'

# copiados: Win+V cola na janela em que a pessoa estava
Clica $um; Set-Clipboard 'ilhota colou'; Start-Sleep 3; Combina 0x5B 0x56; Start-Sleep 2; Troca 'colar'; Combina 0x0D; Start-Sleep 2; Exige ((Frente) -eq 'colado: ilhota colou') "colou onde estava ($(Frente))"
function ClicaMenu($nome) { Troca 'menuacha' $nome; $z = (Get-Content "$env:TEMP\zona.txt").Split(' '); [T.M]::SetCursorPos([int]$z[0], [int]$z[1]) | Out-Null; Start-Sleep -Milliseconds 300; Botao 2; Botao 4; Start-Sleep 2 } # clique de verdade: o Windows só entrega o teclado a quem recebeu um
# menu da tecla Windows: conta, apps, tradução, e Copiados e Captura abertos por ele
Clica $um; Set-Clipboard ' pelo menu'; Start-Sleep 3; Troca 'menu'; Troca 'menutraduz'; Troca 'menuconta'; ClicaMenu 'Copiados'; Troca 'menucopiados'; Combina 0x0D; Start-Sleep 2; Exige ((Frente) -like '*pelo menu*') "Copiados pelo menu cola onde estava ($(Frente))"
ClicaMenu 'Capturar'; Troca 'menucaptura'; Combina 0x1B; Start-Sleep 1; Troca 'menufim'

# encaixe: arrasta a janela pela barra de título até a ilha
[T.M]::ShowWindow($um.MainWindowHandle, 6) | Out-Null; Start-Sleep 1; [T.M]::ShowWindow($dois.MainWindowHandle, 9) | Out-Null; Clica $dois; $r = Ret $dois.MainWindowHandle; $x = $r[0] + 200; $y = $r[1] + 14; $c = $tela.Bounds.Width / 2
[T.M]::SetCursorPos($x, $y) | Out-Null; Start-Sleep -Milliseconds 200; Botao 2; Vai $c 40 @($x, $y); Start-Sleep 1; Troca 'encaixe'; $z = (Get-Content "$env:TEMP\zona.txt").Split(' '); Vai ([int]$z[0]) ([int]$z[1]) @($c, 40); Start-Sleep -Milliseconds 500; Troca 'encaixemarca'; Botao 4; Start-Sleep 1
$r = Ret $dois.MainWindowHandle; $a = $tela.WorkingArea; Write-Host "encaixou em $r, área $a"; Exige ([Math]::Abs($r[0] - ($a.Left + $a.Width / 2)) -lt 16 -and [Math]::Abs($r[2] - $a.Right) -lt 16 -and [Math]::Abs($r[3] - $a.Bottom) -lt 16) 'ficou na metade da direita'; Foto 'encaixou'
# sobrou a metade da esquerda: a Ilhota sugere outra janela e põe a escolhida ali
Start-Sleep 1; Troca 'completar'; Start-Sleep 2; $u = Ret $um.MainWindowHandle; $r = Ret $dois.MainWindowHandle; Exige ([Math]::Abs($u[0] - $a.Left) -lt 16 -and [Math]::Abs($u[2] - ($a.Left + $a.Width / 2)) -lt 16) "a escolhida ficou na esquerda ($u)"
# esticar uma leva a beirada da outra junto
$x = $r[0] + 5; $y = $r[1] + 300; [T.M]::SetCursorPos($x, $y) | Out-Null; Start-Sleep -Milliseconds 300; Botao 2; Vai ($x - 120) $y @($x, $y); Start-Sleep -Milliseconds 500; Botao 4; Start-Sleep 1; $u2 = Ret $um.MainWindowHandle; $r2 = Ret $dois.MainWindowHandle; Foto 'esticou'
Write-Host "esticou: $r -> $r2, vizinha $u -> $u2"; Exige ([Math]::Abs(($r[0] - $r2[0]) - 120) -lt 20 -and [Math]::Abs(($u[2] - $u2[2]) - 120) -lt 24) 'a vizinha acompanha'
Clica $dois; for ($i = 0; $i -lt 2; $i++) { Combina 0x5B 0x5A; Start-Sleep 2; Troca 'encaixetecla'; Combina 0x0D; Start-Sleep 2; $r = Ret $dois.MainWindowHandle; if ([Math]::Abs($r[0] - $a.Left) -lt 16) { break } };  Exige ([Math]::Abs($r[0] - $a.Left) -lt 16 -and [Math]::Abs($r[2] - ($a.Left + $a.Width / 2)) -lt 16) "pelo teclado foi para a esquerda ($r)"; Start-Sleep 1; Combina 0x1B; Start-Sleep 1; Troca 'vazio'

# encostar no alto da tela maximiza
$um.Refresh(); [T.M]::ShowWindow($dois.MainWindowHandle, 9) | Out-Null; Clica $dois; $r = Ret $dois.MainWindowHandle; $x = $r[0] + 200; $y = $r[1] + 14; [T.M]::SetCursorPos($x, $y) | Out-Null; Start-Sleep -Milliseconds 200; Botao 2; Vai $c 40 @($x, $y); Start-Sleep -Milliseconds 700; Vai $c 0 @($c, 40); Start-Sleep -Milliseconds 500; Write-Host "mouse no alto: $([Windows.Forms.Cursor]::Position)"; Foto 'alto'; Botao 4; Start-Sleep 1
$r = Ret $dois.MainWindowHandle; Exige ($r[0] -le $a.Left -and $r[2] -ge $a.Right -and $r[3] -ge $a.Bottom) "no alto da tela, maximizou ($r)"; [T.M]::ShowWindow($dois.MainWindowHandle, 9) | Out-Null; Start-Sleep 1; $r = Ret $dois.MainWindowHandle; Exige ($r[1] -ge $a.Top) "e volta com o título à vista ($r)"
# lados e cantos da tela: o encaixe é o da Ilhota, não o do Windows
Add-Type -Namespace T -Name S -MemberDefinition '[DllImport("user32.dll")] public static extern bool SystemParametersInfoW(uint a, uint n, out int v, uint f);'
$dk = 9; [T.S]::SystemParametersInfoW(0x90, 0, [ref]$dk, 0) | Out-Null; Exige ($dk -eq 0) 'o encaixe do Windows nas beiras está desligado'
function Leva($p, $x2, $y2, $foto) { [T.M]::ShowWindow($p.MainWindowHandle, 9) | Out-Null; [T.L]::MoveWindow($p.MainWindowHandle, 300, 250, 420, 300, $true) | Out-Null; Start-Sleep 1; Clica $p; [T.M]::SetCursorPos(480, 264) | Out-Null; Start-Sleep -Milliseconds 200; Botao 2; Vai $x2 $y2 @(480, 264); Start-Sleep -Milliseconds 700; Foto $foto; Botao 4; Start-Sleep 2 }
$m = $a.Left + $a.Width / 2; Leva $dois 0 400 'lado'; $r = Ret $dois.MainWindowHandle; Exige ([Math]::Abs($r[0] + 7 - $a.Left - 8) -le 3 -and [Math]::Abs($r[2] - 7 - $m + 4) -le 4 -and [Math]::Abs($r[3] - 7 - $a.Bottom + 8) -le 3) "lado esquerdo: metade, com a folga da Ilhota ($r)"
Foto 'ladofim'; Troca 'completar'; Start-Sleep 2; $u = Ret $um.MainWindowHandle; Exige ([Math]::Abs($u[0] + 7 - $m - 4) -le 4 -and [Math]::Abs($u[2] - 7 - $a.Right + 8) -le 3) "e a sugestão completa a direita ($u)"
Leva $dois ($tela.Bounds.Right - 1) ($tela.Bounds.Bottom - 20) 'canto'; $r = Ret $dois.MainWindowHandle; Exige ($r[0] -gt $m - 20 -and $r[1] -gt $a.Top + $a.Height / 2 - 20) "canto de baixo: um quarto ($r)"; Combina 0x1B; Start-Sleep 1
Leva $dois 60 0 'altolado'; $r = Ret $dois.MainWindowHandle; Exige ($r[0] -le $a.Left -and $r[2] -ge $a.Right) "alto da tela, longe da ilha: inteira ($r)"; [T.M]::ShowWindow($dois.MainWindowHandle, 9) | Out-Null; Start-Sleep 1

# um programa que não encolhe até a metade: fica dentro da tela e a outra cede
[IO.File]::WriteAllText("$env:TEMP\larga.cs", 'class J { [System.STAThread] static void Main() { System.Windows.Forms.Application.Run(new System.Windows.Forms.Form { Text = "Janela Larga", BackColor = System.Drawing.Color.SeaGreen, StartPosition = System.Windows.Forms.FormStartPosition.Manual, Location = new System.Drawing.Point(100, 120), Size = new System.Drawing.Size(640, 400), MinimumSize = new System.Drawing.Size(640, 300) }); } }')
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$env:TEMP\larga.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$env:TEMP\larga.cs"; $lg = Start-Process "$env:TEMP\larga.exe" -PassThru; Start-Sleep 3; $lg.Refresh(); Clica $lg
Combina 0x5B 0x5A; Start-Sleep 2; Combina 0x0D; Start-Sleep 3; Foto 'larga'; $r = Ret $lg.MainWindowHandle; $u = Ret $um.MainWindowHandle; Write-Host "larga $r, outra $u"
Exige ($r[2] -le $a.Right + 10 -and $r[0] -ge $a.Left - 10 -and $r[2] - $r[0] -ge 638) 'a larga ficou dentro da tela'; Exige ($u[2] -le $a.Right + 10 -and $u[0] -ge $r[2] - 22) 'e a outra cedeu, sem passar por cima'; $lg.Kill(); Start-Sleep 1

# filme em tela cheia: a ilha some, mas volume, captura, copiados e menu aparecem por cima e somem de novo
[IO.File]::WriteAllText("$env:TEMP\filme.cs", 'class J { [System.STAThread] static void Main() { System.Windows.Forms.Application.Run(new System.Windows.Forms.Form { Text = "Filme", BackColor = System.Drawing.Color.Indigo, FormBorderStyle = System.Windows.Forms.FormBorderStyle.None, StartPosition = System.Windows.Forms.FormStartPosition.Manual, Bounds = System.Windows.Forms.Screen.PrimaryScreen.Bounds }); } }')
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$env:TEMP\filme.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$env:TEMP\filme.cs"; $fi = Start-Process "$env:TEMP\filme.exe" -PassThru; Start-Sleep 5; $fi.Refresh()
function Roxa($n) { $b = New-Object Drawing.Bitmap 400, 60; $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen([int]($tela.Bounds.Width / 2 - 200), 0, 0, 0, $b.Size); $s = $true; for ($x = 0; $x -lt 400; $x += 10) { for ($y = 2; $y -lt 60; $y += 6) { $c = $b.GetPixel($x, $y); if ([Math]::Abs($c.R - 75) + $c.G + [Math]::Abs($c.B - 130) -gt 24) { $s = $false } } }; $g.Dispose(); $b.Dispose(); Write-Host "${n}: so o filme = $s"; $s }
Exige (Roxa 'comeco') 'com o filme a ilha some'; [T.M]::SetCursorPos(300, 500) | Out-Null
Combina 0x10 0xAF; Start-Sleep -Milliseconds 900; Foto 'cheiaaviso'; Exige (-not (Roxa 'aviso')) 'o aviso de volume e brilho aparece por cima do filme'; Exige ((Frente) -eq 'Filme') "o volume nao tira o foco do filme ($(Frente))"; Start-Sleep 4; Exige (Roxa 'volume') 'o aviso de volume some sozinho'
Combina 0x5B 0x10 0x53; Start-Sleep 2; Troca 'print'; [T.M]::SetCursorPos(200, 200) | Out-Null; Botao 2; Vai 500 400 @(200, 200); Botao 4; Start-Sleep 1; Combina 0x0D; Start-Sleep 1; Foto 'cheiaprint'; Start-Sleep 5; Exige (Roxa 'captura') 'depois da captura so fica o filme'; Exige ((Frente) -eq 'Filme') "e o filme volta para a frente ($(Frente))"
Combina 0x5B 0x56; Start-Sleep 2; Troca 'colar'; Combina 0x1B; Start-Sleep 3; Exige (Roxa 'copiados') 'depois dos copiados so fica o filme'
Add-Type -Namespace T -Name W -MemberDefinition '[DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s); [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);'
[T.W]::PostMessage([IntPtr]0xffff, [T.W]::RegisterWindowMessage('Ilhota.AbrirBusca'), [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null; Start-Sleep 2; Foto 'cheiamenu'; Exige (-not (Roxa 'menu aberto')) 'a tecla Windows abre o menu por cima do filme'; Troca 'cheiamenu'; Combina 0x1B; Start-Sleep 3; Exige (Roxa 'menu') 'depois do menu so fica o filme'; $fi.Kill(); Start-Sleep 3; Troca 'cheiafim'

# explorador com arquivos de verdade
Combina 0x5B 0x45; Troca 'explorador' $p.FullName; $m = (Get-Content "$env:TEMP\arrasto.txt").Split(' ') | ForEach-Object { [int]$_ }
for ($i = 0; $i -lt 2 -and (Test-Path "$env:LOCALAPPDATA\Temp\ilhota-exp\chegou.txt"); $i++) { [T.M]::SetCursorPos($m[0], $m[1]) | Out-Null; Start-Sleep -Milliseconds 400; Botao 2; Vai ($m[0] + 24) ($m[1] - 10) @($m[0], $m[1]); Start-Sleep -Milliseconds 700; Vai $m[2] $m[3] @(($m[0] + 24), ($m[1] - 10)); Start-Sleep -Milliseconds 700; Botao 4; Start-Sleep 3 }; Troca 'arrastou'
function Porta($q) { try { $r = Invoke-WebRequest 'http://127.0.0.1:9334/json' -TimeoutSec 5 -UseBasicParsing; Write-Host "na frente: porta $q ok $($r.Content.Length)" } catch { Write-Host "na frente: porta $q falhou: $($_.Exception.Message)" }; Write-Host "na frente: navegadores $((Get-Process msedgewebview2 -ErrorAction SilentlyContinue | Measure-Object).Count)" }
Troca 'ligapastas'; Porta 'antes'; Exige ((Get-ItemProperty 'HKCU:\Software\Classes\Directory\shell').'(default)' -eq 'ilhota') 'registrou para abrir pastas'; Start-Process "$env:LOCALAPPDATA\Temp\ilhota-exp\Destino"; Start-Sleep 1; Porta 'logo depois'; Start-Sleep 3; Porta 'depois'; Get-Process Ilhota | ForEach-Object { Write-Host "na frente: Ilhota $($_.Id) responde: $($_.Responding), $(Frente)" }; Troca 'abriupasta'
# (duas vezes: na primeira abertura depois de ligar, nem o próprio Windows marca o arquivo)
# "Mostrar na pasta" de outro programa abre o Explorador direto: a janela dele dá lugar à nossa, com o arquivo marcado
Troca 'ligajanelas'; Exige (-not (Test-Path 'HKCU:\Software\Classes\Directory\shell\ilhota')) 'trocando a janela, o registro não é usado'
function Do-Windows { $n = 0; $h = [IntPtr]::Zero; while (($h = [T.M]::FindWindowEx([IntPtr]::Zero, $h, 'CabinetWClass', [NullString]::Value)) -ne [IntPtr]::Zero) { if ([T.M]::IsWindowVisible($h)) { $n++ } }; $n }
[IO.File]::WriteAllText("$env:LOCALAPPDATA\Temp\ilhota-exp\Cheia\marcado.txt", 'x'); Start-Process explorer.exe "/select,`"$env:LOCALAPPDATA\Temp\ilhota-exp\Cheia\marcado.txt`""; Start-Sleep 7; Start-Process explorer.exe "/select,`"$env:LOCALAPPDATA\Temp\ilhota-exp\Cheia\marcado.txt`""; Start-Sleep 5; Troca 'mostrounapasta'; Exige ((Do-Windows) -eq 0) 'a janela do Windows fechou'
Start-Process explorer.exe 'shell:::{26EE0668-A00A-44D7-9371-BEB064C98683}'; Start-Sleep 7; Foto 'especial'; Exige ((Do-Windows) -eq 1) 'o Painel de Controle continua no do Windows'; (New-Object -ComObject Shell.Application).Windows() | ForEach-Object { $_.Quit() }; Start-Sleep 1

function Vendo { $pm = [T.M]::FindWindowEx([IntPtr]::Zero, [IntPtr]::Zero, 'Progman', [NullString]::Value); $v = [T.M]::FindWindowEx($pm, [IntPtr]::Zero, 'SHELLDLL_DefView', [NullString]::Value); $w = [IntPtr]::Zero; while ($v -eq [IntPtr]::Zero) { $w = [T.M]::FindWindowEx([IntPtr]::Zero, $w, 'WorkerW', [NullString]::Value); if ($w -eq [IntPtr]::Zero) { break }; $v = [T.M]::FindWindowEx($w, [IntPtr]::Zero, 'SHELLDLL_DefView', [NullString]::Value) }; $l = [T.M]::FindWindowEx($v, [IntPtr]::Zero, 'SysListView32', [NullString]::Value); ($l -ne [IntPtr]::Zero) -and [T.M]::IsWindowVisible($l) } # o Windows refaz a lista ao mostrar: procurar sempre a atual
# área de trabalho
$sh2 = New-Object -ComObject Shell.Application; $sh2.MinimizeAll(); Start-Sleep 2; Exige (Vendo) 'os ícones do Windows estão à vista'; Troca 'mesa'; Exige (-not (Test-Path 'HKCU:\Software\Classes\Directory\shell\ilhota')) 'desligar tira o registro das pastas'
Exige (-not (Vendo)) 'os ícones do Windows sumiram'; Troca 'mesafim'; Exige (Vendo) 'e voltaram'; $sh2.UndoMinimizeAll(); Start-Sleep 1
