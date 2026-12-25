// 0.23: Início personalizável (peça grande à escolha e peças ligadas/desligadas).
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const src=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8').replace(/\r\n/g,'\n');
const bloco=(a,b)=>{const i=src.indexOf(a),j=src.indexOf(b,i);assert(i>=0&&j>i,a);return src.slice(i,j);};
function amb(config={},tocando=false,visual='musica'){
  const c={config,escolhendoFixado:false,tempoAberto:false,tempo:null,calSel:null,midia:tocando?{tem:true,titulo:'A',artista:'B'}:{tem:false},visual:()=>visual,pedirTempo(){},pedirAgenda(){},inicioIlha:()=>'VIVA',
    calendario9:()=>'CAL',diaHtml:()=>'DIA',rapidos9:()=>'RAP',tempoHtml:()=>'TEMPO',musica9:()=>'MUS',appsInicioHtml:()=>'APPS',svg:()=>'',esc:x=>x,tocadorHtml:()=>'',salvar(){},desenharAbas(){},desenharConteudo(){},aplicarModo(){},document:{querySelector:()=>null}};
  vm.createContext(c);vm.runInContext(bloco('  function telaInicio() {','  function telaAjustesInicio()')+bloco('  function trocarChave(','  // Modo da ilha'),c);return c;
}
test('sem mexer em nada, o Início fica como era',()=>{
  const h=amb({},true).telaInicio();for(const x of ['MUS','TEMPO','CAL','RAP','APPS'])assert(h.includes(x),x);assert(!h.includes('mini9'));assert(h.indexOf('MUS')<h.indexOf('lado9'));
});
test('com outro destaque a música é pequena, só aparece tocando e pode sair de vez',()=>{
  assert(!amb({inicioDestaque:'tempo'}).telaInicio().includes('mini9'));
  const h=amb({inicioDestaque:'calendario'},true).telaInicio();assert(h.includes('mini9'));assert(!h.includes('MUS'));assert.equal(h.split('CAL').length,2);
  assert(!amb({inicioDestaque:'tempo',inicioOff:['musica']},true).telaInicio().includes('mini9'));
  assert(amb({inicioDestaque:'tempo',inicioOff:['musica','calendario','rapidos','apps']},true).telaInicio().includes('so-um'));
});
test('compromissos ocupam o lugar do volume; ligar o volume tira os compromissos',()=>{
  const c=amb({agendaInicio:true,inicioOff:['rapidos']});let h=c.telaInicio();assert(h.includes('DIA')&&!h.includes('RAP'));
  c.trocarChave('inicio','rapidos');h=c.telaInicio();assert(h.includes('RAP')&&!h.includes('DIA'));
  c.trocarChave('inicio','rapidos');assert(!c.telaInicio().includes('RAP'));
});
