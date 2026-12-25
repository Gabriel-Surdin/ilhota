// 0.24.1: a linha da letra (e o relógio da música) não volta para trás enquanto a música só anda.
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const html=fs.readFileSync(path.join(__dirname,'../interface/letra.html'),'utf8').replace(/\r\n/g,'\n'),app=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8').replace(/\r\n/g,'\n');
const js=html.split('<script>')[1].split('</script>')[0];
function janela(){
  const el=()=>{const e={children:[],style:{setProperty(){}},hidden:false,className:'',textContent:'',offsetTop:0,offsetHeight:20,clientHeight:100,classList:{toggle(){},add(){},remove(){}},addEventListener(){},appendChild(x){this.children.push(x);},removeChild(x){this.children.splice(this.children.indexOf(x),1);},get firstChild(){return this.children[0];}};return e;};
  const ids={},rel={t:1e6};let tique;
  const document={getElementById:i=>ids[i]??=el(),createElement:el,body:el(),documentElement:el(),addEventListener(){}};
  const w={addEventListener(){},chrome:{webview:{postMessage(){}}}};
  const c=vm.createContext({window:w,document,localStorage:{getItem:()=>null,setItem(){}},setInterval:f=>{tique=f;},setTimeout:f=>f(),Date:{now:()=>rel.t}});
  vm.runInContext(js,c);w.letra.letra({chave:'M|A',linhas:Array.from({length:80},(_,i)=>({t:i*3,texto:'l'+i})),texto:''});
  return {rel,letra:w.letra,tique:()=>tique(),linha:()=>ids.rolo.children.findIndex(x=>/ agora/.test(x.className))};
}
const midia=(pos,amostra,extra)=>({tem:true,titulo:'M',artista:'A',tocando:true,pos,dur:300,amostra,...extra});
for(const inteiro of [false,true])test('a música andando nunca volta de linha'+(inteiro?' (tempo sem frações)':''),()=>{
  const j=janela(),t0=j.rel.t;let ultima=null,antes=-1;
  for(let ms=0;ms<60000;ms+=200){
    j.rel.t=t0+ms;const s=30.4+ms/1000;
    if(ms%3400===0)ultima=midia(inteiro?Math.floor(s):s,j.rel.t);   // o programa mede a cada ~3 s…
    if(ms%1000===0)j.letra.midia({...ultima});                       // …e repete a medição a cada 1 s
    j.tique();const l=j.linha();assert(l>=antes,`em ${ms} ms voltou da linha ${antes} para ${l}`);antes=l;
    assert(Math.abs(l*3-s)<=4.4,`linha ${l} longe do tempo ${s}`);
  }
});
test('voltar a música de verdade, trocar de faixa e pausar continuam valendo na hora',()=>{
  const j=janela();j.letra.midia(midia(60,j.rel.t));j.tique();assert.equal(j.linha(),20);
  j.rel.t+=1000;j.letra.midia(midia(9,j.rel.t));j.tique();assert.equal(j.linha(),3);
  j.letra.midia(midia(9,j.rel.t,{tocando:false}));j.rel.t+=20000;j.tique();assert.equal(j.linha(),3);
});
test('o relógio da ilha usa o mesmo acerto',()=>{
  const i=app.indexOf('  function acertarTempo('),f=app.indexOf('\n  }\n',i)+4;assert(i>0);
  const c=vm.createContext({});vm.runInContext(app.slice(i,f),c);
  const a={tem:true,titulo:'M',artista:'A',tocando:true,pos:10.5,recebido:1000},b={tem:true,titulo:'M',artista:'A',tocando:true,pos:12,recebido:3400};
  c.acertarTempo(a,b);assert(Math.abs(b.pos-12.9)<.001);
  const v={...b,pos:3,recebido:3500};c.acertarTempo(b,v);assert.equal(v.pos,3);
});
