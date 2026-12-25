const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const ler=p=>fs.readFileSync(path.join(__dirname,'..',p),'utf8').replace(/\r\n/g,'\n');
const js=ler('interface/app.js'),css=ler('interface/estilo.css'),sites=ler('app/Ilhota/Sites.cs'),proc=ler('app/Ilhota/Sistema/Processos.cs');
test('aba PC: a Ilhota não tem Fechar nem Reiniciar; os outros têm',()=>{
  const i=js.indexOf('  function gb(n)'),f=js.indexOf('  // ---------- pedir dados só com a aba aberta');
  const p=(id)=>({id,nome:id,ram:10,cpu:1,gpu:0});
  const html=new Function('pcDados','config','esc','svg','procConfirma',js.slice(i,f)+';return telaPc();')({cpu:1,ramTotal:16,ramUsada:8,apps:[p('Ilhota'),p('chrome')]},{},String,()=>'',null);
  assert(!html.includes('data-id="Ilhota"'));assert.equal(html.split('data-id="chrome"').length-1,2);
});
test('fechar o WebView2 dos outros nunca pega o da Ilhota',()=>{
  const c=proc.slice(proc.indexOf('public static string Fechar'),proc.indexOf('public static bool Reiniciar'));
  assert.equal(c.split('Process.GetProcessesByName').length-1,1);assert.match(c,/!nossos\.Contains/);
});
test('player escondido para de desenhar antes de sumir e volta antes de aparecer',()=>{
  const e=sites.slice(sites.indexOf('public void Esconder()'));assert(e.indexOf('Desenhar(false)')<e.indexOf('Hide();'));
  const m=sites.slice(sites.indexOf('public void Mostrar('));assert(m.indexOf('Desenhar(true)')<m.indexOf('Show(j)'));
  assert.match(sites,/if \(!EhMusica \|\| wv == null\) return;/);
});
test('as barrinhas não mudam o tamanho de nada',()=>assert.doesNotMatch(css.match(/@keyframes pm-eq \{.*/)[0],/height/));
test('olhinhos e barrinhas: fora do movimento, a fase fica parada; cancelada não volta',()=>{
  const i=js.indexOf('  var CALMAS ='),f=js.indexOf('  setInterval(andarCalmas');let t=0,escritas=0;
  const a={animationName:'piscar',playState:'running',ct:0,get currentTime(){return this.ct},set currentTime(v){escritas++;this.ct=v},pause(){this.playState='paused'},effect:{getComputedTiming:()=>({duration:9000}),getTiming:()=>({delay:0})}};
  const andar=new Function('document','ilha','performance',js.slice(i,f)+';return andarCalmas;')({hidden:false,getAnimations:()=>[a]},{classList:{contains:()=>false}},{now:()=>t});
  for(t=0;t<8500;t+=40)andar();assert(escritas<=1);
  for(;t<9000;t+=40)andar();assert(escritas>8);assert(a.ct>8550&&a.ct<9000);
  a.playState='idle';const n=escritas;for(;t<19000;t+=40)andar();assert.equal(escritas,n);
});
test('desligado nas abas ou subabas: fecha na hora; ligar não carrega nada',()=>{
  const i=js.indexOf('  function trocarChave(tipo, id) {'),f=js.indexOf("    } else if (tipo === 'teclaWin') {",i),env=[],config={};
  const SUBS={musica:[['spotify'],['ytmusic']],whatsapp:[['whatsapp'],['discord'],['teams'],['slack']]};
  const t=new Function('config','SUBS','enviar',js.slice(i,f)+'}} return trocarChave;')(config,SUBS,m=>env.push(m.nome));
  t('aba','musica');assert.deepEqual(env.splice(0),['spotify','ytmusic']);t('aba','musica');assert.deepEqual(env,[]);
  t('aba','whatsapp');assert.deepEqual(env.splice(0),['whatsapp','discord','teams','slack']);
  t('sub','slack');assert.deepEqual(env.splice(0),['slack']);t('sub','slack');assert.deepEqual(env,[]);t('aba','pc');assert.deepEqual(env,[]);
  assert.match(sites,/if \(IsDisposed\) return;[^\n]*\n[^\n]*\n\s*if \(nome == "whatsapp"\) Sistema\.Avisos\.SiteAtivo/);
  const v=sites.slice(sites.indexOf('public void Voltar()'),sites.indexOf('void AtualizarBarra()'));assert.match(v,/descarregar\.Start\(\)/);
});
test('mensageiro sem conta: descarrega, sai da lista, e só avisa quem já tinha entrado',()=>{
  const m=sites.slice(sites.indexOf('void ConferirConta()'),sites.indexOf('protected override CreateParams'));
  assert(m.indexOf('TemConta(nome)')<m.indexOf('Conta(nome, false)'));assert(m.indexOf('if (Visible) return')<m.indexOf('descarregar.Start()'));
  assert.match(m,/if \(saiu\) Sistema\.Avisos\.DoSite/);assert.match(sites,/if \(!EhMusica && !semConta\) return;/);
  assert.match(sites,/if \(nome == "whatsapp"\) Sistema\.Avisos\.SiteAtivo\(nome, true\)/);assert.doesNotMatch(m,/Dados\.Log\([^\n]*Source/);
});
