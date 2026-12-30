# Abre a Ilhota de verdade e usa as partes que só existem no Windows (Limpeza, dock, Alt+Tab). Só no ramo de teste.
param([string]$Ilhota, [string]$Fotos)
$ErrorActionPreference = 'Stop'; New-Item -ItemType Directory $Fotos -Force | Out-Null
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
function Foto($n) { $r = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $b = New-Object Drawing.Bitmap $r.Width, $r.Height; $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen(0, 0, 0, 0, $b.Size); $b.Save("$Fotos\real-$n.png"); $w = 900; $m = New-Object Drawing.Bitmap $b, $w, ([int]($r.Height * $w / $r.Width)); $s = New-Object IO.MemoryStream; $m.Save($s, [Drawing.Imaging.ImageFormat]::Jpeg); $t = [Convert]::ToBase64String($s.ToArray()); for ($i = 0; $i -lt $t.Length; $i += 4000) { Write-Host "[foto] $n $($t.Substring($i, [Math]::Min(4000, $t.Length - $i)))" } }
function Parte($n) { node "$PSScriptRoot\real.cjs" $n; $c = $LASTEXITCODE; Foto $n; if ($c -ne 0) { throw "FALHOU: $n" } }
function Exige($c, $t) { if ($c) { Write-Host "[teste] ok: $t" } else { throw "FALHOU: $t" } }
$un = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\AlfaTeste'; $resto = "$env:LOCALAPPDATA\Alfa Teste"; $ini = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
try {
  # um programa de mentira: o desinstalador só tira o cadastro e deixa a pasta para trás
  New-Item $un -Force | Out-Null; Set-ItemProperty $un DisplayName 'Alfa Teste 1.2.3'; Set-ItemProperty $un Publisher 'Testes'; Set-ItemProperty $un UninstallString 'cmd.exe /c reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\AlfaTeste" /f'; Set-ItemProperty $un EstimatedSize 2048 -Type DWord
  New-Item -ItemType Directory $resto -Force | Out-Null; [IO.File]::WriteAllBytes("$resto\dados.bin", (New-Object byte[] 3MB))
  $velho = "$env:LOCALAPPDATA\Temp\ilhota-velho.tmp"; [IO.File]::WriteAllBytes($velho, (New-Object byte[] 30MB)); (Get-Item $velho).CreationTime = (Get-Date).AddDays(-5); (Get-Item $velho).LastWriteTime = (Get-Date).AddDays(-5)
  $novo = "$env:LOCALAPPDATA\Temp\ilhota-novo.tmp"; [IO.File]::WriteAllBytes($novo, (New-Object byte[] 1MB))
  New-Item $ini -Force | Out-Null; Set-ItemProperty $ini 'AppDeTeste' "$env:WINDIR\notepad.exe"
  # 0.31: PC sem ajustes: abre a configuração inicial, a barra do Windows fica até a pessoa escolher outro perfil e volta ao fechar
  Add-Type -Namespace T -Name B -MemberDefinition '[DllImport("user32.dll")] public static extern IntPtr FindWindow(string c, string n); [DllImport("user32.dll")] public static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string n); [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);'
  function Barra { $h = [IntPtr]::Zero; while (($h = [T.B]::FindWindowEx([IntPtr]::Zero, $h, 'Shell_TrayWnd', [NullString]::Value)) -ne [IntPtr]::Zero) { if ((Get-CimInstance Win32_Process -Filter "Name='explorer.exe'") -and [T.B]::FindWindowEx($h, [IntPtr]::Zero, 'Start', [NullString]::Value) -ne [IntPtr]::Zero) { return [T.B]::IsWindowVisible($h) } }; return $null }
  Remove-Item "$env:APPDATA\Ilhota\config.json*" -ErrorAction SilentlyContinue; $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = '--remote-debugging-port=9334'; Start-Process $Ilhota
  Parte 'primeira'; $px = New-Object Drawing.Bitmap 1, 1; [Drawing.Graphics]::FromImage($px).CopyFromScreen(92, 152, 0, 0, $px.Size); $q = $px.GetPixel(0, 0); Write-Host "miniatura do perfil: $q"; Exige ($q.B -gt 150) 'as miniaturas dos perfis aparecem'
  Exige ((Barra) -ne $false) 'na primeira abertura a barra do Windows continua'
  Parte 'primeirailha'; Exige ((Barra) -ne $true) 'no perfil Só a ilha a barra some'
  Parte 'primeiratema'; Parte 'primeirafim'; $c = Get-Content "$env:APPDATA\Ilhota\config.json" -Raw | ConvertFrom-Json; Exige ($c.abertura -eq 'feita' -and $c.visual -eq 'oceano' -and $c.barraWin -eq 'manter' -and $c.altTab -eq $false) 'as escolhas foram salvas'
  (Start-Process $Ilhota '--fechar' -PassThru).WaitForExit(20000) | Out-Null; Start-Sleep 3; Exige ((Barra) -ne $false) 'ao fechar, a barra do Windows está lá'
  [IO.File]::WriteAllText("$env:APPDATA\Ilhota\config.json", '{"aba":"inicio"}'); Start-Process $Ilhota
  Parte 'notas'; Parte 'notasfim'
  Parte 'limpeza'; Exige (-not (Test-Path $velho)) 'o temporário velho saiu'; Exige (Test-Path $novo) 'o temporário novo ficou'
  $vw = "$env:WINDIR\Temp\ilhota-velho.tmp"; [IO.File]::WriteAllBytes($vw, (New-Object byte[] 30MB)); (Get-Item $vw).CreationTime = (Get-Date).AddDays(-5); (Get-Item $vw).LastWriteTime = (Get-Date).AddDays(-5)
  Parte 'ajudante'; Exige (-not (Test-Path $vw)) 'o temporário do Windows saiu'; Parte 'memoria'; Parte 'ajudantefim'; Exige (-not (Test-Path "$env:ProgramFiles\Ilhota")) 'desligar tira o ajudante'
  Parte 'programas'; Exige (-not (Test-Path $resto)) 'o resto saiu da pasta'
  $lx = (New-Object -ComObject Shell.Application).NameSpace(10).Items() | Where-Object Name -match 'Alfa Teste'; Exige $lx 'e está na Lixeira'
  Parte 'windows'
  # Alt+Tab com o teclado do Windows
  Add-Type -Namespace T -Name K -MemberDefinition '[DllImport("user32.dll")] public static extern void keybd_event(byte v, byte s, uint f, UIntPtr e); [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c); [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);'
  function Tecla($v, $sobe) { [T.K]::keybd_event($v, 0, $(if ($sobe) { 2 } else { 0 }), [UIntPtr]::Zero); Start-Sleep -Milliseconds 60 }
  function Frente { $s = New-Object Text.StringBuilder 200; [T.K]::GetWindowText([T.K]::GetForegroundWindow(), $s, 200) | Out-Null; $s.ToString() }
  [IO.File]::WriteAllText("$env:TEMP\jan.cs", 'class J { [System.STAThread] static void Main(string[] a) { var f = new System.Windows.Forms.Form { Text = a[0], Width = 500, Height = 320, BackColor = System.Drawing.Color.FromName(a[1]) }; var t = new System.Windows.Forms.TextBox { Left = 20, Top = 20, Width = 200 }; t.TextChanged += (s, e) => { if (t.Text != "") f.Text = "colado: " + t.Text; }; f.Controls.Add(t); System.Windows.Forms.Application.Run(f); } }')
  & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$env:TEMP\jan.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$env:TEMP\jan.cs"
  Start-Process "$env:TEMP\jan.exe" '"Janela Um" SteelBlue'; Start-Sleep 3; Start-Process "$env:TEMP\jan.exe" '"Janela Dois" Tomato'; Start-Sleep 3
  $sh = New-Object -ComObject WScript.Shell; foreach ($n in 'Janela Um', 'Janela Dois') { for ($i = 0; $i -lt 5 -and (Frente) -ne $n; $i++) { $sh.AppActivate($n) | Out-Null; Start-Sleep 1 }; Write-Host "na frente: $(Frente)" }
  Tecla 0x12; Tecla 9; Tecla 9 1; Tecla 0x12 1; Start-Sleep 1; Exige ((Frente) -eq 'Janela Um') "toque rápido troca para a de antes ($(Frente))"
  Tecla 0x12; Tecla 9; Tecla 9 1; Tecla 0x12 1; Start-Sleep 1; Exige ((Frente) -eq 'Janela Dois') "e volta ($(Frente))"
  Tecla 0x12; Tecla 9; Tecla 9 1; Start-Sleep 1; node "$PSScriptRoot/real.cjs" troca; $c = $LASTEXITCODE; Foto 'troca'; Tecla 0x1B; Tecla 0x1B 1; Tecla 0x12 1; Start-Sleep 1; if ($c -ne 0) { throw 'FALHOU: troca' }
  Exige ((Frente) -eq 'Janela Dois') "Esc desiste ($(Frente))"; Parte 'trocafim'
  # minimizada: aparece a última imagem; e os apps do Windows continuam com o nome e o ícone deles
  function TrocaMin($parte) { Tecla 0x12; Tecla 9; Tecla 9 1; Start-Sleep 1; node "$PSScriptRoot/real.cjs" $parte; $c = $LASTEXITCODE; Foto $parte; Tecla 0x1B; Tecla 0x1B 1; Tecla 0x12 1; Start-Sleep 1; if ($c -ne 0) { throw "FALHOU: $parte" } }
  $um = (Get-Process jan | Where-Object MainWindowTitle -eq 'Janela Um').MainWindowHandle; [T.K]::ShowWindow($um, 6) | Out-Null; Start-Sleep 1; TrocaMin 'trocamin'; [T.K]::ShowWindow($um, 4) | Out-Null
  Start-Process 'ms-settings:about'; Start-Sleep 8; $f = Frente; Write-Host "na frente: $f"
  if ($f -match 'Settings') { [T.K]::ShowWindow([T.K]::GetForegroundWindow(), 6) | Out-Null; Start-Sleep 4; $sh.AppActivate('Janela Dois') | Out-Null; Start-Sleep 1; TrocaMin 'trocaconfig' } else { Write-Host '[teste] pulou: as Configurações não abriram aqui' }
  Get-Process SystemSettings -ErrorAction SilentlyContinue | Stop-Process -Force; $sh.AppActivate('Janela Dois') | Out-Null; Start-Sleep 1
  Parte 'dock'; Exige ((node "$PSScriptRoot/area.cjs") -eq 'ok') 'o Windows guardou o espaço da dock'
  Parte 'esconde'
  Parte 'dockfim'; Parte 'itens'
  . "$PSScriptRoot/trocas.ps1"
} finally {
  Foto 'fim'; Get-ChildItem "$env:APPDATA\Ilhota" -Filter log.txt -ErrorAction SilentlyContinue | ForEach-Object { Get-Content $_.FullName -Tail 60 }
  Get-Process jan -ErrorAction SilentlyContinue | Stop-Process -Force; (Start-Process $Ilhota '--fechar' -PassThru).WaitForExit(20000) | Out-Null; $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = $null
  Remove-Item "$env:APPDATA\Ilhota\config.json*" -ErrorAction SilentlyContinue
}
