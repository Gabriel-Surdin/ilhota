// 0.22.7: tempo da faixa no YouTube Music (músicas emendadas no mesmo vídeo) e abertura sempre no Início.
const {test}=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const ler=p=>fs.readFileSync(path.join(__dirname,'..',p),'utf8').replace(/\r\n/g,'\n');
const cs=ler('app/Ilhota/Sites.cs'),js=ler('interface/app.js');
const fn=cs.split('const string TempoDaFaixa = """')[1].split('""";')[0];
const lerJs=fn+cs.split('ExecuteScriptAsync("(function(){" + TempoDaFaixa + """')[1].split('""")')[0];
const cmdJs=fn+cs.split('string js = "(function(a){" + TempoDaFaixa + """')[1].split('""".Replace')[0];
function site({texto,mp,video,hidden=false,host='music.youtube.com'}){
  const v={paused:false,ended:false,...video},saltos=[];
  const player=mp&&{getCurrentTime:()=>mp[0],getDuration:()=>mp[1],seekTo:x=>saltos.push(x)};
  const c=vm.createContext({location:{hostname:host},navigator:{mediaSession:{playbackState:'playing',metadata:{title:'Juna',artist:'Clairo',artwork:[]}}},
    document:{hidden,querySelectorAll:()=>[v],getElementById:()=>player||null,querySelector:s=>s==='ytmusic-player-bar .time-info'&&texto?{textContent:texto}:null}});
  return {v,saltos,ler:()=>vm.runInContext('(function(){'+lerJs,c),cmd:a=>vm.runInContext(('(function(a){'+cmdJs).replace('ARGS',JSON.stringify(a)),c)};
}
const emendado={currentTime:390,duration:569};
const tempo=x=>{const r=x.ler();return [r.pos,r.dur];};
test('músicas emendadas: vale o tempo da faixa, não o do vídeo',()=>{
  assert.deepEqual(tempo(site({texto:' 0:17 / 3:16 ',video:emendado})),[17,196]);
  assert.deepEqual(tempo(site({texto:'0:17 / 3:16',mp:[390,569],video:emendado})),[17,196]);
  assert.deepEqual(tempo(site({mp:[17,196],video:emendado})),[17,196]);
  assert.deepEqual(tempo(site({texto:'2:50 / 2:51',mp:[17,196],video:emendado,hidden:true})),[17,196]);
});
test('música sozinha e site sem barra continuam pelo vídeo',()=>{
  assert.deepEqual(tempo(site({texto:'0:17 / 3:16',video:{currentTime:17.4,duration:196.2}})),[17.4,196.2]);
  assert.deepEqual(tempo(site({video:{currentTime:17,duration:196}})),[17,196]);
});
test('arrastar a barra e voltar ao começo ficam dentro da faixa',()=>{
  let s=site({texto:'0:17 / 3:16',mp:[17,196],video:emendado}); s.cmd({comando:'posicao',posicao:60,atual:17}); assert.deepEqual(s.saltos,[60]);
  s=site({texto:'0:17 / 3:16',video:emendado}); s.cmd({comando:'posicao',posicao:60,atual:17}); assert.equal(s.v.currentTime,433);
  s=site({texto:'0:17 / 3:16',video:emendado}); s.cmd({comando:'anterior',posicao:17,atual:17}); assert.equal(s.v.currentTime,373);
  s=site({texto:'0:02 / 3:16',video:emendado,hidden:true}); s.cmd({comando:'posicao',posicao:60,atual:17}); assert.equal(s.v.currentTime,433);
});
function abrirCom(aba,aberta,pedida){
  const nada=()=>{},c=vm.createContext({config:{aba},aberta,autoEscondida:false,miniAberta:null,fecharPainelTimer:null,buscando:false,calendariando:false,popAberto:false,bandejando:false,notificando:false,avisando:false,lembrando:false,
    escolhendoFixado:true,tempoAberto:true,ilha:{style:{},classList:{add:nada,remove:nada}},painel:{},barraSai:()=>true});
  for(const n of ['ilhaFecharVol','ocultarCaixasInativas','aplicarLugar','marcarAnimando','completaNoClique','formaAberta','alturaAberta','enviar','desenharAbas','desenharConteudo','pedirDados','marcarConversaAtualVista','astAtualizarFixa'])c[n]=nada;
  const i=js.indexOf('  function abrir(aba) {'); vm.runInContext(js.slice(i,js.indexOf('  function fechar() {',i)),c); c.abrir(pedida); return c;
}
test('abre sempre no Início, menos quando a música, um atalho ou um aviso pede outra aba',()=>{
  const c=abrirCom('pc',false); assert.equal(c.config.aba,'inicio'); assert.equal(c.escolhendoFixado,false); assert.equal(c.tempoAberto,false);
  assert.equal(abrirCom('pc',false,'musica').config.aba,'musica');
  assert.equal(abrirCom('pc',true).config.aba,'pc');
});
