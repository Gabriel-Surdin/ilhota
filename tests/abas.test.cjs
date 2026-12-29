'use strict';
// Energia e, embaixo dela, Ajustes ficam sempre no pé do menu, com qualquer ordem guardada
const test=require('node:test'),assert=require('node:assert'),fs=require('fs'),path=require('path');
const js=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8').replace(/\r/g,'');
const i=js.indexOf('  function abasOrdenadas('),fonte=js.slice(i,js.indexOf('\n  }\n',i)+4);
const ABAS=['inicio','controles','pc','jogos','musica','whatsapp','notas','personalizar','energia'].map(x=>[x]);
const ordem=o=>new Function('config','ABAS','FIXAS',fonte+'return abasOrdenadas();')({abasOrdem:o},ABAS,['inicio','personalizar']);
test('energia e ajustes no pé, notas antes delas',()=>{
  for(const o of [undefined,['controles','pc','musica','whatsapp','energia'],['energia','controles'],['notas','energia','pc']]){
    const r=ordem(o);assert.deepEqual(r.slice(-2),['energia','personalizar']);assert.equal(r[0],'inicio');assert.equal(new Set(r).size,ABAS.length);}
});
