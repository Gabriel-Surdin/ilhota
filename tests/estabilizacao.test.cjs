// Executa a lógica real de reconciliação e os scripts injetados no WebView2.
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const read=p=>fs.readFileSync(path.join(__dirname,'..',p),'utf8');
const src=read('interface/app.js'),site=read('app/Ilhota/Sites.cs');
function bloco(a,b){const i=src.indexOf(a),j=src.indexOf(b,i);assert(i>=0&&j>i);return src.slice(i,j);}
test('Prateleira ignora avisos iguais e mantém cartões antigos ao inserir, mover e remover',()=>{
  function no(c){return {dataset:{copiar:c.id},className:c.fixo?'fixo':'',innerHTML:c.texto,style:{},remove(){atual.children.splice(atual.children.indexOf(this),1);}};}
  const a={id:'a',texto:'A'},b={id:'b',texto:'B'},c={id:'c',texto:'C'};
  const na=no(a),nb=no(b),atual={children:[na,nb],scrollTop:80,contains:x=>atual.children.includes(x),insertBefore(n,ref){const i=this.children.indexOf(n);if(i>=0)this.children.splice(i,1);const j=this.children.indexOf(ref);this.children.splice(j<0?this.children.length:j,0,n);}};
  const topo={querySelector:()=>null};let templates=0,redesenhos=0;
  const ctx=vm.createContext({copiadosLista:[a,b],aberta:true,config:{aba:'prateleira'},conteudo:{querySelector:s=>s==='.copiados9'?atual:topo},document:{activeElement:na,createElement:()=>{templates++;return {content:{querySelector:s=>s==='.copiados9'?{children:ctx.copiadosLista.map(no)}:topo}};}},telaPrateleira:()=>'',desenharConteudo:()=>redesenhos++});
  vm.runInContext(bloco('  function receberCopiados(', '  var arquivosSumiram'),ctx);
  ctx.receberCopiados([{...a},{...b}]);assert.equal(templates,0);
  ctx.receberCopiados([c,a,b]);assert.equal(templates,1);assert.equal(atual.children[1],na);assert.equal(atual.children[2],nb);assert.equal(na.style.animation,'none');
  ctx.receberCopiados([b,{...a,fixo:true}]);assert.deepEqual(atual.children,[nb,na]);assert.equal(na.className,'fixo');assert.equal(atual.scrollTop,80);
  ctx.receberCopiados([b,{...a,fixo:true}]);assert.equal(templates,2);assert.equal(redesenhos,0);
  ctx.receberCopiados([]);ctx.receberCopiados([]);assert.equal(redesenhos,1);
});
const faixa=site.match(/const string TempoDaFaixa = """\s*([\s\S]*?)\s*""";/)[1];
const leitura='(function(){'+faixa+site.match(/c\.ExecuteScriptAsync\("\(function\(\)\{" \+ TempoDaFaixa \+ """\s*([\s\S]*?)\s*"""\)/)[1];
const controle='(function(a){'+faixa+site.match(/string js = "\(function\(a\)\{" \+ TempoDaFaixa \+ """\s*([\s\S]*?)\s*"""\.Replace\("ARGS", args\)/)[1];
function web(host,v,btns={},estado='playing'){
  return {location:{hostname:host},navigator:{mediaSession:{metadata:{title:'Faixa certa',artist:'Artista',artwork:[{src:'https://i.ytimg.com/capa.jpg'}]},playbackState:estado}},document:{getElementById:()=>null,querySelectorAll:()=>v?[v]:[],querySelector:s=>btns[s]||null}};
}
test('metadados, capa, progresso e pausa do YouTube Music são obtidos no próprio site',()=>{
  const v={duration:216,currentTime:43,paused:false,ended:false},ctx=web('music.youtube.com',v);
  const m=vm.runInNewContext(leitura,ctx);
  assert.equal(m.titulo,'Faixa certa');assert.equal(m.capa,'https://i.ytimg.com/capa.jpg');assert.equal(m.pos,43);assert.equal(m.dur,216);assert(m.tocando);
  v.paused=true;assert.equal(vm.runInNewContext(leitura,ctx).tocando,false);
  assert.equal(vm.runInNewContext(leitura,web('example.com',v)),null);
});
test('Spotify usa tempo e duração visíveis mesmo sem elemento de áudio acessível',()=>{
  const m=vm.runInNewContext(leitura,web('open.spotify.com',null,{'[data-testid="playback-position"]':{textContent:' 2:03 '},'[data-testid="playback-duration"]':{textContent:'4:10'}},'paused'));
  assert.equal(m.pos,123);assert.equal(m.dur,250);assert.equal(m.tocando,false);
});
test('controle interno executa uma ação no WebView correto e recusa outros hosts',()=>{
  let cliques=0;const v={duration:216,currentTime:43,paused:false,ended:false};
  const btn={click:()=>cliques++,getAttribute:()=>null},ctx=web('music.youtube.com',v,{'ytmusic-player-bar #play-pause-button':btn});
  const run=(a,c=ctx)=>vm.runInNewContext(controle.replace('ARGS',JSON.stringify(a)),c);
  assert(run({comando:'tocar',posicao:43}));assert.equal(cliques,1);
  assert(run({comando:'posicao',posicao:72}));assert.equal(v.currentTime,72);
  assert(run({comando:'anterior',posicao:72}));assert.equal(v.currentTime,0);
  assert.equal(run({comando:'tocar',posicao:0},web('example.com',v)),false);assert.equal(cliques,1);
});

test('ícones dos apps não têm moldura permanente, preservam hover e indicadores',()=>{
  const css=read('interface/estilo.css');
  for(const [classe,px] of [['app-aberto',22],['ai-ic',26]]){
    const regra=css.match(new RegExp('\\.'+classe+' \\{([^}]+)\\}'))[1];
    assert.match(regra,new RegExp('background: transparent center / '+px+'px no-repeat'));
    assert.match(regra,/border: 0/);
    assert.match(css,new RegExp('\\.'+classe+':hover \\{[^}]*background-color:'));
    assert.match(css,new RegExp('\\.'+classe+'\\.aberto::after \\{[^}]*width: 6px'));
    assert.match(css,new RegExp('\\.'+classe+'\\.frente::after \\{[^}]*width: 14px'));
  }
});
