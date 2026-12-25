// 0.25.1: jogo em tela cheia não pode recriar as ilhas a cada aviso de monitor, nem deixar ilha nova por cima dele.
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path');
const g=fs.readFileSync(path.join(__dirname,'..','app/Ilhota/Gerente.cs'),'utf8');
function metodo(nome){const i=g.indexOf('    void '+nome+'(');assert(i>=0,nome);const j=g.slice(i).search(/\r?\n    \}/);return g.slice(i,i+j);}
test('os avisos do Windows passam por um relógio só, que recomeça',()=>{
  assert(!/RecriarJanelas|new System\.Windows\.Forms\.Timer/.test(metodo('MonitoresMudaram')));
  assert.match(metodo('ConferirMonitoresLogo'),/esperaMonitores\.Stop\(\); esperaMonitores\.Start\(\);/);
});
test('só refaz quando a decisão é Recriar',()=>{
  assert.equal(g.match(/RecriarJanelas\(\)/g).length,2); // a definição e uma única chamada
  assert.match(metodo('ConferirMonitores'),/if \(acao == Monitores\.Acao\.Recriar\) \{ RecriarJanelas\(\); return; \}/);
});
test('ilha nova recebe o estado de tela cheia, e sair do jogo confere os monitores',()=>{
  const r=metodo('RecriarJanelas');assert(r.indexOf('AplicarTelaCheia()')>r.indexOf('CriarJanelas();'));
  assert.match(metodo('ConferirTelaCheia'),/mudancaGuardada && cheios\.Count == 0\) ConferirMonitoresLogo\(\)/);
});
