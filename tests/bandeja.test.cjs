// Exercita as funções reais da interface; os testes Win32 exigem o PC Windows.
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const vm=require('node:vm');
const path=require('node:path');
const read=p=>fs.readFileSync(path.join(__dirname,'..',p),'utf8');
const js=read('interface/app.js'), native=read('app/Ilhota/Sistema/Bandeja.cs'), gerente=read('app/Ilhota/Gerente.cs');
function ambiente(ligada=true) {
  const inicio=js.indexOf('  var bandejaIcones = []'),fim=js.indexOf('  function desenharBandeja()',inicio);
  assert(inicio>=0&&fim>inicio);
  const botao={hidden:true},calls=[],ctx=vm.createContext({config:{bandeja:ligada},$:()=>botao,
    ajustarPilula:()=>calls.push('ajustar'), fecharBandeja:()=>{ctx.bandejando=false;calls.push('fechar');},
    desenharBandeja:()=>calls.push('desenhar'), medirEnviar:()=>calls.push('medir'), enviar:o=>calls.push(o)});
  vm.runInContext(js.slice(inicio,fim),ctx);
  return {ctx,botao,calls};
}
const item={id:'a',nome:'Steam',icone:'data:image/png;base64,AAA'};
test('bandeja ligada mantém botão visível com lista vazia e após perder os ícones',()=>{
  const {ctx,botao,calls}=ambiente();ctx.receberBandeja([]);assert.equal(botao.hidden,false);
  ctx.receberBandeja([item]);assert.equal(ctx.bandejaIcones.length,1);
  ctx.receberBandeja([]);assert.equal(botao.hidden,false);assert.equal(ctx.bandejaIcones.length,0);
  assert.deepEqual(calls,['ajustar']);
});
test('bandeja volta a receber ícones sem desligar a função; mesma lista não redesenha',()=>{
  const {ctx,calls}=ambiente();ctx.bandejando=true;
  ctx.receberBandeja([item]);ctx.receberBandeja([{...item}]);ctx.receberBandeja([]);
  ctx.receberBandeja([item,{...item,id:'b'}]);
  assert.equal(ctx.bandejaIcones.length,2);
  assert.deepEqual(calls,['ajustar','desenhar','medir','desenhar','medir','desenhar','medir']);
});
test('desligar em outro monitor fecha a caixa, oculta o botão e ignora avisos atrasados',()=>{
  const a=ambiente(),b=ambiente();
  for(const x of [a,b]) {x.ctx.receberBandeja([item]);x.ctx.bandejando=true;}
  for(const x of [a,b]) {
    x.ctx.config.bandeja=false;x.ctx.atualizarVisibilidadeBandeja();x.ctx.receberBandeja([item]);x.ctx.pedirBandeja();
    assert(x.botao.hidden);assert(!x.ctx.bandejando);assert.equal(x.ctx.bandejaIcones.length,0);
    assert.deepEqual(x.calls,['ajustar','fechar','ajustar']);
  }
  b.ctx.config.bandeja=true;b.ctx.atualizarVisibilidadeBandeja();b.ctx.receberBandeja([item]);
  assert(!b.botao.hidden);assert.equal(b.ctx.bandejaIcones.length,1);
});
test('abrir a bandeja solicita apenas o estado; recuperação automática sem botão manual',()=>{
  const {ctx,calls}=ambiente();ctx.pedirBandeja();ctx.pedirBandeja();
  assert.equal(JSON.stringify(calls),JSON.stringify([{tipo:'bandejaAtualizar'},{tipo:'bandejaAtualizar'}]));
  assert.match(js,/function abrirBandeja\(\)[\s\S]*?pedirBandeja\(\);/);
  assert.doesNotMatch(js,/#bandeja-atualizar/);
  assert.doesNotMatch(read('interface/index.html'),/id="bandeja-atualizar"/);
  assert.match(native,/intervaloVazio = Math.Min\(intervaloVazio \* 2, 300000\)/);
  assert.match(js,/if \(!fechadaParada\(\) \|\| voo/);
  assert.match(read('interface/estilo.css'),/\.bandeja-lista\s*\{[^}]*overflow-y:\s*auto/);
});
test('contratos de integração nativa: uma thread, reenvio limitado, preservação da imagem e estado global (verificação de fonte)',()=>{
  assert.match(native,/if \(!desejada \|\| linha != null \|\| Environment.TickCount64 < tentarLinhaEm\) return/);
  assert.match(native,/DestroyWindow\(janela\)[\s\S]*?lock \(travaLinha\) \{ linhaId = 0; linha = null; \}/);
  assert.match(native,/const long IntervaloReinscricao = 30000/);
  assert.match(native,/if \(explorer != ultimoExplorer\).*reinscrever = true/);
  assert.match(native,/if \(explorer == IntPtr.Zero\) return/);
  assert.match(native,/if \(!reinscrever \|\| agora < proximaReinscricao/);
  assert.match(native,/if \(imagem != ""\) ic.Png = imagem/);
  assert.match(gerente,/if \(bandejaLigada\) \{ Sistema.Bandeja.Garantir\(\); if \(tiques % 5 == 0\) MandarBandeja\(null\); \}/);
  assert.match(gerente,/JsonDocument.Parse\(Dados.LerConfig\(\)\); LigarBandeja/);
  assert.doesNotMatch(js,/tipo: 'bandejaLigar'/);
});

test('0.16.29: perda curta não pede os ícones de novo em cascata; instalador fecha o ajudante',()=>{
  const n=native.replace(/\r\n/g,'\n');
  assert.match(n,/if \(agora - perdeuDesde >= 500\) reinscrever = true;\n\s*else if \(agora - ultimaReinscricao > 10000\) perdaCurta = true;/);
  assert.match(n,/if \(perdaCurta && agora - ultimaReinscricao >= EsperaPerdaCurta\) reinscrever = true;/);
  const iss=read('instalador/Ilhota.iss');
  assert(iss.indexOf("'--fechar'")<iss.indexOf("'/f /im IlhotaInteracoes.exe'"));
});
