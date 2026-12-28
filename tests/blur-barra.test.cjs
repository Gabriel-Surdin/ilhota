// Testes da lógica real de seleção/estado do efeito e contrato do HWND nativo.
// A aparência do Desktop Acrylic depende da composição do Windows e precisa de teste real.
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const read=p=>fs.readFileSync(path.join(__dirname,'..',p),'utf8');
const js=read('interface/app.js'),native=read('app/Ilhota/FundoBarraBlur.cs'),janela=read('app/Ilhota/Janela.cs'),cpp=read('app/Ilhota/BlurNativo/BlurNativo.cpp'),css=read('interface/estilo.css'),workflow=read('.github/workflows/build.yml');
const inicio=js.indexOf('  function blurVisivel('),fim=js.indexOf('  new MutationObserver(atualizarBlurBarra)',inicio);
assert(inicio>=0&&fim>inicio);
function ambiente(dpi=1,baixo=false){
  const classes=new Set(['fechada']),enviados=[],m={blur:60,fundo:40,conteudo:88,alt:44};
  const ret={left:0,top:baixo?796:40,width:1280,height:44};let agora=1000;
  let larg=1280;
  const ctx=vm.createContext({configCarregada:true,info:{blurDisponivel:true},formato:()=>'barra',modeloVisivel:()=>m,
    ilha:{classList:{contains:x=>classes.has(x)},getBoundingClientRect:()=>ret,
      style:{getPropertyValue:k=>k==='--larg-pilula'?larg+'px':'13px'}},autoEscondida:false,aberta:false,barraSai:()=>true,fechadaParada:()=>true,
    paraCima:()=>baixo,getComputedStyle:()=>({borderTopLeftRadius:'22px',borderBottomLeftRadius:'22px'}),
    window:{devicePixelRatio:dpi,innerWidth:1280,innerHeight:880},Date:{now:()=>agora},enviar:o=>enviados.push(JSON.parse(JSON.stringify(o)))});
  vm.runInContext(js.slice(inicio,fim),ctx);
  return {ctx,classes,enviados,m,ret,passar:n=>agora+=n,largura:n=>larg=n};
}
function trecho(a,b){
  const i=js.indexOf(a),f=js.indexOf(b,i);assert(i>=0&&f>i,a);return js.slice(i,f);
}
function ambienteAjustes(config){
  const ctx=vm.createContext({
    config, configCarregada:true, info:{blurDisponivel:true}, formato:()=>'barra',
    ATALHOS_SUB:[], atalhoSub:()=>false,
    document:{querySelector:()=>null}, salvar:()=>{}, desenharAbas:()=>{}, desenharConteudo:()=>{},
    aplicarModo:()=>{}, aplicarPecas:()=>{}, ilha:{style:{setProperty:()=>{}}}, larguraPilula:()=>1280, atualizarPrevia:()=>{}, esc:x=>String(x)
  });
  vm.runInContext(trecho('  var PECAS =','  // ---------- 0.14.5:'),ctx);
  ctx.modeloValendo=()=>ctx.modelos()[ctx.config.modelo];ctx.nomeModelo=()=>'Completa';ctx.svg=()=>'';vm.runInContext(trecho('  function cartao(','  function medidaTexto('),ctx);
  for(const [a,b] of [
    ['  function trocarChave(', '  // Modo da ilha'],
    ['  function linhaChave(', '  function telaCorDestaque('],
    ['  function medidaTexto(', '  // Prévia:'],
    ['  function deslizanteHtml(', '  var arrastando ='],
    ['  function valorMedida(', '  function ligarDeslizantes(']
  ]) vm.runInContext(trecho(a,b),ctx);
  return ctx;
}
test('migra as preferências anteriores para intensidade sem mexer na transparência',()=>{
  const cfg={modelo:'completa',tomMigrou:true,modelos:{
    compacta:{efeitoFundo:'transparencia',fundo:72,conteudo:37},
    completa:{efeitoFundo:'blur',fundo:100,conteudo:88}}};
  const ctx=ambienteAjustes(cfg), ms=ctx.modelos();
  assert.equal(ms.compacta.blur,0);assert.equal(ms.completa.blur,60);
  assert.equal(ms.compacta.fundo,72);assert.equal(ms.completa.fundo,100);
  assert.equal(ms.compacta.conteudo,37);assert.equal(ms.completa.conteudo,88);
  assert(!('efeitoFundo' in ms.completa));assert(!('efeitoFundo' in ms.compacta));
  assert.equal(ctx.modeloPadrao('completa').blur,0);
  const cfg2={tomMigrou:true,modelos:{compacta:{blur:false,fundo:23},completa:{blur:true,fundo:45}}};
  const old=ambienteAjustes(cfg2).modelos();assert.equal(old.compacta.blur,0);assert.equal(old.completa.blur,60);
  assert.equal(old.compacta.fundo,23);assert.equal(old.completa.fundo,45);
  for(const [bad,want] of [[-1,0],[199,100],[20.5,21],[NaN,0],[Infinity,0]]){
    old.compacta.blur=bad;assert.equal(ambienteAjustes(cfg2).modelos().compacta.blur,want);
  }
});
test('deslizantes reais de blur, fundo e conteúdo independentes inclusive em 100%',()=>{
  const ctx=ambienteAjustes({modelo:'completa',tomMigrou:true}),m=ctx.modeloValendo();
  assert.equal(m.fundo,100);assert.equal(m.blur,0);
  ctx.mandarDeslizante('medida:blur',90,true);assert.equal(m.blur,90);assert.equal(m.fundo,100);
  ctx.mandarDeslizante('medida:fundo',40,true);assert.equal(m.fundo,40);assert.equal(m.blur,90);
  ctx.mandarDeslizante('medida:conteudo',88,true);assert.equal(m.conteudo,88);assert.equal(m.blur,90);
  ctx.mandarDeslizante('medida:blur',0,true);assert.equal(m.blur,0);assert.equal(m.fundo,40);assert.equal(m.conteudo,88);
  ctx.mandarDeslizante('medida:blur',45,true);assert.equal(m.blur,45);assert.equal(m.fundo,40);
  ctx.config.modelo='compacta';assert.equal(ctx.modeloValendo().blur,0);assert.equal(ctx.modeloValendo().fundo,100);
  ctx.mandarDeslizante('medida:blur',25,true);assert.equal(ctx.modeloValendo().blur,25);assert.equal(m.blur,45);
});
test('mesmo slider, logo abaixo da opacidade do fundo, sem seletor ou chave',()=>{
  const ctx=ambienteAjustes({modelo:'completa',tomMigrou:true}),m=ctx.modeloValendo();
  m.fundo=45;m.blur=72;
  const html=ctx.telaFundo('barra');
  assert.match(html,/data-deslizante="medida:fundo" data-v="45"/);
  assert.match(html,/data-deslizante="medida:blur" data-v="72"/);
  assert.match(html,/aria-label="Desfoque" aria-valuemin="0" aria-valuemax="100" aria-valuenow="72"/);
  assert(html.indexOf('medida:fundo')<html.indexOf('medida:blur'));
  assert(html.indexOf('medida:blur')<html.indexOf('medida:conteudo'));
  assert.doesNotMatch(js,/data-fundo-efeito|blurFundo|FUNDO E CONTEÚDO/);
  for(const fo of ['ilha','integrada','barra']) assert.match(ctx.telaFundo(fo),/data-deslizante="medida:blur" data-v="72"/);
  ctx.info.blurDisponivel=false;assert.match(ctx.telaFundo('barra'),/Desfoque indisponível/);
  assert.equal(m.blur,72);
});
test('prévia e HWND usam intensidade real, sem perder preferência com fundo sólido',()=>{
  const {ctx,m}=ambiente();assert.match(js,/toggle\('prev-blur', blurVisivel\(m, fo\)\)/);
  assert.match(js,/setProperty\('--blur-previa', \(m.blur \* .3\) \+ 'px'\)/);
  assert.match(css,/backdrop-filter: blur\(var\(--blur-previa, 0px\)\)/);
  for(const fundo of [0,20,40,80,99,100,40]){
    m.fundo=fundo;
    assert.equal(ctx.blurVisivel(m,'barra'),fundo<100);
    assert.equal(!!ctx.estadoBlurBarra(),fundo<100);assert.equal(m.blur,60);
  }
  for(const blur of [1,25,70,100]){
    m.blur=blur;assert.equal(ctx.estadoBlurBarra().intensidade,blur);
  }
  m.blur=0;assert.equal(ctx.blurVisivel(m,'barra'),false);assert.equal(ctx.estadoBlurBarra(),null);
});
for(const dpi of [1,1.25,1.5,2])for(const baixo of [false,true])test('mede só a faixa real em pixels físicos: '+dpi+' / '+baixo,()=>{
  const {ctx,ret}=ambiente(dpi,baixo);
  assert.deepEqual(JSON.parse(JSON.stringify(ctx.estadoBlurBarra())),{tipo:'blurBarra',ligado:true,formato:'barra',x:0,y:Math.round(ret.top*dpi),w:Math.round(1280*dpi),h:Math.round((ret.top+44)*dpi)-Math.round(ret.top*dpi),raio:0,fil:0,baixo:false,intensidade:60});
});
test('desligado em formatos inválidos, sem suporte, opaco, durante painel ou ocultação',()=>{
  const {ctx,m,classes}=ambiente();
  assert(ctx.estadoBlurBarra());
  for(const c of ['escondida','auto-escondida','voltando','barra-recolhendo','voando','pousando']){
    classes.add(c);assert.equal(ctx.estadoBlurBarra(),null,c);classes.delete(c);
  }
  ctx.fechadaParada=()=>false;assert.equal(ctx.estadoBlurBarra(),null);
  ctx.fechadaParada=()=>true;ctx.autoEscondida=true;assert.equal(ctx.estadoBlurBarra(),null);ctx.autoEscondida=false;
  ctx.formato=()=>'invalido';assert.equal(ctx.estadoBlurBarra(),null);ctx.formato=()=>'barra';
  m.fundo=100;assert.equal(ctx.estadoBlurBarra(),null);m.fundo=40;
  m.blur=0;assert.equal(ctx.estadoBlurBarra(),null);m.blur=60;
  ctx.info.blurDisponivel=false;assert.equal(ctx.estadoBlurBarra(),null);
});
test('aguarda geometria estável; esconde antes da mudança; reenvio limitado para recuperação',()=>{
  const {ctx,classes,ret,enviados,passar}=ambiente();
  ctx.atualizarBlurBarra();assert.equal(enviados.length,0);
  passar(200);ctx.atualizarBlurBarra();assert.equal(enviados.length,1);assert(enviados[0].ligado);
  passar(100);ctx.atualizarBlurBarra();assert.equal(enviados.length,1);
  classes.add('escondida');ctx.atualizarBlurBarra();assert.deepEqual(enviados.at(-1),{tipo:'blurBarra',ligado:false});
  classes.delete('escondida');ctx.atualizarBlurBarra();passar(200);ctx.atualizarBlurBarra();assert(enviados.at(-1).ligado);
  ret.height=280;ctx.atualizarBlurBarra();assert(!enviados.at(-1).ligado);
  ret.height=44;ctx.atualizarBlurBarra();passar(200);ctx.atualizarBlurBarra();const n=enviados.length;
  passar(1500);ctx.atualizarBlurBarra();assert.equal(enviados.length,n+1);
});
test('hover mantém blur por trás do preto; mouseleave não reinicia a espera',()=>{
  assert.match(css,/--fundo: #000000;/);
  assert.match(css,/background: var\(--fundo\);/);
  assert.match(css,/body\.translucida \.ilha\.fechada:not\(\.sob-mouse\)[^{]*\{ background-color: rgba\(var\(--fundo-rgb\), var\(--fundo-parada/);
  for(const fo of ['barra','ilha','integrada'])for(const baixo of [false,true]){
    const {ctx,classes,enviados,passar,ret,largura}=ambiente(1.25,baixo);
    if(fo!=='barra'){ctx.formato=()=>fo;ret.left=400;ret.width=480;largura(480);}
    ctx.atualizarBlurBarra();passar(200);ctx.atualizarBlurBarra();
    const estado=JSON.stringify(ctx.estadoBlurBarra());
    for(let i=0;i<4;i++){
      classes.add('sob-mouse');ctx.atualizarBlurBarra();
      assert.equal(JSON.stringify(ctx.estadoBlurBarra()),estado);
      passar(100);
      classes.delete('sob-mouse');ctx.atualizarBlurBarra();
      assert.equal(JSON.stringify(ctx.estadoBlurBarra()),estado);
      assert.equal(enviados.length,1);assert(enviados[0].ligado);
    }
    classes.add('sob-mouse');passar(1500);ctx.atualizarBlurBarra();
    assert.equal(enviados.length,2);assert(enviados.every(e=>e.ligado));
    classes.delete('sob-mouse');ctx.atualizarBlurBarra();assert.equal(enviados.length,2);
  }
});
test('barra fixa prepara blur durante o recolhimento sem esperar 180 ms e sem revelar área do painel',()=>{
  for(const baixo of [false,true]){
    const {ctx,classes,ret,enviados}=ambiente(1.25,baixo);
    ctx.fechadaParada=()=>false;ctx.aberta=true;classes.delete('fechada');classes.add('aberta');
    ctx.atualizarBlurBarra(true);assert.equal(enviados.length,0);
    ctx.aberta=false;classes.add('barra-recolhendo');
    ctx.atualizarBlurBarra(true);
    assert.equal(enviados.length,1);assert(enviados[0].ligado);
    assert.equal(enviados[0].h,Math.round((ret.top+44)*1.25)-Math.round(ret.top*1.25));
    classes.delete('aberta');classes.delete('barra-recolhendo');classes.add('fechada');ctx.fechadaParada=()=>true;
    ctx.atualizarBlurBarra();assert.equal(enviados.length,1); // efeito pronto antes de a transparência voltar
    ctx.aberta=true;classes.delete('fechada');classes.add('aberta');ctx.fechadaParada=()=>false;
    ctx.atualizarBlurBarra();assert(!enviados.at(-1).ligado);
  }
});
test('fim da animação restaura imediatamente nos três formatos, mas recusa geometria ainda grande',()=>{
  for(const fo of ['barra','ilha','integrada'])for(const baixo of [false,true]){
    const {ctx,classes,enviados,ret,largura}=ambiente(1.5,baixo);
    ctx.formato=()=>fo;
    if(fo!=='barra'){ret.left=400;ret.width=480;largura(480);}
    ctx.fechadaParada=()=>false;ctx.aberta=true;classes.delete('fechada');classes.add('aberta');
    ctx.atualizarBlurBarra();assert.equal(enviados.length,0);
    ctx.aberta=false;classes.delete('aberta');classes.add('fechada');classes.add('fechando');
    ret.height=180;ctx.atualizarBlurBarra(true);assert.equal(enviados.length,0);
    classes.delete('fechando');ctx.fechadaParada=()=>true;
    ctx.atualizarBlurBarra(true);assert.equal(enviados.length,0,'geometria inválida não se torna elegível com true');
    ret.height=44;ctx.atualizarBlurBarra(true);assert.equal(enviados.length,1);assert(enviados[0].ligado);
    classes.add('sob-mouse');ctx.atualizarBlurBarra();classes.delete('sob-mouse');ctx.atualizarBlurBarra();assert.equal(enviados.length,1);
  }
});
test('observer comum não ignora a janela de estabilização',()=>{
  const {ctx,enviados,passar}=ambiente();
  ctx.atualizarBlurBarra([{type:'attributes'}]);assert.equal(enviados.length,0);
  passar(179);ctx.atualizarBlurBarra([{type:'attributes'}]);assert.equal(enviados.length,0);
  passar(1);ctx.atualizarBlurBarra();assert.equal(enviados.length,1);
});
test('fundo e curvas continuam opacos enquanto se prepara o blur na volta',()=>{
  assert.match(css,/:not\(\.blur-recolhendo\) \{ background-color: rgba\(var\(--fundo-rgb\), var\(--fundo-parada/);
  assert.match(css,/:not\(\.blur-recolhendo\) \{ --fundo-a: var\(--fundo-parada/);
  assert.match(js,/function cancelarFechoPainel\(\)[\s\S]*?classList.remove\('barra-recolhendo', 'fechando', 'blur-recolhendo'\)/);
});
for(const fo of ['ilha','integrada'])for(const baixo of [false,true])for(const dpi of [1,1.25,1.5,2])test('recorte da '+fo+' / '+baixo+' / '+dpi,()=>{
  const {ctx,ret,largura}=ambiente(dpi,baixo);
  ctx.formato=()=>fo;ret.left=400;ret.width=480;largura(480);
  assert(ctx.blurVisivel({blur:35,fundo:40},fo));
  const o=JSON.parse(JSON.stringify(ctx.estadoBlurBarra()));
  assert.deepEqual(o,{tipo:'blurBarra',ligado:true,formato:fo,x:Math.round(ret.left*dpi),y:Math.round(ret.top*dpi),
    w:Math.round(480*dpi),h:Math.round((ret.top+44)*dpi)-Math.round(ret.top*dpi),
    raio:Math.round(22*dpi),fil:fo==='integrada'?Math.round(13*dpi):0,baixo:fo==='integrada'&&baixo,intensidade:60});
  ret.width=470;assert.equal(ctx.estadoBlurBarra(),null,'animação de largura');
  ret.width=480;ret.left=-4;assert.equal(ctx.estadoBlurBarra(),null,'fora do monitor');
  ret.left=300;ret.top=300;assert(ctx.estadoBlurBarra(),'posição intermediária validada pelo nativo conforme formato');
});
test('mudanças de formato ou raio invalidam a geometria, sem mudar a intensidade',()=>{
  const {ctx,ret,largura,enviados,passar}=ambiente(1);
  ctx.formato=()=>'ilha';ret.left=400;ret.width=480;largura(480);
  ctx.atualizarBlurBarra();passar(200);ctx.atualizarBlurBarra();
  ctx.formato=()=>'integrada';ctx.atualizarBlurBarra();assert(!enviados.at(-1).ligado);
  passar(200);ctx.atualizarBlurBarra();assert.equal(enviados.at(-1).formato,'integrada');
  ctx.getComputedStyle=()=>({borderTopLeftRadius:'0px',borderBottomLeftRadius:'0px'});
  ctx.atualizarBlurBarra();assert(!enviados.at(-1).ligado);passar(200);ctx.atualizarBlurBarra();
  assert.equal(enviados.at(-1).raio,0);assert.equal(enviados.at(-1).intensidade,60);
});
test('mudanças só no blur reaproveitam o mesmo HWND; zero o esconde',()=>{
  const {ctx,m,enviados,passar}=ambiente();ctx.atualizarBlurBarra();passar(200);ctx.atualizarBlurBarra();
  for(const v of [20,42,99,100]){
    m.blur=v;passar(100);ctx.atualizarBlurBarra();assert.equal(enviados.at(-1).intensidade,v);
  }
  assert.equal(enviados.length,5);assert(enviados.every(e=>e.ligado));
  m.blur=0;ctx.atualizarBlurBarra();assert.deepEqual(enviados.at(-1),{tipo:'blurBarra',ligado:false});
});
test('contrato nativo: efeito gaussiano ajustável, janela sem foco, validação do valor e da geometria',()=>{
  assert.match(native,/OperatingSystem.IsWindowsVersionAtLeast\(10, 0, 22000\)/);
  assert.match(cpp,/DWMWA_USE_HOSTBACKDROPBRUSH/);
  assert.match(cpp,/CreateHostBackdropBrush\(\)/);
  assert.match(cpp,/CLSID_D2D1GaussianBlur/);
  assert.match(cpp,/InsertScalar\(L"Blur.BlurAmount", percent \* 0.3f\)/);
  assert.match(native,/IlhotaBlurSetAmount\(efeito, intensidade\)/);
  assert.match(native,/ExStyle = WS_EX_TOOLWINDOW \| WS_EX_NOACTIVATE \| WS_EX_TRANSPARENT \| WS_EX_TOPMOST \| WS_EX_NOREDIRECTIONBITMAP/);
  assert.match(native,/SetWindowPos\(Handle, ilha, ret.X, ret.Y, ret.Width, ret.Height, SWP_NOACTIVATE \| SWP_SHOWWINDOW/);
  assert.match(native,/SetWindowRgn\(Handle, hrgn, false\)/);
  assert.match(native,/regiao\.Exclude\(fora\)/);
  assert.match(native,/aba\.Exclude\(circulo\)/);
  assert.match(native,/regiao\.Union\(aba\)/);
  assert.match(native,/regiao\.Intersect\(new Rectangle\(Point.Empty, tamanho\)\)/);
  assert.match(janela,/var recorte = new RecorteBlur\(x - esquerda, w, raio, fil, integrada, baixo\)/);
  assert.match(janela,/raio < 0 \|\| raio > Math.Min\(w, h\) \/ 2 \+ 1 \|\| fil < 0 \|\| fil > h \/ 2/);
  assert.match(native,/IlhotaBlurDestroy\(e\)/);
  assert.match(native,/DestroyHandle\(\)/);
  assert.match(janela,/!Ler\("intensidade", out int intensidade\) \|\| intensidade < 1 \|\| intensidade > 100/);
  assert.match(janela,/h < 16 \|\| h > maxAlt \|\| y < 0 \|\| \(long\)y \+ h > ClientSize.Height/);
  assert.match(janela,/if \(painelAberto\) fundoBlur\?\.Esconder\(\)/);
  assert.match(janela,/void TelaCheia\(bool cheia\)[\s\S]*?if \(cheia\)[\s\S]*?EsconderBlur\(\)/);
  assert.match(janela,/OnHandleDestroyed\(EventArgs e\)[\s\S]*?fundoBlur\?\.Dispose\(\)/);
  assert.doesNotMatch(native+cpp,/CopyFromScreen|Capture|Screenshot|SetWindowCompositionAttribute/);
  assert.match(workflow,/Compilar blur nativo/);assert.match(workflow,/IlhotaBlur.dll ausente no publish/);
});
