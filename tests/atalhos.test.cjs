// Funções reais da interface em VM. O DOM simulado não substitui WebView2 nem teste visual.
const {test} = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const src = fs.readFileSync(path.join(__dirname, '../interface/app.js'), 'utf8').replace(/\r\n/g, '\n');
function bloco(a,b) {
  const i=src.indexOf(a), j=src.indexOf(b,i);
  assert(i>=0 && j>i,a);
  return src.slice(i,j);
}
const fontes = {
  spotify:['musica','fonteMusica'], ytmusic:['musica','fonteMusica'],
  whatsapp:['whatsapp','fonteConversa'], discord:['whatsapp','fonteConversa'],
  teams:['whatsapp','fonteConversa'], slack:['whatsapp','fonteConversa'],
  copiados:['prateleira','pratSub'], arquivos:['prateleira','pratSub']
};
function node() {
  const classes=new Set(), attrs={}, props={}, filhos=[];
  let html='', badge=null;
  const n={hidden:false,dataset:{},attrs,props,classes,children:filhos,
    style:{setProperty:(k,v)=>props[k]=v},
    classList:{toggle:(k,b)=>b?classes.add(k):classes.delete(k),contains:k=>classes.has(k)},
    setAttribute:(k,v)=>attrs[k]=v,appendChild:x=>filhos.push(x),
    addEventListener:(k,f)=>n[k]=f,
    querySelector:s=>s==='.atalho-num'?badge:filhos.find(x=>s==='[data-peca="'+x.dataset.peca+'"]')||null};
  Object.defineProperty(n,'innerHTML',{get:()=>html,set:x=>{html=x;if(x.includes('class="atalho-num"')) {badge=node();badge.hidden=true;}}});
  return n;
}
function ambiente(config={}) {
  const p=node(), extras={}, aberturas=[], salvamentos=[];
  const $=s=>{
    if(s==='#pilula')return p;
    const sel=s.replace(/^#pilula /,'');
    if(sel.startsWith('[data-peca=')) {
      const x=p.querySelector(sel); if(x)return x;
    }
    return extras[s]??=node();
  };
  const ctx=vm.createContext({config,$,svg:n=>'<svg>'+n+'</svg>',
    document:{createElement:()=>node(),querySelector:$,body:node()},
    configCarregada:false,mostrandoCompleta:false,
    interacoesPendentes:()=>[],ilha:node(),formato:()=>ctx.forma||'ilha',gradMusica:()=>'lado',aplicarTom(){},ajustarPilula(){},
    abrir:a=>{ctx.config.aba=a;aberturas.push(a);},
    salvar:()=>salvamentos.push(JSON.parse(JSON.stringify(ctx.config)))});
  vm.runInContext(require('./sem-dock.cjs')+bloco('  var SUBS =','  // ---------- cor de destaque')+
    bloco('  var PECAS =','  // ---------- 0.14.5')+
    bloco('  var ZONAS =','  // ---------- relógio')+
    bloco('  var toastFila =','  // os apps que já mandaram notificação')+
    bloco("  $('#pilula').addEventListener('click', function (e) {\n    if (e.target.closest('[data-item]'))",'  function desenharApps()'),ctx);
  ctx.modeloVisivel=()=>ctx.modelos()[ctx.config.modelo];
  return {ctx,p,$,aberturas,salvamentos,peca:id=>p.querySelector('[data-peca="atalho-'+id+'"]')};
}
const json=x=>JSON.parse(JSON.stringify(x));
test('cria uma peça por subaba, sem duplicar, e somente mensageiros têm badge',()=>{
  const {ctx,p,peca}=ambiente();
  assert.equal(p.children.length,Object.keys(fontes).length);
  ctx.criarAtalhosSub();
  assert.equal(p.children.length,Object.keys(fontes).length);
  for(const [id,[aba]] of Object.entries(fontes)){
    const b=peca(id);
    assert.equal(b.type,'button');assert.equal(b.dataset.atalhoSub,'atalho-'+id);
    assert.equal(!!b.querySelector('.atalho-num'),aba==='whatsapp');
    assert(b.attrs['aria-label'].startsWith('Abrir '));
  }
});
test('migração preserva escolha, ordem e medidas; atalhos novos desligados nos dois modelos',()=>{
  const antes={pecas:[{id:'sino',on:false},{id:'hora',on:true},{id:'apps',on:true}],alt:51,ico:36};
  const {ctx}=ambiente({modelo:'completa',modelos:{completa:json(antes),compacta:{pecas:[{id:'data',on:true}]}}});
  const m=ctx.modelos();assert.equal(m.completa.alt,51);assert.equal(m.completa.ico,36);
  assert.deepEqual(json(m.completa.pecas.slice(0,3)),antes.pecas);
  for(const modelo of [m.compacta,m.completa,ctx.modeloPadrao('compacta'),ctx.modeloPadrao('completa')]) {
    const atalhos=modelo.pecas.filter(p=>p.id.startsWith('atalho-'));
    assert.equal(atalhos.length,Object.keys(fontes).length);assert(atalhos.every(p=>!p.on));
  }
  const d=m.completa.pecas.find(p=>p.id==='atalho-discord');d.on=true;
  m.completa.pecas.unshift(m.completa.pecas.splice(m.completa.pecas.indexOf(d),1)[0]);
  assert.equal(ctx.modelos().completa.pecas[0].id,'atalho-discord');
  assert(!ctx.modelos().compacta.pecas.find(p=>p.id==='atalho-discord').on);
  const nova=ambiente(json(ctx.config));assert(nova.ctx.modelos().completa.pecas[0].on);
});
test('as peças respeitam ordem, formato, zonas, modelo e visibilidade da subaba',()=>{
  const {ctx,peca}=ambiente({modelo:'completa'});
  const m=ctx.modelos().completa; const d=m.pecas.find(p=>p.id==='atalho-discord');
  d.on=true; m.pecas.unshift(m.pecas.splice(m.pecas.indexOf(d),1)[0]);
  const b=peca('discord');
  for(const f of ['ilha','integrada','barra']){
    ctx.forma=f;ctx.aplicarPecas();assert(!b.hidden);assert(!b.classes.has('peca-off'));
    assert.equal(b.props['--o'],f==='barra'?201:1);
  }
  for(const [zona,esperado] of [['e',1],['m',201],['d',401]]){
    ctx.config.barraZonas={'atalho-discord':zona};ctx.aplicarPecas();assert.equal(b.props['--o'],esperado);
  }
  ctx.config.subOff=['discord'];ctx.aplicarPecas();assert(b.hidden&&d.on);
  ctx.config.subOff=[];ctx.aplicarPecas();assert(!b.hidden);
  ctx.config.abasOff=['whatsapp'];ctx.aplicarPecas();assert(b.hidden&&d.on);
  ctx.config.abasOff=[];ctx.config.modelo='compacta';ctx.aplicarPecas();assert(b.classes.has('peca-off'));
  ctx.config.modelo='completa';ctx.aplicarPecas();assert(!b.classes.has('peca-off'));
});
test('clique no atalho encaminha diretamente cada fonte, respeitando abas desativadas',()=>{
  const {ctx,p,peca,aberturas}=ambiente();
  for(const [id,[aba,chave]] of Object.entries(fontes)){
    const n=peca(id);let consumido=false;
    p.click({target:{closest:s=>s==='[data-atalho-sub]'?n:null},stopPropagation:()=>consumido=true});
    assert(consumido);assert.equal(aberturas.at(-1),aba);assert.equal(ctx.config[chave],id);
  }
  ctx.config.subOff=['spotify'];assert.equal(ctx.abrirAtalhoSub('atalho-spotify'),false);
  ctx.config.abasOff=['prateleira'];assert.equal(ctx.abrirAtalhoSub('atalho-arquivos'),false);
  assert.equal(ctx.abrirAtalhoSub('atalho-inexistente'),false);
  assert.equal(aberturas.length,Object.keys(fontes).length);
});
const aviso=(id,site,app=site)=>({id,site,app});
function contagem(peca,fonte){const b=peca(fonte).querySelector('.atalho-num');return b.hidden?0:b.textContent;}
test('badge usa somente avisos novos da fonte correta, sem misturar os apps nem ignorar filtros',()=>{
  const {ctx,peca,$}=ambiente({vistoAte:10,ocultas:[16],limpoAte:5,notifApps:{'Slack':'bloq'}});
  ctx.avisosTodos=[
    aviso(3,'whatsapp'),aviso(10,'whatsapp'),aviso(11,'whatsapp'),aviso(12,'discord'),
    {id:13,aumid:'site:discord',app:'Discord'},aviso(14,'teams'),aviso(15,'slack','Slack'),
    aviso(16,'teams'),{id:17,aumid:'outro',app:'Discord'},
    {id:18,whatsapp:true,app:'WhatsApp'},aviso(19,'spotify')
  ];
  ctx.desenharSino();
  assert.equal(contagem(peca,'whatsapp'),2);assert.equal(contagem(peca,'discord'),2);
  assert.equal(contagem(peca,'teams'),1);assert.equal(contagem(peca,'slack'),0);
  assert.equal($('#sino-num').textContent,7);assert(peca('discord').attrs['aria-label'].includes('2 notificações novas'));
  ctx.config.notifApps={};ctx.desenharSino();assert.equal(contagem(peca,'slack'),1);
});
test('visitar um mensageiro marca só o seu badge; sincroniza via config e reaparece com mensagem nova',()=>{
  const a=ambiente({aba:'whatsapp',fonteConversa:'discord'}),b=ambiente();
  const lista=[aviso(101,'discord'),aviso(102,'whatsapp'),aviso(103,'discord')];
  a.ctx.avisosTodos=lista;a.ctx.desenharSino();a.ctx.marcarConversaAtualVista();
  assert.equal(contagem(a.peca,'discord'),0);assert.equal(contagem(a.peca,'whatsapp'),1);
  assert.equal(a.ctx.naoLidas(),3);assert.equal(a.salvamentos.length,1);
  b.ctx.config=json(a.salvamentos[0]);b.ctx.avisosTodos=lista;b.ctx.desenharSino();
  assert.equal(contagem(b.peca,'discord'),0);assert.equal(contagem(b.peca,'whatsapp'),1);
  for(const x of [a,b]) {
    x.ctx.avisosTodos=lista.concat(aviso(104,'discord'));x.ctx.desenharSino();
    assert.equal(contagem(x.peca,'discord'),1);
    x.ctx.config.vistoAte=104;x.ctx.desenharSino();
    assert.equal(contagem(x.peca,'discord'),0);assert.equal(contagem(x.peca,'whatsapp'),0);
  }
});
test('limpeza geral, bloqueio e limite visual 99+ seguem o sino',()=>{
  const {ctx,peca}=ambiente({aba:'whatsapp',fonteConversa:'teams',subOff:['teams']});
  ctx.avisosTodos=Array.from({length:105},(_,i)=>aviso(i+1,'teams','Teams'));
  ctx.desenharSino();assert.equal(contagem(peca,'teams'),'99+');
  ctx.marcarConversaAtualVista();assert.equal(contagem(peca,'teams'),'99+');
  ctx.config.limpoAte=105;ctx.desenharSino();assert.equal(contagem(peca,'teams'),0);
  ctx.avisosTodos.push(aviso(106,'teams','Teams'));ctx.desenharSino();assert.equal(contagem(peca,'teams'),1);
  ctx.config.notifApps={Teams:'bloq'};ctx.desenharSino();assert.equal(contagem(peca,'teams'),0);
});
