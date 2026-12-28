'use strict';
// tamanho e distância dos ícones são medidas separadas, e o número fica preso ao desenho, dentro da ilha e sem tocar o vizinho
const test=require('node:test'),assert=require('node:assert'),fs=require('fs'),path=require('path');
const js=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8').replace(/\r/g,'');
const pega=n=>{const i=js.indexOf('  function '+n+'(');assert(i>0,n);return js.slice(i,js.indexOf('\n  }\n',i)+4);};
const {medidasIlha,medidasDock}=new Function(pega('medidasIlha')+pega('medidasDock')+'return {medidasIlha,medidasDock};')();
test('a distância não muda o tamanho e o tamanho muda o desenho',()=>{
  for(let ico=20;ico<40;ico+=4){const a=medidasIlha({alt:44,ico,dist:14}),b=medidasIlha({alt:44,ico,dist:40}),c=medidasIlha({alt:44,ico:ico+4,dist:14});
    assert.equal(a.g,b.g);assert.equal(a.im,b.im);assert(c.g>a.g&&c.im>a.im);
    assert.equal(b.caixa+b.vao-b.g,40);assert.equal(a.caixa+a.vao-a.g,14);}
});
test('o número cabe na altura e não alcança o vizinho',()=>{
  for(let alt=32;alt<=60;alt++)for(let ico=20;ico<=40;ico++)for(let dist=14;dist<=40;dist++){const m=medidasIlha({alt,ico,dist}),q=[alt,ico,dist].join();
    assert(m.ny+m.num/2<=alt/2,q);assert(m.ay+m.num/2<=alt/2,q);
    assert(m.nx+m.num/2<=m.g/2+dist,q);assert(m.ax+m.num/2<=m.im/2+m.caixaApp-m.im+m.vaoApp,q);}
  for(let alt=36;alt<=80;alt++){const d=medidasDock(alt),ico=alt-18;assert(d['--num-ay']+d['--num']/2<=alt/2,alt);assert(d['--num-x']+d['--num']/2<=ico+4-d['--ico-g']/2,alt);assert(d['--num-ax']+d['--num']/2<=ico+4-ico*.37,alt);}
});
