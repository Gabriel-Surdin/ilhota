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
  $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = '--remote-debugging-port=9334'; Start-Process $Ilhota
  Parte 'limpeza'; Exige (-not (Test-Path $velho)) 'o temporário velho saiu'; Exige (Test-Path $novo) 'o temporário novo ficou'
  Parte 'programas'; Exige (-not (Test-Path $resto)) 'o resto saiu da pasta'
  $lx = (New-Object -ComObject Shell.Application).NameSpace(10).Items() | Where-Object Name -match 'Alfa Teste'; Exige $lx 'e está na Lixeira'
  Parte 'windows'
  $antes = [Windows.Forms.Screen]::PrimaryScreen.WorkingArea
  Parte 'dock'; Exige ((node "$PSScriptRoot/area.cjs") -eq 'ok') 'o Windows guardou o espaço da dock'
  Parte 'dockfim'
} finally {
  Foto 'fim'; Get-ChildItem "$env:APPDATA\Ilhota" -Filter log.txt -ErrorAction SilentlyContinue | ForEach-Object { Get-Content $_.FullName -Tail 60 }
  (Start-Process $Ilhota '--fechar' -PassThru).WaitForExit(20000) | Out-Null; $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = $null
  Remove-Item "$env:APPDATA\Ilhota\config.json*" -ErrorAction SilentlyContinue
}
