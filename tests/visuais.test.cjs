const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const js=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8').replace(/\r\n/g,'\n'),janela=fs.readFileSync(path.join(__dirname,'../app/Ilhota/Janela.cs'),'utf8');
const jan={};vm.runInNewContext(fs.readFileSync(path.join(__dirname,'../interface/temas.js'),'utf8'),{window:jan});const TEMAS=jan.TEMAS;
function ambiente(config={}){
  const m={compacta:{fundo:100,blur:0},completa:{fundo:80,blur:10}},classes=new Set();
  const ctx=vm.createContext({TEMAS,config,$:()=>null,pedirTempo(){},tempo:null,modelos:()=>m,corClara:h=>h==='#FFFFFF',salvar(){},aplicarModo(){},configCarregada:false,corCapa:null,corCapa2:null,midia:null,setTimeout(){},clearTimeout(){},
    document:{documentElement:{classList:{toggle:(k,v)=>v?classes.add(k):classes.delete(k),add:k=>classes.add(k),remove:k=>classes.delete(k)},style:{setProperty(){}}}}});
  vm.runInContext(js.slice(js.indexOf('  // ---------- 0.19: visual da Ilhota inteira'),js.indexOf('  function salvar() {')),ctx);return {ctx,m,classes};
}
test('sem escolha ou com valor estranho, o visual é Cor da música',()=>{
  assert.equal(ambiente().ctx.visual(),'musica');assert.equal(ambiente({visual:'xis'}).ctx.visual(),'musica');assert.equal(ambiente({visual:'preta'}).ctx.visual(),'preta');
});
test('cada visual guarda a sua transparência; a primeira vez combina com o painel',()=>{
  const {ctx,m,classes}=ambiente(),v=()=>[m.compacta.fundo,m.compacta.blur,m.completa.fundo,m.completa.blur];
  ctx.escolherVisual('clara');assert.deepEqual(v(),[100,0,100,0]);assert(classes.has('v-clara'));
  ctx.escolherVisual('vidro');assert.deepEqual(v(),[62,60,62,60]);m.compacta.fundo=20;
  ctx.escolherVisual('musica');assert.deepEqual(v(),[100,0,80,10]);
  ctx.escolherVisual('vidro');assert.deepEqual(v(),[20,60,62,60]);
});
test('quem já estava em outro visual com a transparência antiga: ela volta para o Cor da música',()=>{
  const {ctx,m}=ambiente({visual:'preta'});ctx.configCarregada=true;ctx.aplicarVisual();
  assert.deepEqual([m.completa.fundo,m.completa.blur],[100,0]);ctx.escolherVisual('musica');assert.deepEqual([m.completa.fundo,m.completa.blur],[80,10]);
});
test('a cor da capa só pinta a ilha no Cor da música',()=>{
  for(const visual of ['vidro','clara','preta','ilha'])assert.equal(ambiente({visual,midiaGrad:'todo'}).ctx.gradMusica(),'nao');
  assert.equal(ambiente({midiaGrad:'lado'}).ctx.gradMusica(),'lado');
});
test('na Clara o destaque branco vira azul; as outras cores ficam',()=>{
  assert.equal(ambiente({visual:'clara',cor:'#FFFFFF'}).ctx.corDestaque(),'#1F4FE0');assert.equal(ambiente({visual:'clara',cor:'#FF0000'}).ctx.corDestaque(),'#FF0000');
});
test('cor da capa escurece até a letra branca ter contraste',()=>{
  const {ctx}=ambiente();for(const c of [[255,230,0],[255,255,255],[0,255,120],[255,120,60]])assert(1.05/(ctx.luzCor(ctx.escurecer(ctx.avivar(c),.108))+.05)>=6);
});
test('o desfoque do painel valida o retângulo e só avisa pronto depois de mostrar',()=>{
  const c=janela.slice(janela.indexOf('void AtualizarBlurPainel'),janela.indexOf('contraste automático'));
  assert.match(c,/!painelAberto/);assert(c.indexOf('fundoVidro.Mostrar')>0&&c.indexOf('fundoVidro.Mostrar')<c.indexOf('vidroPronto()'));assert.match(c,/x < 0 \|\| y < 0/);
});
test('a cor principal é a que mais aparece e a segunda não se mistura com ela',()=>{
  const ctx=vm.createContext({});vm.runInContext(js.slice(js.indexOf('  function tomRgb('),js.indexOf('  function aplicarCorCapa()')),ctx);
  const d=[];for(let i=0;i<576;i++)d.push(...(i<60?[70,220,60,255]:i<300?[90,30,150,255]:[235,232,238,255]));
  const [a,b]=ctx.coresPrincipais(d);assert.deepEqual([...a],[90,30,150]);assert.deepEqual([...b],[70,220,60]);
});
test('Ao lado da capa vira ilha toda uma vez; escolher de novo fica',()=>{
  const {ctx}=ambiente({midiaGrad:'lado'});ctx.configCarregada=true;ctx.aplicarVisual();assert.equal(ctx.gradMusica(),'todo');
  ctx.config.midiaGrad='lado';ctx.aplicarVisual();assert.equal(ctx.gradMusica(),'lado');
});
test('Ilha viva: a cor segue o relógio sem saltos e o clima vem do tempo da cidade',()=>{
  const {ctx}=ambiente({visual:'ilha'}),t=c=>({c,nasce:319,poe:1132}),e=(m,c)=>ctx.cenaEstado(m,t(c)),n=h=>[1,3,5].map(i=>parseInt(h.substr(i,2),16));
  for(const c of [0,3,51,95])for(let m=0;m<1440;m++){const a=e(m,c),b=e((m+1)%1440,c);a.cores.forEach((x,i)=>n(x).forEach((v,k)=>assert(Math.abs(v-n(b.cores[i])[k])<=7,`${c} ${m} ${i}`)));assert(Math.abs(a.sol.op-b.sol.op)<.06);if(a.lua.op>.05&&b.lua.op>.05)assert(Math.abs(a.lua.x-b.lua.x)<3);}
  assert.equal(JSON.stringify(e(720,0).cores),JSON.stringify(ctx.cenaEstado(720,{c:1}).cores));assert(e(720,0).sol.op===1&&e(720,0).lua.op===0);assert(e(1380,0).lua.op===1&&e(1380,0).sol.op===0);
  assert.deepEqual([0,2,3,51,63,82,95].map(c=>e(720,c).ceu),['limpo','nuvens','nublado','garoa','chuva','temporal','temporal']);
  assert.equal(e(1200,0).dorme,false);assert.equal(e(1380,0).dorme,true);assert.equal(e(180,0).dorme,true);assert.equal(e(720,0).dorme,false);
  assert.equal(ctx.cenaEstado(720,null).ceu,'limpo');assert.equal(ctx.corDestaque(),'#FFE3AE');
});
test('temas de cor: classe, destaque próprio e texto escuro no claro',()=>{
  const {ctx,classes}=ambiente();ctx.escolherVisual('areia');assert(classes.has('v-clara')&&classes.has('t-areia')&&classes.has('tema-cor')&&ctx.temaClaro());
  ctx.escolherVisual('oceano');assert(!classes.has('v-clara')&&!classes.has('t-areia')&&classes.has('t-oceano'));assert.equal(ctx.corDestaque(),'#6FD6FF');
  assert.equal(ambiente({visual:'oceano',cor:'#FF7A3D'}).ctx.corDestaque(),'#FF7A3D');ctx.escolherVisual('preta');assert(!classes.has('tema-cor'));
});
