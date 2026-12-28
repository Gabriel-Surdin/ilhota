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

Add-Type @"
using System; using System.Runtime.InteropServices; using System.Text;
public static class Foco { [StructLayout(LayoutKind.Sequential)] public struct G { public int c, f; public IntPtr a, foco, cap, menu, move, caret; public int l, t, r, b; }
[DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint t, ref G g); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
static string C(IntPtr h) { var s = new StringBuilder(80); GetClassName(h, s, 80); return s + "@" + h.ToInt64().ToString("x"); }
public static string Ver() { var g = new G(); g.c = Marshal.SizeOf(typeof(G)); GetGUIThreadInfo(0, ref g); return "frente " + C(GetForegroundWindow()) + " ativa " + C(g.a) + " foco " + C(g.foco); } }
"@
Start-Process $App; Start-Sleep 15; (Start-Process $App '--fechar' -PassThru).WaitForExit(20000) | Out-Null
$l = $b.Left; $w1 = $b.Width
[IO.File]::WriteAllText("$env:APPDATA\Ilhota\config.json", '{"formato":"ilha","mesa":{"fundo":"sim","pecas":[{"t":"nota","tela":"' + "${l}:$w1" + '","g":"m","x":300,"y":380,"txt":""}]}}'); Start-Process $App; Start-Sleep 12
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 3
function Cl($x, $y) { [F.M]::SetCursorPos($x, $y) | Out-Null; Start-Sleep -Milliseconds 150; [F.M]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); [F.M]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero) }
$certas = 0
foreach ($v in 1..12) {
  Cl 700 100; Start-Sleep 1; Cl 420 480; Start-Sleep 1; $a = [Foco]::Ver()
  if ($v % 2) { [Windows.Forms.SendKeys]::SendWait("^{END} junto$v") } else { [Windows.Forms.SendKeys]::SendWait("^{END}"); foreach ($c in " solto$v".ToCharArray()) { [Windows.Forms.SendKeys]::SendWait("$c"); Start-Sleep -Milliseconds 60 } }
  $d = [Foco]::Ver(); Start-Sleep 2; $t = Get-Content "$env:APPDATA\Ilhota\config.json" -Raw; $ok = $t -match "(junto|solto)$v"; if ($ok) { $certas++ }; Write-Host "prova $v escreveu: $ok | antes $a | depois $d"
}
$null = Foto 'prova1'; Write-Host "prova total escreveu: $certas de 12"; $t = (Get-Content "$env:APPDATA\Ilhota\config.json" -Raw) -replace '.*"txt":', ''; Write-Host "prova texto escreveu: $t"
