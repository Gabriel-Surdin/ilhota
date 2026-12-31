'use strict';
// 0.37.1: o número de janelas do último app cabe na folga da fileira da dock (sem ela era cortado e fazia a seta aparecer com espaço sobrando)
const test=require('node:test'),assert=require('node:assert'),fs=require('fs'),path=require('path');
const le=f=>fs.readFileSync(path.join(__dirname,'../interface',f),'utf8').replace(/\r/g,''),js=le('app.js'),css=le('estilo.css');
const i=js.indexOf('  function medidasDock('),medidasDock=new Function(js.slice(i,js.indexOf('\n  }\n',i)+4)+'return medidasDock;')();
test('o número do último app não passa da folga dos lados, em todos os tamanhos',()=>{
  const m=css.match(/\.dock #apps-lista \{[^}]*padding: 4px (\d+)px; margin: 0 -(\d+)px/);assert(m);assert.equal(m[1],m[2]); // a folga não alarga a dock
  for(let alt=36;alt<=80;alt++){const d=medidasDock(alt),ico=alt-18;assert(d['--num-ax']+d['--num']/2-ico/2<=+m[1],alt);}
  assert(js.includes('* passo + '+(2*m[1]-4)+" + 'px'")); // a largura máxima conta a folga
});
