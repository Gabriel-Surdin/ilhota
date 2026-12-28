# Abre a Ilhota de verdade: primeiro sem o Covil, depois com o Covil publicado instalado, e joga por ela.
param([string]$Ilhota, [string]$Fotos)
$ErrorActionPreference = 'Stop'; $t = "$env:TEMP\ilhota-jogos"; New-Item -ItemType Directory $t, $Fotos -Force | Out-Null
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
function Foto($n) { $r = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $b = New-Object Drawing.Bitmap $r.Width, $r.Height; $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen(0, 0, 0, 0, $b.Size); $b.Save("$Fotos\$n.png"); $q = New-Object Drawing.Bitmap $b, 1120, ([int](1120 * $r.Height / $r.Width)); $m = New-Object IO.MemoryStream; $q.Save($m, [Drawing.Imaging.ImageFormat]::Jpeg); Write-Host "FOTO-INICIO $n"; $x = [Convert]::ToBase64String($m.ToArray()); for ($i = 0; $i -lt $x.Length; $i += 4000) { Write-Host ("FOTO=" + $x.Substring($i, [Math]::Min(4000, $x.Length - $i))) }; $g.Dispose(); $b.Dispose(); $q.Dispose() }
function Parte($n) { node "$PSScriptRoot\jogos.cjs" $n; $c = $LASTEXITCODE; Start-Sleep 1; Foto $n; if ($c -ne 0) { throw "FALHOU: $n" } }
$dados = "$env:LOCALAPPDATA\Covil"
try {
  # sobras do Assistente (até a 0.29): saem sozinhas ao abrir, e o que é da pessoa fica
  $velho = "$env:LOCALAPPDATA\Ilhota\assistente-codex\runtime"; New-Item -ItemType Directory $velho, "$env:USERPROFILE\.codex" -Force | Out-Null; 'x' | Set-Content "$velho\codex.exe"; [IO.File]::WriteAllText("$env:USERPROFILE\.codex\config.toml", "model = 'x'`n[mcp_servers.ilhota_interacoes]`ncommand = 'C:\IlhotaInteracoes.exe'`n")
  New-Item -ItemType Directory "$env:APPDATA\Ilhota" -Force | Out-Null; [IO.File]::WriteAllText("$env:APPDATA\Ilhota\config.json", '{"aba":"inicio"}')
  $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = '--remote-debugging-port=9334'; Start-Process $Ilhota; Parte 'sem'
  if ((Test-Path $velho) -or (Get-Content "$env:USERPROFILE\.codex\config.toml" -Raw) -ne "model = 'x'`n") { throw 'FALHOU: sobras do Assistente' } else { Write-Host '[teste] ok: as sobras do Assistente saíram' }
  $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = $null
  Invoke-WebRequest 'https://github.com/Gabriel-Surdin/covil-versoes/releases/latest/download/Covil-Instalador.exe' -OutFile "$t\covil.exe"; $i = Start-Process "$t\covil.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -PassThru; if (-not $i.WaitForExit(120000)) { throw 'o instalador do Covil não terminou' }; Start-Sleep 3 # com -Wait, esperaria também o Covil que ele abre
  $exe = "$env:LOCALAPPDATA\Programs\Covil\Covil.exe"; if (-not (Get-Process Covil -ErrorAction SilentlyContinue)) { Start-Process $exe '--fundo' }; Start-Sleep 20
  $pasta = (Get-Content "$dados\config.json" -Raw | ConvertFrom-Json).ajustes.pasta_avulsos_padrao; if (-not $pasta) { throw 'o Covil não criou a pasta dos outros jogos' }
  New-Item -ItemType Directory "$pasta\Jogo de Teste" -Force | Out-Null; [IO.File]::WriteAllText("$t\jogo.cs", 'class J { [System.STAThread] static void Main() { System.Windows.Forms.Application.Run(new System.Windows.Forms.Form { Text = "Jogo de Teste", Width = 900, Height = 500, BackColor = System.Drawing.Color.DarkSlateBlue, StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen }); } }')
  & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$pasta\Jogo de Teste\JogoDeTeste.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "$t\jogo.cs"; if ($LASTEXITCODE -ne 0) { throw 'jogo de teste' }
  (Get-Item "$pasta\Jogo de Teste").LastWriteTime = (Get-Date).AddMinutes(-5)
  (Start-Process $exe '--fechar' -PassThru).WaitForExit(20000) | Out-Null; Start-Sleep 3; if (Get-Process Covil -ErrorAction SilentlyContinue) { throw 'o Covil não fechou' }
  Start-Sleep 6; Parte 'abre'; Parte 'joga'; Parte 'fecha'
} finally {
  Foto 'fim'; Write-Host '--- log da Ilhota'; Get-ChildItem "$env:APPDATA\Ilhota", "$env:LOCALAPPDATA\Ilhota" -Filter *.txt -ErrorAction SilentlyContinue | Where-Object Name -match 'log' | ForEach-Object { Get-Content $_.FullName -Tail 40 }; Write-Host '--- log do Covil'; Get-ChildItem $dados -Filter *log* -File -ErrorAction SilentlyContinue | ForEach-Object { Get-Content $_.FullName -Tail 25 }
  (Start-Process $Ilhota '--fechar' -PassThru).WaitForExit(20000) | Out-Null; Get-Process Covil, JogoDeTeste -ErrorAction SilentlyContinue | Stop-Process -Force
}
