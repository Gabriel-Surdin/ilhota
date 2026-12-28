// 0.17: os Ajustes foram reorganizados; nomes antigos (config salva até a 0.16) continuam abrindo a página certa.
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const src=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8').replace(/\r\n/g,'\n');
const ini=src.indexOf('  var SECOES = ['),fim=src.indexOf('  // Linha com chave liga');
function ambiente(config){const ctx={config};vm.createContext(ctx);vm.runInContext(src.slice(ini,fim),ctx);return ctx;}
test('nomes antigos levam para a página nova',()=>{
  const c=ambiente({}),de={fechada:'formato',aberta:'painel',abas:'painel',telainicio:'painel',aparencia:'cores',tela:'posicao',inicio:'sistema',bandeja:'janelas',atualizacoes:'sistema',agenda:'tempo',lembrete:'notificacoes',prateleira:'painel',assistente:'sistema',lugar:'arquivos',notificacoes:'notificacoes'};
  for(const k in de)assert.equal(c.paginaAjustes(k),de[k],k);
  assert.equal(c.paginaAjustes(undefined),'formato');assert.equal(c.paginaAjustes('nao-existe'),'formato');
});
test('clicar na seção volta à última parte vista nela',()=>{
  const c=ambiente({ajustesParte:{ilha:'tamanho',painel:'xx'}});
  assert.equal(c.paginaAjustes('ilha'),'tamanho');assert.equal(c.paginaAjustes('painel'),'painel');assert.equal(c.grupoDaSecao('fundo'),'ilha');assert.equal(c.grupoDaSecao('Aparência'),'ilha');
});
test('não há duas funções com o mesmo nome no app.js',()=>{
  const n=[...src.matchAll(/^  function (\w+)\(/gm)].map(m=>m[1]),rep=n.filter((x,i)=>n.indexOf(x)!==i);
  assert.deepEqual(rep,[]);
});
test('Música e Conversas abrem mais largas, sem passar da tela',()=>{
  const i=src.indexOf('  function larguraAberta() {'),f=src.indexOf('  function aplicarLargura()');
  const larg=(aba,w)=>{const c={config:{aba},window:{innerWidth:w}};vm.createContext(c);vm.runInContext(src.slice(i,f),c);return c.larguraAberta();};
  assert.equal(larg('inicio',1920),960);assert.equal(larg('whatsapp',1920),1160);assert.equal(larg('musica',1100),1076);assert.equal(larg('musica',900),960);
});
