// 0.18: Ilha e Integrada — a ilha fica no lugar e o painel é uma peça separada, com a área de clique das duas.
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const src=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8').replace(/\r\n/g,'\n');
const bloco=(a,b)=>{const i=src.indexOf(a);assert(i>=0,a);return src.slice(i,src.indexOf(b,i));};
function ambiente({formato='ilha',cima=false,cx=960,topo=10,aba='inicio',H=1080,aoAbrir}={}){
  const props={'--larg-pilula':'400px','--fil':'13px','--raio-pilula':'22px'},W=1920,y=cima?H-topo-44:topo;
  const ilha={style:{getPropertyValue:k=>props[k]||'',setProperty:(k,v)=>props[k]=v},classList:{contains:k=>k==='aberta'},getBoundingClientRect:()=>({left:cx-200,top:y,width:400,height:44,bottom:y+44})};
  const ctx=vm.createContext({config:{aba,aoAbrir},window:{innerWidth:W,innerHeight:H,devicePixelRatio:1},ilha,formato:()=>formato,baseLugar:()=>({cx,cima,iy:topo,ib:topo}),alturaPilula:()=>44,document:{}});
  vm.runInContext(require('./sem-dock.cjs')+bloco('  // 0.18: em todos os formatos','  new MutationObserver')+bloco('  function larguraAberta()','  function aplicarLargura()')+bloco('  function alturaAberta()','  function ajustarAltura()'),ctx);
  return ctx;
}
const limpo=x=>JSON.parse(JSON.stringify(x));
test('a forma tem a ilha e o painel, com o vão entre eles de fora',()=>{
  const p=limpo(ambiente().formaCaixaBarra('aberta'));
  assert.deepEqual(p,[{x:760,y:10,w:400,h:44,r:22},{x:480,y:64,w:960,h:550,r:34}]);
});
test('embaixo da tela o painel fica acima da ilha',()=>{
  const p=limpo(ambiente({cima:true}).formaCaixaBarra('aberta'));assert.equal(p[1].y+p[1].h,p[0].y-10);
});
test('Integrada inclui as curvas; perto da borda o painel não sai da tela',()=>{
  const p=limpo(ambiente({formato:'integrada',topo:0}).formaCaixaBarra('aberta'));assert.equal(p[0].w,430);assert.equal(p[0].r,0);
  assert.equal(limpo(ambiente({cx:300,topo:180}).formaCaixaBarra('aberta'))[1].x,8);
});
test('abas altas cabem na tela; sem espaço ou por escolha, a ilha vira o painel',()=>{
  const p=limpo(ambiente({aba:'whatsapp',H:768}).formaCaixaBarra('aberta'));assert(p[1].y+p[1].h<=760);assert.equal(p[1].w,1160);
  assert.equal(ambiente({topo:600}).barraSai(),false);assert.equal(ambiente({aoAbrir:'vira'}).barraSai(),false);
});
test('sino, pesquisa e bandeja descem em caixinha com a ilha parada; em "Vira o painel" continua como antes',()=>{
  const c=ambiente(),cl=n=>{c.ilha.classList.contains=k=>k===n;};
  cl('notificando');assert.equal(c.caixaBarraAberta(),'notificando');
  c.ilha.style.setProperty('--caixa-x','-40px');c.ilha.style.setProperty('--caixa-h','300px');
  assert.deepEqual(limpo(c.formaCaixaBarra('notificando')),[{x:760,y:10,w:400,h:44,r:22},{x:720,y:62,w:480,h:300,r:26}]);
  cl('avisando');assert.equal(c.caixaBarraAberta(),null);
  c.config.aoAbrir='vira';cl('notificando');assert.equal(c.caixaBarraAberta(),null);
});
