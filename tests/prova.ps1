# Windows mais novo (o desfoque só existe a partir do 11): instala a Ilhota e confere a faixa borrada com app maximizado.
param([string]$App, [string]$Fotos)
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

[IO.File]::WriteAllText("$env:TEMP\c.cs", 'class C { [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern System.IntPtr X(); }')
Start-Process $App; Start-Sleep 15; (Start-Process $App '--fechar' -PassThru).WaitForExit(20000) | Out-Null
foreach ($v in 1, 2, 3, 4, 5, 6) {
  $env:ILHOTA_PROVA = "$v"; $l = $b.Left; $w1 = $b.Width
  [IO.File]::WriteAllText("$env:APPDATA\Ilhota\config.json", '{"formato":"ilha","mesa":{"fundo":"sim","pecas":[{"t":"relogio","tela":"' + "${l}:$w1" + '","g":"m","x":420,"y":60},{"t":"calendario","tela":"' + "${l}:$w1" + '","g":"m","x":690,"y":330},{"t":"nota","tela":"' + "${l}:$w1" + '","g":"m","x":300,"y":380,"txt":""}]}}'); Start-Process $App; Start-Sleep 12
  (New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 3
  [F.M]::SetCursorPos(420, 520) | Out-Null; [F.M]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); [F.M]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep 1; [Windows.Forms.SendKeys]::SendWait("jeito $v"); Start-Sleep 3
  $null = Foto "prova$v"; Write-Host "prova $v escreveu: $((Get-Content "$env:APPDATA\Ilhota\config.json" -Raw) -match "jeito $v")"; Get-Content "$env:APPDATA\Ilhota\log.txt" -Tail 12 | Select-String 'prova|peças|mesa'
  (Start-Process $App '--fechar' -PassThru).WaitForExit(20000) | Out-Null; Start-Sleep 2
}
