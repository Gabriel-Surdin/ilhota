// 0.24: a letra do próprio YouTube Music, lida pela página dele (respostas simuladas, texto inventado).
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const cs=fs.readFileSync(path.join(__dirname,'../app/Ilhota/Sites.cs'),'utf8').replace(/\r\n/g,'\n');
const js=cs.split('JsLetra = """')[1].split('""";')[0];
function pagina({titulo='Música X',id='MPLYt_1',status=200,host='music.youtube.com'}={}){
  const pedidos=[],w={};
  const c=vm.createContext({window:w,location:{hostname:host},JSON,Object,Error,String,document:{getElementById:()=>({getVideoData:()=>({video_id:'v1',title:titulo})})},
    fetch:(u,o)=>{pedidos.push([u,JSON.parse(o.body)]);const j=u.includes('/next')?{contents:{tabs:[{tabRenderer:{}},{tabRenderer:{endpoint:{browseEndpoint:{browseId:id}}}}]}}:{contents:{sectionListRenderer:{contents:[{musicDescriptionShelfRenderer:{description:{runs:[{text:'linha um\r\nlinha dois'}]}}}]}}};return Promise.resolve({ok:status===200,status,json:()=>Promise.resolve(j)});}});
  w.ytcfg={get:()=>({client:{}})};
  const ler=(t,n)=>vm.runInContext(js.replace('PEDIDO)',n+')').replace('TITULO,',JSON.stringify(t)+','),c);
  return {pedidos,ler,async tudo(t,n=1){let r=ler(t,n);for(let i=0;i<20&&!r.fim;i++){await new Promise(x=>setImmediate(x));r=ler(t,n);}return r;}};
}
test('pega a letra da música que está no player, com uma consulta só por pedido',async()=>{
  const p=pagina(),r=await p.tudo('Música X (Clipe)');assert(r.fim);assert.equal(r.texto,'linha um\r\nlinha dois');assert.equal(p.pedidos.length,2);assert.equal(p.pedidos[1][1].browseId,'MPLYt_1');
});
test('sem letra, música trocada, erro ou outro site: volta vazio e diz por quê',async()=>{
  for(const [o,t] of [[{id:'UC1'},'Música X'],[{titulo:'Outra'},'Música X'],[{status:403},'Música X'],[{host:'example.com'},'Música X']]){const r=await pagina(o).tudo(t);assert(r.fim);assert.equal(r.texto,'');assert(r.motivo);}
});
