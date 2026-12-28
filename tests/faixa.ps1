# Windows mais novo (o desfoque só existe a partir do 11): instala a Ilhota e confere a faixa borrada com app maximizado.
param([string]$Instalador, [string]$Fotos)
$ErrorActionPreference = 'Stop'; New-Item -ItemType Directory $Fotos -Force | Out-Null; Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace F -Name M -MemberDefinition '[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint p, string v, uint f); [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c); [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y); [DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, UIntPtr e);'
function Exige($c, $t) { if ($c) { Write-Host "[teste] ok: $t" } else { throw "FALHOU: $t" } }
$b = [Windows.Forms.Screen]::PrimaryScreen.Bounds
function Foto($n) { $m = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($m); $g.CopyFromScreen(0, 0, 0, 0, $m.Size); $m.Save("$Fotos\faixa-$n.png"); $s = New-Object IO.MemoryStream; $j = New-Object Drawing.Bitmap $m, 900, ([int]($b.Height * 900 / $b.Width)); $j.Save($s, [Drawing.Imaging.ImageFormat]::Jpeg); $x = [Convert]::ToBase64String($s.ToArray()); for ($i = 0; $i -lt $x.Length; $i += 4000) { Write-Host "[foto] faixa-$n $($x.Substring($i, [Math]::Min(4000, $x.Length - $i)))" }; $m }
# o quanto o papel de parede listrado muda de um ponto para o outro: nítido = muito, borrado = quase nada
function Listras($m, $y) { $l = 20..140 | ForEach-Object { $m.GetPixel($_, $y).R }; ($l | Measure-Object -Maximum).Maximum - ($l | Measure-Object -Minimum).Minimum }
$w = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($w); $g.Clear([Drawing.Color]::SteelBlue); for ($x = 0; $x -lt $b.Width; $x += 16) { $g.FillRectangle([Drawing.Brushes]::White, $x, 0, 8, $b.Height) }; $w.Save("$env:TEMP\listras.bmp", [Drawing.Imaging.ImageFormat]::Bmp)
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' EnableTransparency 1 -Type DWord
[F.M]::SystemParametersInfo(20, 0, "$env:TEMP\listras.bmp", 3) | Out-Null
$app = "$env:LOCALAPPDATA\Programs\Ilhota\Ilhota.exe"; (Start-Process $Instalador '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -PassThru).WaitForExit(120000) | Out-Null; Exige (Test-Path $app) 'instalou'
try {
  # os ajustes vão no arquivo: a WebView daqui não aceita a porta de teste
  Start-Sleep 12; (Start-Process $app '--fechar' -PassThru).WaitForExit(20000) | Out-Null; Start-Sleep 3
  [IO.File]::WriteAllText("$env:APPDATA\Ilhota\config.json", '{"formato":"ilha","modoIlha":"reservar","dock":{"on":true,"modo":"reservar","alt":48},"faixaOn":true,"faixaBlur":70}'); Start-Process $app; Start-Sleep 15
  $sh = New-Object -ComObject Shell.Application; $sh.MinimizeAll(); Start-Sleep 3; $m = Foto 'sem'; $s1 = Listras $m 25; $s2 = Listras $m ($b.Height - 20)
  [IO.File]::WriteAllText("$env:TEMP\jan.cs", 'class J { [System.STAThread] static void Main() { System.Windows.Forms.Application.Run(new System.Windows.Forms.Form { Text = "Janela", BackColor = System.Drawing.Color.Tomato, WindowState = System.Windows.Forms.FormWindowState.Maximized }); } }')
  & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$env:TEMP\jan.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$env:TEMP\jan.cs"; $p = Start-Process "$env:TEMP\jan.exe" -PassThru; Start-Sleep 4
  $m = Foto 'com'; $c1 = Listras $m 25; $c2 = Listras $m ($b.Height - 20); Write-Host "listras em cima $s1 -> $c1, embaixo $s2 -> $c2"
  $c = $m.GetPixel(60, 25); $c0 = $m.GetPixel(60, $b.Height - 20); $log = Get-Content "$env:APPDATA\Ilhota\log.txt" -Raw; Write-Host "cores $c $c0"
  Exige ($s1 -gt 60 -and $s2 -gt 60) 'sem app maximizado o papel de parede fica nítido'
  Exige ($c.R + $c.G + $c.B -gt 30 -and $c0.R + $c0.G + $c0.B -gt 30) 'a faixa nunca fica preta'
  # sem placa de vídeo não existe desfoque: aí a Ilhota tem que perceber e deixar nítido
  if ($log -match 'entregou preto') { Exige ($c1 -gt 60 -and $c2 -gt 60) 'sem desfoque aqui: percebeu e deixou nítido' } else { Exige ($c1 -lt $s1 / 3 -and $c2 -lt $s2 / 3) 'com app maximizado as duas faixas ficam borradas' }
  $x = [int]($b.Width / 2); $y = $b.Height - 1; $baixo = 0; while ($m.GetPixel($x, $y).R + $m.GetPixel($x, $y).G + $m.GetPixel($x, $y).B -gt 60) { $y--; $baixo++ }; $topo = $b.Height - 49 - $baixo; $y = $topo + 4; while ($m.GetPixel($x, $y).R + $m.GetPixel($x, $y).G + $m.GetPixel($x, $y).B -le 60) { $y-- }; $cima = 0; while ($m.GetPixel($x, $y).R -lt 240) { $y--; $cima++ }
  Write-Host "folga da dock: em cima $cima, embaixo $baixo"; Exige ($cima -eq $baixo) 'a folga em cima e embaixo da dock é igual'
  if ($log -match 'entregou preto') { throw 'FALHOU: usou o desfoque do Windows' }
  # menos intensidade = ainda dá para ver as listras
  $p.Kill(); Start-Sleep 2; $m = Foto 'fim'; Exige ((Listras $m 25) -gt 60) 'fechou o app, voltou a ficar nítido'
  (Start-Process $app '--fechar' -PassThru).WaitForExit(20000) | Out-Null; Start-Sleep 3; $cfg = "$env:APPDATA\Ilhota\config.json"; [IO.File]::WriteAllText($cfg, ([IO.File]::ReadAllText($cfg) -replace '"faixaBlur":\s*70', '"faixaBlur":8')); Start-Process $app; Start-Sleep 15
  $p = Start-Process "$env:TEMP\jan.exe" -PassThru; Start-Sleep 5; $m = Foto 'fraco'; $f1 = Listras $m 25; Write-Host "intensidade 70: $c1, intensidade 8: $f1"; Exige (([IO.File]::ReadAllText("$env:APPDATA\Ilhota\log.txt")) -notmatch 'papel de parede animado') 'o papel de parede foi reconhecido'; Exige ($f1 -gt $c1 + 25 -and $f1 -lt $s1 - 15) 'a intensidade muda o borrado'
  # Win+D: as peças da área de trabalho continuam à vista, sem os programas
  (Start-Process $app '--fechar' -PassThru).WaitForExit(20000) | Out-Null; Start-Sleep 3; [IO.File]::WriteAllText($cfg, ([IO.File]::ReadAllText($cfg) -replace '^\s*\{', '{"mesa":{"fundo":"sim","pecas":[{"t":"calendario","tela":"todas","g":"m"},{"t":"nota","tela":"todas","g":"m"}]},')); Start-Process $app; Start-Sleep 18
  $m = Foto 'aberto'; Exige ((Listras $m 25) -gt 60 -and (Listras $m 25) -lt $s1 - 15 -and [Math]::Abs((Listras $m 25) - (Listras $m ($b.Height - 20))) -lt 40) 'abrindo com app já maximizado, as duas faixas ficam borradas'
  function Escuro($m) { $n = 0; for ($i = 0; $i -lt $b.Width; $i += 8) { for ($j = 90; $j -lt $b.Height - 90; $j += 8) { $q = $m.GetPixel($i, $j); if ($q.R + $q.G + $q.B -lt 6) { $n++ } } }; $n }
  function WinD { [F.K]::keybd_event(0x5B, 0, 0, [UIntPtr]::Zero); [F.K]::keybd_event(0x44, 0, 0, [UIntPtr]::Zero); [F.K]::keybd_event(0x44, 0, 2, [UIntPtr]::Zero); [F.K]::keybd_event(0x5B, 0, 2, [UIntPtr]::Zero) }
  Add-Type -Namespace F -Name K -MemberDefinition '[DllImport("user32.dll")] public static extern void keybd_event(byte v, byte s, uint f, UIntPtr e);'
  $p.Refresh(); [F.M]::ShowWindow($p.MainWindowHandle, 9) | Out-Null; Start-Sleep 1; WinD; Start-Sleep 3; $m = Foto 'wind'; $n1 = Escuro $m; WinD; Start-Sleep 3; $m = Foto 'windvolta'; Write-Host "peças com Win+D: $n1 pontos"; Exige ($n1 -gt 900) 'Win+D não esconde as peças'
  # arrasta uma janela até o alto: a barra de encaixe do Windows não pode aparecer junto
  [F.M]::ShowWindow($p.MainWindowHandle, 9) | Out-Null; Start-Sleep 1; $c = $b.Width / 2; $q = Get-Process -Id $p.Id; [F.M]::ShowWindow($q.MainWindowHandle, 9) | Out-Null; Start-Sleep 2; $null = Foto 'solta'
  Add-Type -Namespace F -Name R -MemberDefinition '[StructLayout(LayoutKind.Sequential)] public struct RC { public int L, T, R, B; } [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RC r);'
  [F.M]::SystemParametersInfo(0x25, 1, $null, 3) | Out-Null # janela inteira ao arrastar, como no PC de todo mundo
  $r = New-Object F.R+RC; [F.R]::GetWindowRect($q.MainWindowHandle, [ref]$r) | Out-Null; $x = $r.L + 120; $y = $r.T + 14; [F.M]::SetCursorPos($x, $y) | Out-Null; Start-Sleep -Milliseconds 300; [F.M]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
  for ($i = 1; $i -le 30; $i++) { [F.M]::SetCursorPos($x + ($c - $x) * $i / 30, $y + (6 - $y) * $i / 30) | Out-Null; Start-Sleep -Milliseconds 25 }; for ($i = 0; $i -lt 40; $i++) { [F.M]::SetCursorPos($c + $i % 4, 6 + $i % 3) | Out-Null; Start-Sleep -Milliseconds 50 }
  $m = Foto 'arrasto'; $log = Get-Content "$env:APPDATA\Ilhota\log.txt" -Raw; Exige ($log -match 'encaixe: mostrando') 'a nossa barra de encaixe aparece'; Exige ($log -match 'escondi a barra do Windows') 'e a do Windows some'; [F.M]::SetCursorPos($c, 500) | Out-Null; Start-Sleep 1; [F.M]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero); $p.Kill()
} finally { Get-Content "$env:APPDATA\Ilhota\log.txt" -Tail 70 -ErrorAction SilentlyContinue; (Start-Process $app '--fechar' -PassThru).WaitForExit(20000) | Out-Null }
