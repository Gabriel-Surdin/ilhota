// Exercita funções e tratadores reais da interface em VM; não substitui teste visual/WebView2.
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const vm=require('node:vm');
const path=require('node:path');
const src=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8').replace(/\r\n/g, '\n');
const css=fs.readFileSync(path.join(__dirname,'../interface/estilo.css'),'utf8');
const html=fs.readFileSync(path.join(__dirname,'../interface/index.html'),'utf8');
function bloco(i,f){const a=src.indexOf(i),b=src.indexOf(f,a);assert(a>=0&&b>a,i);return src.slice(a,b);}
function el(){const classes=new Set(),attrs={};return {hidden:true,innerHTML:'',attrs,classes,classList:{add:(...a)=>a.forEach(x=>classes.add(x)),remove:(...a)=>a.forEach(x=>classes.delete(x)),contains:x=>classes.has(x)},setAttribute:(k,v)=>attrs[k]=v,addEventListener(k,f){this[k]=f;}};}
test('data abre calendário próprio; segunda vez fecha; navegação permanece na caixa',()=>{
  const els={},$=s=>els[s]??=el(),messages=[],classes=el().classList;
  const ctx=vm.createContext({$: $, ilha:{classList:classes,style:{}}, calendariando:false,calendarioDesenho:'',calSel:null,calDesloc:0,
    formato:()=>'barra',autoEscondida:false,prepararCaixa(){},calendario9:()=>'<div>calendário</div>',infoSel:()=>'',posicionarCaixaBarra(){},medirEnviar(){},pedirAgenda(){},enviar:o=>messages.push(o)});
  vm.runInContext(require('./sem-dock.cjs')+bloco('  function desenharCalendarioCaixa()', '  function diaHtml()'),ctx);
  ctx.abrirCalendario();
  assert(ctx.calendariando);assert(!$('#calendario-caixa').hidden);assert(classes.contains('calendariando'));assert.equal($('[data-peca="data"]').attrs['aria-expanded'],'true');
  $('#calendario-caixa').click({target:{closest:s=>s==='[data-cal]'?{dataset:{cal:'1'}}:null}});
  assert.equal(ctx.calDesloc,1);assert(ctx.calendariando);
  ctx.fecharCalendario();assert(!ctx.calendariando);assert($('#calendario-caixa').hidden);assert(classes.contains('fechada'));assert.equal(messages.at(-1).aberto,false);
});
test('caixa da data se ancora junto à data e cabe num monitor de 768px em cima e embaixo',()=>{
  for(const cima of [false,true]){
    const props={},classes=el().classList;classes.add('calendariando');
    const ref={getBoundingClientRect:()=>({left:1209,width:80}),classList:{contains:()=>false},offsetWidth:80};
    const ctx=vm.createContext({formato:()=>'barra',config:{},ilha:{classList:classes,style:{height:'390px',getPropertyValue:k=>props[k],setProperty:(k,v)=>props[k]=v}},window:{innerWidth:1280,innerHeight:768},document:{body:{classList:{toggle(){}}},querySelector:()=>ref},baseLugar:()=>({cima,iy:0,ib:40}),alturaPilula:()=>44});
    vm.runInContext(require('./sem-dock.cjs')+bloco('  function barraSai()', '  new MutationObserver'),ctx);ctx.posicionarCaixaBarra();
    assert.equal(props['--caixa-x'],'912px');assert.equal(props['--caixa-h'],'390px');
  }
});
test('painel aberto: espaço vazio recolhe, controles continuam recebendo cliques',()=>{
  let handler,fechos=0,consumidos=0;
  const ctx=vm.createContext({document:{body:{classList:{toggle(){}}},addEventListener:(k,f,capture)=>{assert.equal(k,'click');assert(capture);handler=f;}},aberta:true,barraSai:()=>true,fechar:()=>fechos++});
  vm.runInContext(require('./sem-dock.cjs')+bloco("  document.addEventListener('click', function (e) {\n    if (aberta && barraSai()", '  // ---------- pílula: olhinhos'),ctx);
  const click=interativo=>handler({target:{closest:s=>s==='#pilula'||interativo},preventDefault:()=>consumidos++,stopImmediatePropagation:()=>consumidos++});
  click(true);assert.equal(fechos,0);assert.equal(consumidos,0);
  click(false);assert.equal(fechos,1);assert.equal(consumidos,2);
  ctx.aberta=false;click(false);assert.equal(fechos,1);
});
test('app externo recolhe e só depois alterna/abre; grupo mostra miniaturas',()=>{
  let handler;const calls=[];
  const ctx=vm.createContext({document:{body:{classList:{toggle(){}}},addEventListener:(k,f)=>handler=f},config:{aba:'inicio'},seguraCompleta:false,ignorarClique:false,miniAberta:false,aberta:true,barraSai:()=>true,formato:()=>'barra',buscando:false,notificando:false,bandejando:false,calendariando:false,fechar:()=>calls.push('fechar'),enviar:o=>calls.push(o.tipo),mostrarMiniaturas:()=>calls.push('miniaturas')});
  vm.runInContext(require('./sem-dock.cjs')+bloco("  document.addEventListener('click', function (e) {\n    var b = e.target.closest('[data-item]');", "  document.addEventListener('auxclick'"),ctx);
  const click=dataset=>handler({target:{closest:()=>({dataset,closest:()=>true})},stopPropagation(){}});
  click({janela:'a',janelas:'a'});click({app:'b'});click({janelas:'a,b'}); // o painel continua aberto
  ctx.config.aba='musica';click({janelas:'a,b'}); // o site taparia a lista: fecha antes
  ctx.aberta=false;ctx.notificando=true;click({janelas:'a,b'});
  assert.deepEqual(calls,['fechar','janela','fechar','abrirApp','miniaturas','fechar','miniaturas','fechar','miniaturas']);assert.equal(ctx.seguraCompleta,false);
});
test('estado visual distingue fechado, aberto, minimizado e primeiro plano',()=>{
  const ctx=vm.createContext({esc:String,svg:()=>''});
  vm.runInContext(require('./sem-dock.cjs')+bloco('  function itemHtml(', "  document.addEventListener('click'"),ctx);
  const item=janelas=>ctx.itemHtml({id:'app',nome:'App',fixo:true,janelas},'app-aberto');
  assert.match(item([]),/class="app-aberto fechado"/);
  assert.match(item([{id:'1'}]),/class="app-aberto aberto"/);
  assert.match(item([{id:'1',min:true,frente:true}]),/class="app-aberto aberto min"/);
  assert.match(item([{id:'1',frente:true}]),/class="app-aberto aberto frente"/);
});
test('formato Barra é fixo mesmo se a configuração anterior continha posição solta',()=>{
  let guardou=0,modo=0,mediu=0;
  const ctx=vm.createContext({config:{formato:'barra',casaIlha:'baixo',lugares:{'0:1920':{solta:true,x:.2,y:.4}}},window:{screenX:0,innerWidth:1920},salvar:()=>guardou++,aplicarModo:()=>modo++,medirEnviar:()=>mediu++,aplicarLugar(){}});
  vm.runInContext(require('./sem-dock.cjs')+bloco('  function chaveTela()', '  // centro da pílula')+bloco('  function pousar(novo)', '  function voltarParaCasa'),ctx);
  assert.equal(ctx.formato(),'barra');assert.equal(ctx.lugarAtual().solta,false);
  ctx.pousar({casa:'topo',solta:false});assert.equal(ctx.lugarAtual().casa,'topo');assert.equal(guardou,1);assert.equal(modo,1);
  ctx.pousar({casa:'baixo',solta:true,x:.1,y:.1});assert.equal(ctx.lugarAtual().casa,'topo');assert.equal(guardou,1);assert.equal(mediu,2);
  ctx.config.formato='integrada';ctx.config.lugares['0:1920'].solta=true;assert.equal(ctx.formato(),'ilha');
});
test('pesquisa, bandeja e sino alternam e têm os respectivos controles de recolher',()=>{
  const nodes={},$=s=>nodes[s]??=el(),chamadas=[];
  const ctx=vm.createContext({$,formato:()=>'barra',buscando:false,calendariando:false,notificando:false,bandejando:false,
    abrirBusca:()=>{ctx.buscando=true;chamadas.push('busca+');},fecharBusca:()=>{ctx.buscando=false;chamadas.push('busca-');},abrirCalendario:()=>{ctx.calendariando=true;chamadas.push('cal+');},fecharCalendario:()=>{ctx.calendariando=false;chamadas.push('cal-');},
    abrirNotifs:()=>{ctx.notificando=true;chamadas.push('sino+');},fecharNotifs:()=>{ctx.notificando=false;chamadas.push('sino-');},abrirBandeja:()=>{ctx.bandejando=true;chamadas.push('band+');},fecharBandeja:()=>{ctx.bandejando=false;chamadas.push('band-');}});
  vm.runInContext(require('./sem-dock.cjs')+bloco("  $('#pilula').addEventListener('click', function (e) {\n    if (e.target.closest('[data-item]'))", '  function desenharApps()')+bloco("  $('#sino').addEventListener('click'", "  $('#notifs-lista').addEventListener")+bloco("  $('#bandeja-btn').addEventListener('click'", "  $('#bandeja-lista').addEventListener"),ctx);
  const evt=sel=>({target:{closest:q=>q===sel},stopPropagation(){}});
  for(const sel of ['[data-peca="olhos"]','[data-peca="data"]']){$('#pilula').click(evt(sel));$('#pilula').click(evt(sel));}
  for(const sel of ['#sino','#bandeja-btn']){$(sel).click(evt(sel));$(sel).click(evt(sel));}
  assert.deepEqual(chamadas,['busca+','busca-','cal+','cal-','sino+','sino-','band+','band-']);
  assert.match(html,/id="busca-recolher"/);assert.match(html,/id="notifs-recolher"[^>]+><span data-icone="sino"/);assert.match(html,/id="bandeja-recolher"[^>]+><span data-icone="bandeja"/);
  assert.match(css,/body\.para-cima #bandeja-btn > span, \.ilha\.bandejando #bandeja-btn > span/);
});
function ambienteMidia(){
  const aberturas=[],mensagens=[],desenhos=[];const nodes={},$=s=>nodes[s]??=el();
  const ctx=vm.createContext({$,arrastando:false,midia:null,config:{aba:'inicio'},abaLigada:()=>true,subLigada:()=>true,abrir:x=>aberturas.push(x),
    aberta:true,popAberto:false,midiaSegurarAte:0,enviar:x=>mensagens.push(x),posAgora:m=>m.pos,desenharPilulaMidia:()=>desenhos.push('pilula'),desenharConteudo:()=>desenhos.push('inicio'),tiqueTempo:()=>desenhos.push('tempo'),mmss:()=>''});
  vm.runInContext(require('./sem-dock.cjs')+bloco('  var arrastandoTempo = false, midiaRedesenhar', '  function posDaBarra'),ctx);return {ctx,aberturas,mensagens,desenhos};
}
test('clique em mídia distingue Spotify externo de Spotify e YT internos, respeita subaba desligada',()=>{
  const {ctx,aberturas}=ambienteMidia();
  for(const m of [{tem:true,fonte:'Spotify'},{tem:true,fonte:'Spotify',siteInterno:'spotify'},{tem:true,siteInterno:'ytmusic'},{tem:true,fonte:'Edge'}]){ctx.midia=m;ctx.abrirMusicaPelaPilula();}
  ctx.midia={tem:true,siteInterno:'spotify'};ctx.subLigada=()=>false;ctx.abrirMusicaPelaPilula();
  assert.deepEqual(aberturas,['inicio','musica','musica','inicio','inicio']);
  assert.equal(ctx.config.fonteMusica,'ytmusic');
});
test('um comando não inverte o estado local; ambos os monitores recebem a mesma amostra e rejeitam estado antigo',()=>{
  const a=ambienteMidia(),b=ambienteMidia();
  const m={tem:true,tocando:true,sequencia:1,amostra:1234,titulo:'Música',pos:20,dur:100,siteInterno:'spotify'};
  a.ctx.receberMidia({...m});b.ctx.receberMidia({...m});a.ctx.comandarMidia('tocar');
  assert(a.ctx.midia.tocando&&b.ctx.midia.tocando);assert.equal(a.mensagens[0].c,'tocar');assert.equal(a.ctx.midia.recebido,b.ctx.midia.recebido);
  const n={...m,tocando:false,sequencia:2,amostra:2345};
  a.ctx.receberMidia({...n});b.ctx.receberMidia({...n});a.ctx.receberMidia({...m});
  assert(!a.ctx.midia.tocando&&!b.ctx.midia.tocando);assert.equal(a.ctx.midia.recebido,2345);
  assert.deepEqual(a.desenhos.filter(x=>x!=='tempo'),['pilula','inicio','pilula','inicio']);
});
test('durante seek, atualiza as barrinhas da pílula mas não reconstrói o cartão até soltar',()=>{
  const {ctx,desenhos}=ambienteMidia();
  ctx.receberMidia({tem:true,sequencia:1,tocando:true});desenhos.length=0;ctx.arrastandoTempo=true;
  ctx.receberMidia({tem:true,sequencia:2,tocando:false});assert.deepEqual(desenhos,['pilula']);assert(ctx.midiaRedesenhar);assert.equal(ctx.midia.tocando,false);
  ctx.arrastandoTempo=false;ctx.receberMidia({tem:true,sequencia:3,tocando:false});assert.deepEqual(desenhos,['pilula','inicio','tempo']);assert(!ctx.midiaRedesenhar);
});
test('image callbacks antigos não substituem a cor da capa atual',()=>{
  const imgs=[],aplicadas=[];
  const ctx=vm.createContext({Image:function(){imgs.push(this);},aplicarCorCapa:()=>aplicadas.push(ctx.corCapa),document:{createElement:()=>({getContext:()=>({drawImage(){},getImageData:()=>({data:new Uint8Array(24*24*4).fill(180)})})})}});
  vm.runInContext(require('./sem-dock.cjs')+bloco("  var corCapaChave = '', corCapa = null, corCapa2 = null;", '  function aplicarCorCapa()'),ctx);
  ctx.calcularCorCapa('capa-A');ctx.calcularCorCapa('capa-B');imgs[1].onload();const atual=ctx.corCapa;
  imgs[0].onerror();imgs[0].onload();assert.strictEqual(ctx.corCapa,atual);assert(atual!==null);assert.equal(aplicadas.length,3);
});
