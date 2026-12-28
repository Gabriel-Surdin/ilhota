# O ajudante de verdade, fora da Ilhota: o que ele apaga, o que ele se recusa a apagar e quem consegue falar com ele.
param([string]$Exe)
$ErrorActionPreference = 'Stop'
function Exige($c, $t) { if ($c) { Write-Host "[teste] ok: $t" } else { throw "FALHOU: $t" } }
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value; $casa = "$env:ProgramFiles\Ilhota"; $win = $env:WINDIR
function Roda { $p = Start-Process $Exe $args -PassThru -Wait -WindowStyle Hidden; $p.ExitCode }
# quem pergunta é um programa comum (sem administrador), como a Ilhota
$cliente = "$env:PUBLIC\cliente.ps1"; $saida = "$env:PUBLIC\resposta.txt"
@'
param($pedido, $saida)
try { $c = [IO.Pipes.NamedPipeClientStream]::new('.', "Ilhota.Ajudante.$([Diagnostics.Process]::GetCurrentProcess().SessionId)", 'InOut'); $c.Connect(5000); $b = [Text.Encoding]::ASCII.GetBytes($pedido + "`n"); $c.Write($b, 0, $b.Length); $r = [IO.StreamReader]::new($c).ReadLine(); $c.Dispose() } catch { $r = "falhou: $_" }
$adm = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole('Administrators')
[IO.File]::WriteAllText($saida, "$adm|$r")
'@ | Set-Content $cliente
function Pede($q, $comum = $true) {
  Remove-Item $saida -ErrorAction SilentlyContinue; $l = "powershell -NoProfile -ExecutionPolicy Bypass -File $cliente `"$q`" $saida"
  if ($comum) { runas /trustlevel:0x20000 $l | Out-Null } else { powershell -NoProfile -ExecutionPolicy Bypass -File $cliente $q $saida }
  for ($i = 0; $i -lt 200 -and -not (Test-Path $saida); $i++) { Start-Sleep -Milliseconds 200 }; Start-Sleep -Milliseconds 200; $r = (Get-Content $saida -Raw).Split('|'); Write-Host "pedido '$q' (administrador: $($r[0])): $($r[1])"; if ($comum) { $script:adm = $r[0] }; $r[1]
}
Add-Type -AssemblyName System.Windows.Forms; $f = New-Object Windows.Forms.Form; $f.Text = 'Ilhota'; $f.ShowInTaskbar = $false; $f.Opacity = 0; $f.Show() # sem a janela da Ilhota ele fecha sozinho
try {
  Exige ((Roda --instalar 'S-1-5"&calc') -ne 0) 'recusa um dono inválido'; Exige (-not (Test-Path "$casa\IlhotaAjudante.exe")) 'e não instala nada'
  Exige ((Roda --instalar $sid) -eq 0) 'instala'; $x = [xml](schtasks /query /tn 'Ilhota (ajudante)' /xml | Out-String); Exige ($x.Task.Principals.Principal.RunLevel -eq 'HighestAvailable' -and $x.Task.Actions.Exec.Command -like "*$casa\IlhotaAjudante.exe*") 'a tarefa aponta para Arquivos de Programas'
  $soltos = (Get-Acl "$casa\IlhotaAjudante.exe").Access | Where-Object { $_.IdentityReference -match 'Users|Everyone|Authenticated' -and $_.FileSystemRights -match 'Write|Modify|FullControl' }; Exige (-not $soltos) 'programas comuns não conseguem trocar o ajudante'
  schtasks /run /tn 'Ilhota (ajudante)' | Out-Null; Start-Sleep 2

  # sobras de mentira: velha, nova, e atalhos para fora
  $velho = (Get-Date).AddDays(-20); $t = "$win\Temp\ilhota-teste"; $fora = "$env:PUBLIC\fora"; New-Item -ItemType Directory "$t\dentro", $fora -Force | Out-Null
  foreach ($a in "$t\velho.txt", "$t\dentro\velho.txt", "$t\novo.txt", "$fora\importante.txt", "$win\Prefetch\TESTE.pf") { [IO.File]::WriteAllBytes($a, [byte[]]::new(3000000)); if ($a -notlike '*novo*') { $i = Get-Item $a; $i.CreationTime = $velho; $i.LastWriteTime = $velho } }
  (Get-Item "$t\velho.txt").IsReadOnly = $true; cmd /c mklink /J "$t\atalho" $fora | Out-Null; cmd /c mklink "$t\atalho.txt" "$fora\importante.txt" | Out-Null
  $r = Pede 'ola'; Exige ($r.Trim() -eq 'ok 1') 'responde a um programa comum'; Write-Host "cliente era administrador: $adm"
  Exige ((Pede 'limpar C:\Users').Trim() -eq 'erro') 'não aceita caminho'; Exige ((Pede 'apagar tudo').Trim() -eq 'erro') 'nem ordem fora da lista'
  $m = Pede 'medir'; Exige ($m -match 'wintemp=(\d+)' -and [long]$Matches[1] -ge 6000000) 'mede os temporários'; Exige (Test-Path "$t\velho.txt") 'medir não apaga'
  Pede 'limpar wintemp' | Out-Null; Exige (-not (Test-Path "$t\velho.txt") -and -not (Test-Path "$t\dentro\velho.txt")) 'o velho saiu, até só leitura'; Exige (Test-Path "$t\novo.txt") 'o novo ficou'
  Exige (Test-Path "$fora\importante.txt") 'não segue atalho para fora'; Exige (Test-Path "$win\Prefetch\TESTE.pf") 'só limpa o que foi pedido'; Pede 'limpar prefetch' | Out-Null; Exige (-not (Test-Path "$win\Prefetch\TESTE.pf")) 'limpa o Prefetch'
  # a raiz trocada por um atalho: nada pode sair
  $nv = "$env:SystemDrive\NVIDIA"; if (-not (Test-Path $nv)) { cmd /c mklink /J $nv $fora | Out-Null; Pede 'limpar drivers' | Out-Null; Exige (Test-Path "$fora\importante.txt") 'pasta da lista trocada por atalho não vale'; cmd /c rmdir $nv }
  $r = Pede 'memoria'; Exige ($r -match '^ok (\d+) (\d+)') 'libera memória'; Write-Host "memória livre: $([long]$Matches[1] / 1MB) -> $([long]$Matches[2] / 1MB) MB"

  # pasta protegida: passa a poder ler, e só ler
  $p = "$env:PUBLIC\protegida"; New-Item -ItemType Directory $p -Force | Out-Null; icacls $p /inheritance:r /grant 'SYSTEM:(OI)(CI)F' 'Administrators:(OI)(CI)F' | Out-Null
  Exige ((Roda --liberar $sid "`"$p`"") -eq 0) 'libera a pasta'; $ac = (Get-Acl $p).Access | Where-Object { $_.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value -eq $sid }; Exige ($ac -and "$($ac.FileSystemRights)" -match 'ReadAndExecute' -and "$($ac.FileSystemRights)" -notmatch 'Write|Modify|Full') "só leitura ($($ac.FileSystemRights))"

  $f.Close(); Start-Sleep 75; Exige (-not (Get-Process IlhotaAjudante -ErrorAction SilentlyContinue)) 'fecha sozinho sem a Ilhota'
} finally { $r = Roda --remover; Remove-Item "$win\Temp\ilhota-teste" -Recurse -Force -ErrorAction SilentlyContinue }
Exige (-not (Test-Path $casa)) 'tirar não deixa nada'; schtasks /query /tn 'Ilhota (ajudante)' 2>$null | Out-Null; Exige ($LASTEXITCODE -ne 0) 'nem a tarefa'
$global:LASTEXITCODE = 0
