'use strict';
// conta da calculadora e da pesquisa
const test=require('node:test'),assert=require('node:assert'),fs=require('fs'),path=require('path');
const js=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8').replace(/\r/g,'');
const i=js.indexOf('  function conta('),conta=new Function(js.slice(i,js.indexOf('\n  }\n',i)+4)+'return conta;')();
test('contas',()=>{
  for(const [t,r] of [['15*3',45],['1,5+2',3.5],['10÷4',2.5],['7−2×3',1],['2^10',1024],['200+10%',220],['200-10%',180],['50%*80',40],['200×10%',20],['100+50+10%',165],['7%3',1],['05+3',8],['0,1+0,2',.3],['(2+3)*4',20]])assert.equal(conta(t),r,t);
});
test('o que não é conta',()=>{for(const t of ['','12','1/0','2+','abc','alert(1)','1+a','(2','29/12/','10%'.slice(0,2)])assert.equal(conta(t),null,t);});
test('Energia fica à direita de Ajustes no pé do menu',()=>{const h=fs.readFileSync(path.join(__dirname,'../interface/index.html'),'utf8');assert(h.indexOf('id="busca-ajustes"')<h.indexOf('id="busca-energia"'));});
