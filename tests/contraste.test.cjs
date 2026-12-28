// Testa a lógica real de contraste automático do app, sem capturar tela.
// A leitura do compositor GDI é validada pelo contrato C# e pelo teste no Windows real.
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const read=p=>fs.readFileSync(path.join(__dirname,'..',p),'utf8');
const js=read('interface/app.js'), cs=read('app/Ilhota/Janela.cs');
const inicio=js.indexOf('  // ---------- 0.14.5: cor do conteúdo automática');
const fim=js.indexOf('  var configCarregada = false;',inicio);
assert(inicio>=0&&fim>inicio);
function ambiente(fo='barra',baixo=false,dpi=1){
  let agora=1000, largura=fo==='barra'?1280:480;
  const classes=new Set(['fechada']),mensagens=[],m={corConteudo:'auto',fundo:30,blur:60,alt:44};
  const ret={left:fo==='barra'?0:400,top:baixo?836:0,width:largura,height:44};
  const ilha={dataset:{},classList:{contains:k=>classes.has(k)},style:{getPropertyValue:k=>k==='--larg-pilula'?largura+'px':''},getBoundingClientRect:()=>ret};
  const ctx=vm.createContext({visual:()=>'preta',temaClaro:()=>false,corDestaque:()=>ctx.config.cor,config:{modoIlha:'porcima',modelo:'completa',cor:'#FFFFFF'},configCarregada:true,mostrandoCompleta:false,
    formato:()=>fo,modeloVisivel:()=>m,ilha,autoEscondida:false,fechadaParada:()=>!classes.has('fechando')&&!classes.has('aberta'),
    window:{innerWidth:1280,innerHeight:880,devicePixelRatio:dpi},Date:{now:()=>agora},enviar:o=>mensagens.push(JSON.parse(JSON.stringify(o)))});
  vm.runInContext(require('./sem-dock.cjs')+js.slice(inicio,fim),ctx);
  ctx.aplicarTom();
  function medir(passo=500){agora+=passo;ctx.medirContraste();return mensagens.at(-1);}
  function votar(v){const antes=mensagens.length;const p=medir();assert.equal(mensagens.length,antes+1,'nova amostra');ctx.receberFundo(v,p.pedido);return ilha.dataset.conteudo;}
  function estabilizar(){ctx.checarContraste();agora+=350;}
  return {ctx,ilha,m,classes,mensagens,ret,medir,votar,estabilizar,passar:n=>agora+=n,largura:n=>largura=n};
}
test('regressão: ao reservar espaço no fundo escuro, invalida o preto anterior e mede a barra inteira',()=>{
  const a=ambiente(),{ctx,ilha,mensagens}=a;
  a.estabilizar(); assert.equal(a.votar(.82),'branco');assert.equal(a.votar(.82),'preto');
  const antiga=mensagens.at(-1).pedido;
  ctx.config.modoIlha='reservar';ctx.aplicarTom();
  assert.equal(ilha.dataset.conteudo,'branco');
  ctx.receberFundo(.9,antiga);assert.equal(ilha.dataset.conteudo,'branco');
  a.estabilizar();assert.equal(a.votar(.15),'branco');assert.equal(a.votar(.15),'branco');
  assert.equal(mensagens.at(-1).x,0);assert.equal(mensagens.at(-1).w,1280);
  // Ainda responde sem reabrir a configuração ou reiniciar o app.
  assert.equal(a.votar(.9),'branco');assert.equal(a.votar(.9),'preto');
  assert.equal(a.votar(.15),'preto');assert.equal(a.votar(.15),'branco');
});
for(const fo of ['ilha','integrada','barra'])for(const baixo of [false,true])test('amostra o fundo real dentro de '+fo+' / '+baixo+' em DPI 125%',()=>{
  const a=ambiente(fo,baixo,1.25);a.estabilizar();const p=a.medir();
  assert.equal(p.tipo,'contraste');assert.equal(p.x,fo==='barra'?0:500);assert.equal(p.w,fo==='barra'?1600:600);
  assert.equal(p.y,baixo?1045:0);assert.equal(p.h,55);
  a.ctx.receberFundo(.9,p.pedido);assert.equal(a.votar(.9),'preto');
  a.ctx.config.modoIlha='reservar';a.ctx.aplicarTom();a.estabilizar();
  assert.equal(a.votar(.1),'branco');
});
test('uma leitura clara isolada não troca tom; a luminosidade composta não é multiplicada pelo fundo novamente',()=>{
  const a=ambiente();a.m.fundo=60;a.ctx.aplicarTom();a.estabilizar();
  assert.equal(a.votar(.65),'branco');assert.equal(a.votar(.5),'branco');
  assert.equal(a.votar(.65),'branco');assert.equal(a.votar(.65),'preto');
  assert.equal(a.votar(.50),'preto');assert.equal(a.votar(.40),'preto');assert.equal(a.votar(.40),'branco');
});
test('hover, painel, transições, jogo, geometria errada e arrasto suspendem a medida',()=>{
  const a=ambiente(),{ctx,mensagens,classes,ret}=a;a.estabilizar();
  for(const c of ['sob-mouse','aberta','fechando','escondida','auto-escondida','voltando','voando','pousando','barra-recolhendo','blur-recolhendo']){
    const antes=mensagens.length;classes.add(c);ctx.checarContraste();a.medir();assert.equal(mensagens.length,antes,c);
    classes.delete(c);ctx.checarContraste();
  }
  const n=mensagens.length;ret.height=380;a.medir();assert.equal(mensagens.length,n);
  ret.height=44;ctx.checarContraste();a.medir(349);assert.equal(mensagens.length,n);a.medir(1);assert.equal(mensagens.length,n+1);
});
test('respostas obsoletas e duplicadas não contam; erro temporário não congela e não mantém preto eterno',()=>{
  const a=ambiente(),{ctx,ilha,mensagens}=a;a.estabilizar();
  const p=a.medir();ctx.receberFundo(.9,p.pedido);ctx.receberFundo(.9,p.pedido);assert.equal(ilha.dataset.conteudo,'branco');
  const q=a.medir();ctx.receberFundo(.1,p.pedido);ctx.receberFundo(.9,q.pedido);assert.equal(ilha.dataset.conteudo,'preto');
  a.medir(3100);assert.equal(ilha.dataset.conteudo,'branco');
  assert.equal(a.votar(.9),'branco');assert.equal(a.votar(.9),'preto');assert(mensagens.length>3);
});
test('preferências branco e preto são preservadas e fundo sólido não faz captura',()=>{
  const a=ambiente(),{ctx,m,ilha,mensagens}=a;
  m.corConteudo='preto';ctx.aplicarTom();assert.equal(ilha.dataset.conteudo,'preto');a.estabilizar();a.medir();assert.equal(mensagens.length,0);
  m.corConteudo='branco';ctx.aplicarTom();assert.equal(ilha.dataset.conteudo,'branco');a.medir();assert.equal(mensagens.length,0);
  m.corConteudo='auto';m.fundo=100;ctx.aplicarTom();assert.equal(ilha.dataset.conteudo,'branco');a.estabilizar();a.medir();assert.equal(mensagens.length,0);
});
test('contrato nativo: captura local limitada à geometria visível, retorna apenas mediana e pedido, não desativa após erro',()=>{
  const bloco=cs.slice(cs.indexOf('    void MedirFundo(JsonElement m)'),cs.indexOf('    // ---------------------------------------------------------------- reserva do topo'));
  assert.match(cs,/case "contraste": MedirFundo\(m\)/);
  assert.match(bloco,/painelAberto \|\| escondendo/);
  assert.match(bloco,/h > maxAlt/);assert.match(bloco,/Rectangle.Intersect\(new Rectangle\(x, y, w, h\), ClientRectangle\)/);
  assert.match(bloco,/nucleo.Top \+ recuo, nucleo.Bottom - recuo - faixa/);
  assert.match(bloco,/tela.Bounds.Contains\(r\)/);
  assert.match(bloco,/g.CopyFromScreen\(r.Location, Point.Empty, r.Size\)/);
  assert.match(bloco,/pontos.Sort\(\)/);
  assert.match(bloco,/fundoAtras\(\{valor.ToString[\s\S]*?\{pedido\}\)/);
  assert.doesNotMatch(bloco,/\.Save\(|Timer|Stop\(|ilhaRet/);
});
