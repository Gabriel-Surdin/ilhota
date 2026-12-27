# Windows mais novo (o desfoque só existe a partir do 11): instala a Ilhota e confere a faixa borrada com app maximizado.
param([string]$Instalador, [string]$Fotos)
$ErrorActionPreference = 'Stop'; New-Item -ItemType Directory $Fotos -Force | Out-Null; Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -Namespace F -Name M -MemberDefinition '[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SystemParametersInfo(uint a, uint p, string v, uint f); [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);'
function Exige($c, $t) { if ($c) { Write-Host "[teste] ok: $t" } else { throw "FALHOU: $t" } }
$b = [Windows.Forms.Screen]::PrimaryScreen.Bounds
function Foto($n) { $m = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($m); $g.CopyFromScreen(0, 0, 0, 0, $m.Size); $m.Save("$Fotos\faixa-$n.png"); $s = New-Object IO.MemoryStream; $j = New-Object Drawing.Bitmap $m, 900, ([int]($b.Height * 900 / $b.Width)); $j.Save($s, [Drawing.Imaging.ImageFormat]::Jpeg); $x = [Convert]::ToBase64String($s.ToArray()); for ($i = 0; $i -lt $x.Length; $i += 4000) { Write-Host "[foto] faixa-$n $($x.Substring($i, [Math]::Min(4000, $x.Length - $i)))" }; $m }
# o quanto o papel de parede listrado muda de um ponto para o outro: nítido = muito, borrado = quase nada
function Listras($m, $y) { $l = 20..140 | ForEach-Object { $m.GetPixel($_, $y).R }; ($l | Measure-Object -Maximum).Maximum - ($l | Measure-Object -Minimum).Minimum }
$w = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($w); $g.Clear([Drawing.Color]::SteelBlue); for ($x = 0; $x -lt $b.Width; $x += 16) { $g.FillRectangle([Drawing.Brushes]::White, $x, 0, 8, $b.Height) }; $w.Save("$env:TEMP\listras.bmp", [Drawing.Imaging.ImageFormat]::Bmp)
Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' EnableTransparency 1 -Type DWord
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = '--remote-debugging-port=9334'; [F.M]::SystemParametersInfo(20, 0, "$env:TEMP\listras.bmp", 3) | Out-Null # o instalador abre a Ilhota no fim, já com a porta de teste
$app = "$env:LOCALAPPDATA\Programs\Ilhota\Ilhota.exe"; (Start-Process $Instalador '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -PassThru).WaitForExit(120000) | Out-Null; Exige (Test-Path $app) 'instalou'
try {
  node "$PSScriptRoot/faixa.cjs"; if ($LASTEXITCODE -ne 0) { $null = Foto 'erro'; Get-CimInstance Win32_Process -Filter "name='msedgewebview2.exe'" | Select-Object -First 3 | ForEach-Object { Write-Host $_.CommandLine.Substring(0, [Math]::Min(500, $_.CommandLine.Length)) }; throw 'FALHOU: ligar a faixa' }
  $sh = New-Object -ComObject Shell.Application; $sh.MinimizeAll(); Start-Sleep 3; $m = Foto 'sem'; $s1 = Listras $m 25; $s2 = Listras $m ($b.Height - 20)
  [IO.File]::WriteAllText("$env:TEMP\jan.cs", 'class J { [System.STAThread] static void Main() { System.Windows.Forms.Application.Run(new System.Windows.Forms.Form { Text = "Janela", BackColor = System.Drawing.Color.Tomato, WindowState = System.Windows.Forms.FormWindowState.Maximized }); } }')
  & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$env:TEMP\jan.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$env:TEMP\jan.cs"; $p = Start-Process "$env:TEMP\jan.exe" -PassThru; Start-Sleep 4
  $m = Foto 'com'; $c1 = Listras $m 25; $c2 = Listras $m ($b.Height - 20); Write-Host "listras em cima $s1 -> $c1, embaixo $s2 -> $c2"
  Exige ($s1 -gt 60 -and $s2 -gt 60) 'sem app maximizado o papel de parede fica nítido'; Exige ($c1 -lt $s1 / 3) 'com app maximizado a faixa da ilha fica borrada'; Exige ($c2 -lt $s2 / 3) 'e a da dock também'
  $p.Kill(); Start-Sleep 2; $m = Foto 'fim'; Exige ((Listras $m 25) -gt 60) 'fechou o app, voltou a ficar nítido'
} finally { Get-Content "$env:APPDATA\Ilhota\log.txt" -Tail 40 -ErrorAction SilentlyContinue; (Start-Process $app '--fechar' -PassThru).WaitForExit(20000) | Out-Null }
