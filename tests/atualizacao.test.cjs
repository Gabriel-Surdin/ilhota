// Contratos de segurança e recuperação do atualizador nativo. A execução real
// de WinHTTP/BITS/PowerShell exige Windows; estes testes inspecionam a fonte publicada.
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const path=require('node:path');
const ler=p=>fs.readFileSync(path.join(__dirname,'..','app','Ilhota',p),'utf8');
const atualizacao=ler('Atualizacao.cs');
const bits=ler('AtualizacaoBits.cs');
const baixar=atualizacao.slice(atualizacao.indexOf('static async Task<bool> Baixar'),atualizacao.indexOf('static void ApagarTemporario'));
const procurar=atualizacao.slice(atualizacao.indexOf('public static async void Procurar'),atualizacao.indexOf('// Chamado no começo do Program'));

test('HTTP permanece a primeira tentativa, com fallback somente em falha TLS sem resposta HTTP',()=>{
  assert.match(baixar,/if \(!usarBits\)/);
  assert.match(baixar,/EnsureSuccessStatusCode\(\)/);
  assert.match(baixar,/return false;[\s\S]*catch \(HttpRequestException e\) when \(e\.HttpRequestError == HttpRequestError\.SecureConnectionError && e\.StatusCode == null\)/);
  assert.ok(baixar.indexOf('File.Delete(destino)')<baixar.indexOf('AtualizacaoBits.Baixar'));
  assert.match(baixar,/AtualizacaoBits\.Baixar\(url, destino, segundos\)/);
  assert.doesNotMatch(baixar,/catch \(Exception/);
});
test('somente URLs da release oficial, versão numérica canônica e nomes esperados',()=>{
  assert.match(atualizacao,/Version\.TryParse\(versao, out var v\) && v\.ToString\(\) == versao/);
  assert.match(atualizacao,/https:\/\/github\.com\/\{Repositorio\}\/releases\/download\/v\{versao\}\/\{arquivo\}/);
  assert.match(procurar,/!UrlOficial\(urlExe, versao, NomeInstalador\) \|\| !UrlOficial\(urlHash, versao, "SHA256.txt"\)/);
  assert.ok(procurar.indexOf('UrlOficial')<procurar.indexOf('await Baixar'));
});
test('hash válido é obrigatório antes do instalador e seu transporte é reutilizado',()=>{
  assert.match(procurar,/bool bits = await Baixar\(http, urlHash, hashTmp, "SHA256.txt", false, 45\)/);
  assert.match(procurar,/esperado\.Length != 64 \|\| !esperado\.All\(Uri\.IsHexDigit\)/);
  assert.match(procurar,/await Baixar\(http, urlExe, exeTmp, NomeInstalador, bits, 300\)/);
  assert.ok(procurar.indexOf('SHA256.txt inválido')<procurar.indexOf('await Baixar(http, urlExe'));
});
test('nenhum arquivo fica pendente antes de verificar a integridade',()=>{
  const pos=['if (!Valido(baixado))','File.Move(exeTmp, destino, true)','File.WriteAllText(ArquivoPendente','Mudar("pronta", versao);'].slice(0,3).map(x=>procurar.indexOf(x));
  assert.ok(pos.every(x=>x>=0)&&pos[0]<pos[1]&&pos[1]<pos[2]);
  assert.ok(pos[2]<procurar.lastIndexOf('Mudar("pronta", versao)'));
  assert.match(atualizacao,/SHA256\.HashData\(f\)/);
  assert.match(atualizacao,/if \(p == null \|\| !Valido\(p\)\)/);
  assert.match(procurar,/finally \{ ApagarTemporario\(hashTmp\); ApagarTemporario\(exeTmp\); uma\.Release\(\); \}/);
});
test('BITS utiliza parâmetros fixos de download e política padrão, sem contornar permissões',()=>{
  assert.match(bits,/Environment\.SystemDirectory, "WindowsPowerShell", "v1\.0", "powershell\.exe"/);
  assert.match(bits,/Start-BitsTransfer -Source \$env:ILHOTA_BITS_URL -Destination \$env:ILHOTA_BITS_DESTINO -DisplayName \$env:ILHOTA_BITS_JOB -TransferType Download -Asynchronous/);
  assert.match(bits,/info\.Environment\["ILHOTA_BITS_URL"\] = url;/);
  assert.match(bits,/UseShellExecute = false, CreateNoWindow = true/);
  assert.doesNotMatch(bits,/ExecutionPolicy|ProxyBypass|NoProxy|SecurityFlags|SkipCertificateCheck|AllUsers|RunAs/i);
  assert.doesNotMatch(atualizacao,/DangerousAcceptAnyServerCertificateValidator|ServerCertificateCustomValidationCallback/);
});
test('BITS acompanha seu próprio job, finaliza e cancela no prazo',()=>{
  assert.match(bits,/Get-BitsTransfer -JobId \$id/);
  assert.match(bits,/\$estado -eq 'Transferred'[\s\S]*Complete-BitsTransfer -BitsJob \$job/);
  assert.match(bits,/Elapsed\.TotalSeconds -ge \[int\]\$env:ILHOTA_BITS_SEGUNDOS/);
  assert.match(bits,/finally \{[\s\S]*Remove-BitsTransfer -BitsJob \$job/);
  assert.match(bits,/WaitForExitAsync\(limite\.Token\)/);
  assert.match(bits,/processo\.Kill\(true\)/);
  assert.match(bits,/Get-BitsTransfer -Name \$env:ILHOTA_BITS_JOB[\s\S]*\$_.DisplayName -eq \$env:ILHOTA_BITS_JOB/);
});
test('diagnóstico identifica a etapa e não registra URLs assinadas',()=>{
  assert.match(procurar,/Dados\.Log\("atualização \(" \+ etapa \+ "\): " \+ AtualizacaoBits\.Detalhe\(e\)\)/);
  assert.match(bits,/Regex\.Replace\(mensagem \?\? ""/);
  assert.match(bits,/"\[URL\]"/);
  assert.match(bits,/e = e\.InnerException/);
});
