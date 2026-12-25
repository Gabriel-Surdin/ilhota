// 0.22.6: menu do botão direito e dica por cima dos sites abertos na ilha (o programa abre esse pedaço na janela do site).
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const src=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8').replace(/\r\n/g,'\n');
const bloco=(a,b)=>{const i=src.indexOf(a);assert(i>=0,a);return src.slice(i,src.indexOf(b,i));};
function ambiente(k=1){
  const el=(l,t,w,h)=>({hidden:true,getBoundingClientRect:()=>({left:l,top:t,width:w,height:h,right:l+w,bottom:t+h})});
  const els={'#menu-ctx':el(100,60,220,200),'#dica':el(50,62,48,27)},msgs=[];
  const ctx=vm.createContext({window:{devicePixelRatio:k},aberta:true,$:s=>els[s],enviar:o=>msgs.push(JSON.parse(JSON.stringify(o))),MutationObserver:class{observe(){}}});
  vm.runInContext(bloco('  var ultimoRecorte','  // ---------- olhinhos seguem'),ctx);
  return {ctx,els,msgs};
}
test('menu aberto abre o pedaço dele; fechado, devolve o site inteiro; nada repetido',()=>{
  const {ctx,els,msgs}=ambiente();
  ctx.recortarSite();assert.equal(msgs.length,0);
  els['#menu-ctx'].hidden=false;ctx.recortarSite();ctx.recortarSite();
  assert.deepEqual(msgs,[{tipo:'siteRecorte',partes:[{x:99,y:59,w:222,h:202,r:14}]}]);
  els['#menu-ctx'].hidden=true;ctx.recortarSite();assert.deepEqual(msgs[1].partes,[]);
});
test('dica conta, a escala do monitor vale e a ilha fechada não recorta nada',()=>{
  const {ctx,els,msgs}=ambiente(1.5);els['#dica'].hidden=false;
  ctx.recortarSite();assert.deepEqual(msgs[0].partes,[{x:74,y:92,w:74,h:43,r:15}]);
  ctx.aberta=false;ctx.recortarSite();assert.deepEqual(msgs[1].partes,[]);
});
