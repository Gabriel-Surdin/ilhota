// 0.37: os mesmos itens na ilha e na dock; bateria dividida por aparelho.
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const js=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8').replace(/\r\n/g,'\n'),corte=(a,b)=>{const i=js.indexOf(a),f=js.indexOf(b,i);assert(i>=0&&f>i,a);return js.slice(i,f);};
function amb(config){
  const ctx=vm.createContext({config,configCarregada:true,atalhoSub:id=>/^atalho-/.test(id)?{id}:null,ATALHOS_SUB:[{id:'atalho-discord',icone:'discord',nome:'Discord'}],salvar(){},esc:x=>x,svg:n=>'<'+n+'>',est:{baterias:null}});
  vm.runInContext(corte('  var PECAS =','  // ---------- 0.14.5')+corte('  var DOCK_PECAS =','  function dockBase()')+corte('  function dockNasce(','  function naDock(')+corte('  function dockLeva(','  function dockNasce(')+corte('  var BAT_TIPOS','  function pecaAVista(')+corte('  function batIcone(','  function redeIcone(')+
    'var dockExtra={midia:1,jogo:1,solta:1,"atalho-discord":1};',ctx);return ctx;
}
const P=(c,id)=>c.modelos().completa.pecas.find(x=>x.id===id);
test('todo item da dock existe na ilha e todo item da ilha existe na dock',()=>{
  const c=amb({}),ilha=c.PECAS.map(p=>p[0]),dock=c.DOCK_PECAS.map(p=>p[0]);
  assert.deepEqual([...dock].filter(x=>!ilha.includes(x)),['busca','relogio']); // os olhinhos e a hora com a data
  assert.deepEqual([...ilha].filter(x=>!dock.includes(x)),['hora','data']);
});
test('quem já usa a dock não vê nada voltar sozinho para a ilha',()=>{
  const c=amb({dock:{on:true,pecas:[{id:'sino',on:false},{id:'apps',on:true}]}});
  for(const id of ['sino','apps','hora','data','bandeja','volume','bateria'])assert(!c.pecaNaIlha(P(c,id)),id);
});
test('ligar na ilha tira da dock só o que é um elemento único; ligar na dock traz de volta',()=>{
  const c=amb({dock:{on:true}});
  c.trocarPecaIlha(P(c,'sino'));assert(c.pecaNaIlha(P(c,'sino')));assert(!c.dockTem('sino'));
  c.trocarPecaDock('sino');assert(c.dockTem('sino'));assert(!c.pecaNaIlha(P(c,'sino')));
  c.trocarPecaIlha(P(c,'bateria'));assert(c.pecaNaIlha(P(c,'bateria')));assert(c.dockTem('bateria'));
  c.trocarPecaIlha(P(c,'volume'));assert(c.pecaNaIlha(P(c,'volume')));c.trocarPecaIlha(P(c,'volume'));assert(!c.pecaNaIlha(P(c,'volume')));assert(!P(c,'volume').on);
  c.trocarPecaDock('midia');assert(!c.pecaNaIlha(P(c,'midia')));c.trocarPecaIlha(P(c,'midia'));assert(c.pecaNaIlha(P(c,'midia')));assert(!c.dockTem('midia'));
});
test('restaurar os itens da ilha devolve os apps à dock',()=>{const c=amb({dock:{on:true}});c.trocarPecaIlha(P(c,'apps'));assert(!c.dockTem('apps'));c.devolverADock();assert(c.dockTem('apps'));});
test('uma bateria por aparelho, na ordem, com aviso de cor e sem os escondidos',()=>{
  const c=amb({bateriaSem:['t']});c.est.baterias=[{id:'m',nome:'Mouse',tipo:'mouse',v:24},{id:'t',nome:'Teclado',tipo:'teclado',v:90},{id:'f',nome:'Fone',tipo:'fone',v:80},{id:'x',nome:'Controle',tipo:'controle',v:100,aprox:true}];
  const h=c.bateriasHtml();assert(h.indexOf('80%')<h.indexOf('24%'));assert.match(h,/baixa" data-tipo="mouse"/);assert(!h.includes('90%'));assert(h.includes('<em>100%</em>')&&h.includes('Controle: cerca de 100%'));
  c.config.bateriaNum=false;assert(!c.bateriasHtml().includes('<em>'));
});
