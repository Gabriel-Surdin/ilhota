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
  (Start-Process $app '--fechar' -PassThru).WaitForExit(20000) | Out-Null; Start-Sleep 3; [IO.File]::WriteAllText($cfg, ([IO.File]::ReadAllText($cfg) -replace '^\s*\{', '{"trocas":{"pastas":true},"mesa":{"fundo":"sim","pecas":[{"t":"calendario","tela":"todas","g":"m"},{"t":"musica","tela":"todas","g":"g"}]},')); [IO.File]::WriteAllText("$env:APPDATA\Ilhota\notas.json", '{"notas":[{"id":"n1","t":"","h":"<p>oi</p>","c":1,"q":1,"ad":{"p":"mesa","tela":"0:' + $b.Width + '","x":30,"y":280,"w":220,"h":150}},{"id":"n2","t":"","h":"","c":5,"q":1,"ad":{"p":"frente","tela":"0:' + $b.Width + '","x":30,"y":500,"w":220,"h":150}}]}'); Start-Process $app; Start-Sleep 18
  $m = Foto 'aberto'; $antes = $m; Exige ((Listras $m 25) -gt 60 -and (Listras $m 25) -lt $s1 - 15 -and [Math]::Abs((Listras $m 25) - (Listras $m ($b.Height - 20))) -lt 40) 'abrindo com app já maximizado, as duas faixas ficam borradas'
  function Escuro($m) { $n = 0; for ($i = 0; $i -lt $b.Width; $i += 8) { for ($j = 90; $j -lt $b.Height - 90; $j += 8) { $q = $m.GetPixel($i, $j); if ($q.R + $q.G + $q.B -lt 6) { $n++ } } }; $n }
  function WinD { [F.K]::keybd_event(0x5B, 0, 0, [UIntPtr]::Zero); [F.K]::keybd_event(0x44, 0, 0, [UIntPtr]::Zero); [F.K]::keybd_event(0x44, 0, 2, [UIntPtr]::Zero); [F.K]::keybd_event(0x5B, 0, 2, [UIntPtr]::Zero) }
  Add-Type -Namespace F -Name K -MemberDefinition '[DllImport("user32.dll")] public static extern void keybd_event(byte v, byte s, uint f, UIntPtr e);'
  $p.Refresh(); [F.M]::ShowWindow($p.MainWindowHandle, 9) | Out-Null; Start-Sleep 1; WinD; Start-Sleep 3; $m = Foto 'wind'; $wd = $m; $n1 = Escuro $m; WinD; Start-Sleep 3; $m = Foto 'windvolta'; $am = $wd.GetPixel(200, 400); $az = $wd.GetPixel(200, 620); Write-Host "notas com Win+D: $am / $az; com o app: $($antes.GetPixel(200, 620))"; Exige ($am.R -gt 230 -and $am.B -lt 170) 'a nota da área de trabalho fica no Win+D'; Exige ($az.B -gt 230 -and $az.R -lt 200) 'a sempre visível também'; Exige ($antes.GetPixel(200, 620).B -gt 230 -and $antes.GetPixel(200, 620).R -lt 200) 'e ela fica na frente do app maximizado'
  Write-Host "peças com Win+D: $n1 pontos"; Exige ($n1 -gt 900) 'Win+D não esconde as peças'
  [F.M]::ShowWindow($p.MainWindowHandle, 9) | Out-Null; Start-Sleep 1; WinD; Start-Sleep 2; WinD; Start-Sleep 2; Exige ((Get-Content "$env:APPDATA\Ilhota\log.txt" -Raw) -match 'peças presas') 'elas moram na área de trabalho'
  # arrasta uma janela até o alto: a barra de encaixe do Windows não pode aparecer junto
  [F.M]::ShowWindow($p.MainWindowHandle, 9) | Out-Null; Start-Sleep 1; $c = $b.Width / 2; $q = Get-Process -Id $p.Id; [F.M]::ShowWindow($q.MainWindowHandle, 9) | Out-Null; Start-Sleep 2; $null = Foto 'solta'
  Add-Type -Namespace F -Name R -MemberDefinition '[StructLayout(LayoutKind.Sequential)] public struct RC { public int L, T, R, B; } [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RC r);'
  [F.M]::SystemParametersInfo(0x25, 1, $null, 3) | Out-Null # janela inteira ao arrastar, como no PC de todo mundo
  $r = New-Object F.R+RC; [F.R]::GetWindowRect($q.MainWindowHandle, [ref]$r) | Out-Null; $x = $r.L + 120; $y = $r.T + 14; [F.M]::SetCursorPos($x, $y) | Out-Null; Start-Sleep -Milliseconds 300; [F.M]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
  for ($i = 1; $i -le 30; $i++) { [F.M]::SetCursorPos($x + ($c - $x) * $i / 30, $y + (6 - $y) * $i / 30) | Out-Null; Start-Sleep -Milliseconds 25 }; for ($i = 0; $i -lt 40; $i++) { [F.M]::SetCursorPos($c + $i % 4, 6 + $i % 3) | Out-Null; Start-Sleep -Milliseconds 50 }
  $m = Foto 'arrasto'; $log = Get-Content "$env:APPDATA\Ilhota\log.txt" -Raw; Exige ($log -match 'encaixe: mostrando') 'a nossa barra de encaixe aparece'; Exige ($log -match 'escondi a barra do Windows') 'e a do Windows some'; [F.M]::SetCursorPos($c, 500) | Out-Null; Start-Sleep 1; [F.M]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero); $p.Kill()
  # um programa por cima das peças continua por cima, mesmo com a área de trabalho clicada
  Add-Type -Namespace F -Name P -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr d, int x, int y, int w, int a, uint f);'
  $p = Start-Process "$env:TEMP\jan.exe" -PassThru; Start-Sleep 3; $p.Refresh(); [F.M]::ShowWindow($p.MainWindowHandle, 9) | Out-Null; [F.P]::SetWindowPos($p.MainWindowHandle, [IntPtr]::Zero, 640, 90, 340, 420, 0) | Out-Null; Start-Sleep 1
  function Clique($x, $y, $bt) { [F.M]::SetCursorPos($x, $y) | Out-Null; Start-Sleep -Milliseconds 200; [F.M]::mouse_event($bt, 0, 0, 0, [UIntPtr]::Zero); [F.M]::mouse_event($bt * 2, 0, 0, 0, [UIntPtr]::Zero) }
  Clique 300 600 2; $pior = 9999; for ($i = 0; $i -lt 14; $i++) { Start-Sleep -Milliseconds 220; $g1 = New-Object Drawing.Bitmap 200, 200; [Drawing.Graphics]::FromImage($g1).CopyFromScreen(710, 220, 0, 0, $g1.Size); $n = 0; for ($k = 5; $k -lt 200; $k += 20) { for ($j = 5; $j -lt 200; $j += 20) { if ($g1.GetPixel($k, $j).R -gt 200 -and $g1.GetPixel($k, $j).B -lt 120) { $n++ } } }; if ($n -lt $pior) { $pior = $n } }
  $null = Foto 'porcima'; Exige ($pior -ge 95) "o programa fica por cima das peças o tempo todo ($pior de 100)"; $p.Kill(); Start-Sleep 1
  Clique 640 200 8; for ($i = 0; $i -lt 3; $i++) { Start-Sleep -Milliseconds 700; $m = Foto "menu$i"; $n1 = Escuro $m; Write-Host "peças com o menu aberto: $n1 pontos" }; Clique 300 600 2; Start-Sleep 1
  $m = Foto 'semmenu'; Exige ((Escuro $m) -gt 900) 'as peças continuam depois do menu'
  # o canto redondo do calendário deixa ver o papel de parede: branco ou azul, nunca uma moldura escura
  $cantos = @(foreach ($y in 48, 49) { foreach ($k in 690..694) { $m.GetPixel($k, $y).B } }); Write-Host "cantos: $cantos"; $n = @($cantos | Where-Object { $_ -lt 100 }).Count; Exige ($n -eq 0) "sem moldura escura em volta das peças ($n)"
  # escrever na nota
  # (avisos do próprio Windows de teste às vezes entram na frente e pegam o teclado: tenta de novo)
  $arq = "$env:APPDATA\Ilhota\notas.json"
  foreach ($n in @(@(120, 360, 'mesa'), @(120, 590, 'frente'))) {
    $escreveu = $false; for ($v = 0; $v -lt 4 -and -not $escreveu; $v++) { Clique $n[0] $n[1] 2; Start-Sleep 1; [Windows.Forms.SendKeys]::SendWait("^aescreveu na $($n[2])"); Start-Sleep 3; $escreveu = (Get-Content $arq -Raw) -match "escreveu na $($n[2])" }; $null = Foto "nota$($n[2])"; Write-Host "nota $($n[2]): $v tentativa(s)"; Exige $escreveu "a nota ($($n[2])) recebe o teclado"
  }
  # arrastar pela parte de cima
  [F.M]::SetCursorPos(100, 518) | Out-Null; Start-Sleep -Milliseconds 300; [F.M]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); for ($i = 1; $i -le 15; $i++) { [F.M]::SetCursorPos(100 + 10 * $i, 518 - 4 * $i) | Out-Null; Start-Sleep -Milliseconds 30 }; [F.M]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep 2; $null = Foto 'notaarrastada'
  $n2 = ((Get-Content $arq -Raw | ConvertFrom-Json).notas | Where-Object id -eq 'n2').ad; Write-Host "lugar depois de arrastar: $($n2.x),$($n2.y)"; Exige ([Math]::Abs($n2.x - 180) -le 12 -and [Math]::Abs($n2.y - 440) -le 12) 'arrastar guarda o lugar'; Clique 300 600 2; Start-Sleep 1
  # abrir uma pasta por fora: a janela do Windows não pode piscar antes da nossa
  Add-Type -ReferencedAssemblies System.Drawing.Common, System.Drawing.Primitives, System.Collections, System.Threading.Thread, System.Private.Windows.Core, System.Private.Windows.GdiPlus -TypeDefinition 'public static class Olho { public static string Ver(int ms, string pasta) { var t = System.Diagnostics.Stopwatch.StartNew(); int n = 0, claros = 0; string onde = ""; using var b = new System.Drawing.Bitmap(90, 60); using var g = System.Drawing.Graphics.FromImage(b); while (t.ElapsedMilliseconds < ms) { g.CopyFromScreen(330, 300, 0, 0, b.Size); n++; int min = 999, max = 0; for (int x = 2; x < 90; x += 4) for (int y = 2; y < 60; y += 8) { var c = b.GetPixel(x, y); int s = c.R + c.G + c.B; if (s < min) min = s; if (s > max) max = s; } if (max - min < 40 && min > 120) { claros++; onde += t.ElapsedMilliseconds + " "; if (claros == 2) { using var tudo = new System.Drawing.Bitmap(1024, 768); using var gt = System.Drawing.Graphics.FromImage(tudo); gt.CopyFromScreen(0, 0, 0, 0, tudo.Size); tudo.Save(pasta); } } System.Threading.Thread.Sleep(6); } return n + " " + claros + " " + onde; } }'
  foreach ($vez in 1, 2, 3) { Start-Process explorer.exe "$env:WINDIR\Media"; $o = [Olho]::Ver(4500, "$env:TEMP\piscou.png"); Write-Host "pasta por fora, vez $vez (quadros, com a janela do Windows à vista, quando): $o"; if ($vez -eq 3) { $null = Foto 'pasta' } }
  Exige ([int]$o.Split(' ')[1] -le 1) 'a janela do Windows não aparece antes da nossa'
  # limpeza na hora marcada: PC parado, a última há oito dias
  (Start-Process $app '--fechar' -PassThru).WaitForExit(20000) | Out-Null; Start-Sleep 2; $velho = "$env:LOCALAPPDATA\Temp\ilhota-velho.tmp"; [IO.File]::WriteAllBytes($velho, [byte[]]::new(60MB)); $i = Get-Item $velho; $i.CreationTime = $i.LastWriteTime = (Get-Date).AddDays(-5)
  $c = Get-Content "$env:APPDATA\Ilhota\config.json" -Raw | ConvertFrom-Json; $c | Add-Member limpezaAuto 'semana' -Force; $c | ConvertTo-Json -Depth 30 | Set-Content "$env:APPDATA\Ilhota\config.json"
  $marca = "$env:LOCALAPPDATA\Ilhota\limpeza-ultima.txt"; 'x' | Set-Content $marca; (Get-Item $marca).LastWriteTime = (Get-Date).AddDays(-8); Start-Process $app
  for ($i = 0; $i -lt 50 -and (Test-Path $velho); $i++) { Start-Sleep 10 }; Start-Sleep 3; $null = Foto 'marcada'; Exige (-not (Test-Path $velho)) "limpou sozinha, em $($i * 10) s"; Exige ((Get-Item $marca).LastWriteTime -gt (Get-Date).AddMinutes(-15)) 'e marcou a próxima'
} finally { Get-Content "$env:APPDATA\Ilhota\log.txt" -Tail 70 -ErrorAction SilentlyContinue; (Start-Process $app '--fechar' -PassThru).WaitForExit(20000) | Out-Null }
