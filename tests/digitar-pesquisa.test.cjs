// 0.25.0: com o painel aberto e nenhum campo em foco, digitar abre a pesquisa.
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const js=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8').replace(/\r\n/g,'\n');
const i=js.indexOf('  function teclaPesquisa(e) {'),bloco=js.slice(i,js.indexOf('  function fecharBusca(',i));
function digitar(tecla,{aba='inicio',aberta=true,buscando=false,foco='BODY',fixando=false,altgr=false,...mod}={}){
  const passos=[];let ouvir;
  const c=vm.createContext({aberta,buscando,config:{aba},escolhendoFixado:fixando,document:{activeElement:{tagName:foco},addEventListener:(n,f)=>ouvir=f},
    $:()=>({focus:()=>passos.push('fixado')}),abrirBusca:()=>passos.push('abre'),q:{focus:()=>passos.push('campo')}});
  vm.runInContext(bloco,c);ouvir({key:tecla,getModifierState:()=>altgr,...mod});return passos.join();
}
test('letra, número e acento abrem a pesquisa com o campo já em foco',()=>{
  for(const t of ['a','Ç','7','Dead'])assert.equal(digitar(t),'abre,campo');
  assert.equal(digitar('s',{foco:'BUTTON',aba:'pc'}),'abre,campo');
  assert.equal(digitar('/',{ctrlKey:true,altKey:true,altgr:true}),'abre,campo');
});
test('campo em foco, apps, ilha fechada e pesquisa já aberta não mudam',()=>{
  for(const o of [{foco:'INPUT'},{foco:'TEXTAREA'},{aba:'musica'},{aba:'whatsapp'},{aba:'claude'},{aberta:false},{buscando:true}])assert.equal(digitar('a',o),'');
});
test('atalhos, espaço e teclas de comando não abrem',()=>{
  assert.equal(digitar('c',{ctrlKey:true}),'');assert.equal(digitar('a',{altKey:true}),'');assert.equal(digitar('d',{metaKey:true}),'');
  for(const t of [' ','Tab','Enter','Escape','ArrowDown','F5','Shift'])assert.equal(digitar(t),'');
});
test('em Fixar um app, digitar vai para a pesquisa dele',()=>assert.equal(digitar('a',{fixando:true}),'fixado'));
