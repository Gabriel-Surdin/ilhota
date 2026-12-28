// 0.31: perfis: cada um muda o combinado, desfaz por inteiro e a mistura não finge ser um deles.
const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const js=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8').replace(/\r\n/g,'\n'),corte=(a,b)=>{const i=js.indexOf(a),f=js.indexOf(b,i);assert(i>=0&&f>i,a);return js.slice(i,f);};
function amb(config){
  const envios=[],ctx=vm.createContext({config,envios,enviar:m=>envios.push(m),completaNoClique(){},salvar(){},aplicarModo(){},atualizarVisibilidadeBandeja(){},desenharApps(){},desenharConteudo(){},mostrandoCompleta:false,
    dockLigada:()=>!!(config.dock&&config.dock.on),dockCfg:()=>config.dock||(config.dock={on:false})});
  vm.runInContext(corte('  function trocaCfg()','  function manterRolagem(')+corte('  var PERFIS = [','  function perfisHtml()'),ctx);return ctx;
}
test('cada perfil se reconhece depois de aplicado',()=>{const c=amb({});for(const p of ['essencial','ilha','dock','completo','essencial']){c.aplicarPerfil(p);assert.equal(c.perfilAtual(),p);}});
test('a barra do Windows só fica no Essencial; sem ela, os apps em segundo plano aparecem na Ilhota',()=>{
  const c=amb({});for(const p of ['essencial','ilha','dock','completo']){c.aplicarPerfil(p);assert.equal(c.config.barraWin,p==='essencial'?'manter':'esconder');assert.equal(c.config.bandeja,p!=='essencial');}
});
test('desfazer devolve tudo, até o que não estava definido',()=>{
  const antes={modelo:'completa',formato:'barra',trocas:{pastas:true,vao:16},fixados:[{id:'a'}]},c=amb(JSON.parse(JSON.stringify(antes)));
  c.aplicarPerfil('dock');assert.notDeepEqual({...c.config},antes);assert.equal(c.config.trocas.vao,16);c.desfazerPerfil();assert.equal(JSON.stringify(c.config,Object.keys(c.config).sort()),JSON.stringify(antes,Object.keys(antes).sort()));
});
test('configuração misturada é personalizada',()=>{assert.equal(amb({barraWin:'esconder',altTab:false}).perfilAtual(),'');});
