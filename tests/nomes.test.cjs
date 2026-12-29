'use strict';
// dois nomes iguais no mesmo nível de um arquivo: o segundo apaga o primeiro sem avisar
const test=require('node:test'),assert=require('node:assert'),fs=require('fs'),path=require('path'),I=path.join(__dirname,'../interface');
function nomes(js){ // só o que está declarado com dois espaços de recuo (o nível do arquivo)
  const l=[];for(const x of js.replace(/\r/g,'').split('\n')){let m=/^  (?:async )?function ([\w$]+)\(/.exec(x);if(m){l.push([m[1],'f']);continue;}
    m=/^  var (.*)/.exec(x);if(!m)continue;let s='',n=0,q='';for(const c of m[1].replace(/\/\/ .*$/,'').replace(/\\./g,'')){if(q){if(c===q)q='';continue;}if(/['"`]/.test(c)){q=c;continue;}if(/[([{]/.test(c))n++;if(!n)s+=c;if(/[)\]}]/.test(c))n--;}
    s.split(';')[0].split(',').forEach(p=>{const v=/^\s*([\w$]+)\s*(=|$)/.exec(p);if(v)l.push([v[1],'v']);});}
  return l;
}
for(const a of ['app.js','trocas.js','notas.js','mesa.js','explorador.js'])test('nenhum nome repetido em '+a,()=>{
  const l=nomes(fs.readFileSync(path.join(I,a),'utf8')),tem=new Map(),rep=[];for(const [n,t] of l){if(tem.has(n)&&(t==='f'||tem.get(n)==='f'))rep.push(n);tem.set(n,t);}
  assert.deepEqual(rep,[]);
});
