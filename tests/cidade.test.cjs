// Sem cidade escolhida, a ilha convida a escolher (sem consultar a internet); quem já tinha uma continua com ela.
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const js=fs.readFileSync(path.join(__dirname,'..','interface/app.js'),'utf8');
function amb(config){
  const i=js.indexOf('  function cidadeAtual()'),f=js.indexOf('  // previsão detalhada',i);assert(i>=0&&f>i);
  const urls=[];let desenhos=0;
  const ctx=vm.createContext({config:{aba:'inicio',...config},aberta:true,escolhendoFixado:false,tempo:null,tempoEm:0,tempoErro:'',tempoBuscando:false,Date,Promise,encodeURIComponent,
    fetch:u=>{urls.push(u);return new Promise(()=>{});},desenharConteudo:()=>{desenhos++;ctx.pedirTempo();},pintarCena(){},salvar(){}});
  vm.runInContext(js.slice(i,f),ctx);return {ctx,urls,desenhos:()=>desenhos};
}
test('sem cidade: convida uma vez e não consulta nada',()=>{
  const a=amb({});a.ctx.pedirTempo();a.ctx.pedirTempo();
  assert.match(a.ctx.tempoErro,/Escolha sua cidade/);assert.equal(a.urls.length,0);assert.equal(a.desenhos(),1);
});
test('cidade escolhida ou já guardada continua valendo',()=>{
  const a=amb({cidade:' Recife '});a.ctx.pedirTempo();assert.match(a.urls[0],/name=Recife$/);
  const b=amb({cidadeGeo:{busca:'Recife',nome:'Recife',lat:1,lon:2}});assert.equal(b.ctx.cidadeAtual(),'Recife');
});
