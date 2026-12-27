// Teste de lógica sem Windows/browser: roda as funções reais de app.js com geometria e ponte simuladas.
const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const src = fs.readFileSync(require('node:path').join(__dirname, '../interface/app.js'), 'utf8');
const css = fs.readFileSync(require('node:path').join(__dirname, '../interface/estilo.css'), 'utf8');
function bloco(inicio, fim) {
  const a = src.indexOf(inicio), b = src.indexOf(fim, a);
  assert(a >= 0 && b > a);
  return src.slice(a, b);
}
function ambiente({ casa = 'topo', altura = 1080, aba = 'inicio', dpi = 1 } = {}) {
  const mensagens = [], classes = new Set(['fechada']), props = {}, timers = new Map(), events = {}; let timerId = 0;
  const cima = casa === 'baixo';
  const b = { cima, cx: 960, iy: 0, ib: 40 }; // barra do Windows mantida na base
  const ir = { left: 0, top: cima ? altura - b.ib - 44 : b.iy, width: 1920, height: 44 }; ir.bottom = ir.top + 44;
  const style = {
    height: '',
    setProperty: (k,v) => props[k] = v,
    getPropertyValue: k => props[k] || ''
  };
  const painel = { hidden: true, style:{setProperty(){},removeProperty(){}}, addEventListener: (k, v) => { events[k] = v; }, getBoundingClientRect() {
    const h = parseFloat(props['--caixa-h']) || 580;
    return { left: parseFloat(props['--caixa-x']) || 320, top: cima ? ir.top - h : ir.top + 44, width: 960, height: h };
  } };
  const ilha = { style, getBoundingClientRect: () => ir, classList: {
    contains: k => classes.has(k), add: (...ks) => ks.forEach(k => classes.add(k)), remove: (...ks) => ks.forEach(k => classes.delete(k))
  } };
  const ctx = vm.createContext({
    configCarregada:true,info:{blurDisponivel:true},modeloVisivel:()=>({blur:60,fundo:40,alt:44}),
    fechadaParada:()=>!ctx.aberta&&!ctx.buscando&&!ctx.bandejando&&!ctx.notificando&&!ctx.calendariando&&!classes.has('fechando'),
    config: { aba, formato: 'barra' }, window: { innerHeight: altura, innerWidth: 1920, devicePixelRatio: dpi, chrome: { webview: {postMessage: m => mensagens.push(JSON.parse(m))} } },
    dentroDoApp: true, ultimaForma: '', ilha, painel, document: { querySelector: () => painel },
    formato: ()=>'barra', baseLugar: () => b, alturaPilula:()=>44,
    autoEscondida:false, buscando:false, popAberto:false, bandejando:false, notificando:false, avisando:false, lembrando:false, aberta:false,
    animTimer:null, animando:false, confirmando:null, seletorAberto:false, tempoAberto:false, mostrandoCompleta:false,
    miniAberta:false, aplicarLugar(){}, $:()=>({hidden:true}), soltarOlhos(){}, jgCor(){}, esconderPop(){}, fecharMenu(){},
    setTimeout: f => { const id=++timerId; timers.set(id,f); return id; }, clearTimeout: id => timers.delete(id),
    getComputedStyle:()=>({clipPath:"none"}), marcarAnimando(){}, completaNoClique(){}, cenaTeste:"",pintarCena(){}, desenharAbas(){}, desenharConteudo(){}, pedirDados(){}, marcarConversaAtualVista(){}, astAtualizarFixa(){},
    medirEnviar(){ ctx.enviar({tipo:'forma', partes:[{x:0,y:ir.top,w:1920,h:44,r:0}, {x:900,y:100,w:60,h:40,r:14}]}); },
    requestAnimationFrame(){ throw Error('Não deve esperar um quadro para liberar a forma da Barra'); }
  });
  vm.runInContext(require('./sem-dock.cjs')+bloco('  function enviar(o)', '  var $ =') + bloco('  // 0.18: em todos os formatos', '  new MutationObserver') + bloco('  function larguraAberta()', "  ilha.addEventListener('transitionend'") + bloco('  var aberta = false, calendarioDesenho', '  // ---------- 0.8: arrastar') + bloco('  function blurVisivel(', '  new MutationObserver(atualizarBlurBarra)'), ctx);
  return {ctx, mensagens, props, painel, classes, ir, timers, events, ilha};
}
test('o painel desce separado da barra, com a mesma animação dos outros formatos', () => {
  assert.match(css, /body\.painel-solto \.ilha\.aberta \.painel \{[^}]*top: calc\(100% \+ 10px\)[^}]*animation: painel-solto-abre/);
  assert.match(css, /body\.painel-solto\.para-cima \.ilha\.aberta \.painel \{ top: auto; bottom: calc\(100% \+ 10px\)/);
  assert.match(css, /body\.painel-solto\.f-barra \.ilha\.aberta \{ border-radius: 0; \}/);
});
for (const opts of [{}, {casa:'baixo',dpi:1.25}, {altura:768,aba:'musica'}, {casa:'baixo',altura:768,aba:'whatsapp',dpi:1.5}]) {
  test('forma final já na primeira mensagem: '+JSON.stringify(opts), () => {
    const {ctx,mensagens,props,painel,classes,ir}=ambiente(opts);
    ctx.abrir(opts.aba); // 0.22.7: sem pedir uma aba, abre no Início
    assert(classes.has('aberta')); assert(!classes.has('fechada')); assert(!painel.hidden);
    const h=parseFloat(props['--caixa-h']), dpi=opts.dpi||1;
    const esperado=opts.aba ? Math.min(880, (opts.altura||1080)-44-(opts.casa==='baixo'?40:0)-18) : 550;
    assert.equal(h, esperado);
    const forma=mensagens.find(m=>m.tipo==='forma');
    assert.equal(forma.partes[0].h, Math.ceil(44*dpi));
    assert.equal(forma.partes[1].h, Math.ceil(h*dpi));
    assert.equal(forma.partes[1].y, Math.floor((opts.casa==='baixo'?ir.top-10-h:ir.top+54)*dpi));
    assert.equal(forma.partes[1].w, Math.ceil((opts.aba?1160:960)*dpi));
    assert.equal(forma.partes.length,3); // menu/parte extra preservada
    assert.equal(mensagens[1].tipo,'painel');
  });
}
test('mudança para uma aba alta envia imediatamente nova altura', () => {
  const {ctx,mensagens,props}=ambiente();
  ctx.abrir(); ctx.config.aba='musica'; ctx.ajustarAltura();
  assert.equal(props['--caixa-h'],'880px');
  assert.equal(mensagens.filter(m=>m.tipo==='forma').at(-1).partes[1].h,880);
});

test('recolhe no topo e na base mantendo a geometria até o último quadro', () => {
  for (const casa of ['topo','baixo']) {
    const {ctx,mensagens,painel,classes,timers,events,props}=ambiente({casa});
    ctx.abrir(); const h=props['--caixa-h'];
    ctx.fechar();
    assert.equal(ctx.aberta,false); assert(classes.has('aberta')); assert(classes.has('barra-recolhendo')); assert(!painel.hidden);
    assert.equal(props['--caixa-h'],h);
    assert(classes.has('blur-recolhendo'));
    const blur=mensagens.findIndex(x=>x.tipo==='blurBarra'&&x.ligado);
    const fechou=mensagens.findIndex(x=>x.tipo==='painel'&&!x.aberto);
    assert(blur>fechou,'prepara o blur na própria animação, após fechar o painel nativo');
    assert.equal(mensagens[blur].w,1920);
    assert.deepEqual(mensagens.filter(x=>x.tipo==='painel').map(x=>x.aberto),[true,false]);
    assert.equal(mensagens.filter(x=>x.tipo==='forma').at(-1).partes[1].h,550);
    events.animationend({target:painel,animationName:'barra-painel-volta-solto'});
    assert(painel.hidden); assert(classes.has('fechada')); assert(!classes.has('aberta')); assert(!classes.has('barra-recolhendo')); assert(!classes.has('blur-recolhendo')); assert.equal(timers.size,0);
  }
  assert.match(css,/animation: barra-painel-volta-solto \.22s ease-in both/);
});
test('reabrir rapidamente cancela o recolhimento anterior', () => {
  const {ctx,painel,classes,timers}=ambiente(); ctx.abrir(); ctx.fechar();
  ctx.abrir('musica'); assert.equal(timers.size,0);
  assert(ctx.aberta && classes.has('aberta') && !classes.has('barra-recolhendo') && !classes.has('blur-recolhendo') && !painel.hidden);
  ctx.atualizarBlurBarra();assert.equal(ctx.estadoBlurBarra(),null);
});
test('temporizador de fallback libera a Region no fim mesmo sem animationend', () => {
  const {ctx,painel,classes,timers}=ambiente(); ctx.abrir(); ctx.fechar();
  [...timers.values()][0](); assert(painel.hidden); assert(classes.has('fechada'));
});
