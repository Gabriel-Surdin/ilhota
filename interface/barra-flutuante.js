// Barra da janela flutuante (0.10). Entra em todo site que a ilha abre; só aparece quando a janela está solta.
// Desenhada pela Ilhota por cima do site (sombra própria, sem mexer no site). Fala com a ilha por postMessage.
(function () {
  if (window.__ilhotaBarra || window.top !== window) return;
  var I = {"letra-mic": "<svg viewBox=\"0 0 256 256\" width=\"15\" height=\"15\" fill=\"currentColor\"><path d=\"M168,12A75.9,75.9,0,0,0,92.49,96.33L23.91,189.85a19.89,19.89,0,0,0,2,26l14.29,14.29a19.89,19.89,0,0,0,26,2l93.52-68.58A76,76,0,1,0,168,12Zm52,76a51.66,51.66,0,0,1-7.75,27.27L140.74,43.75A52,52,0,0,1,220,88ZM54.72,210.71l-9.43-9.43,56.19-76.63a76.46,76.46,0,0,0,29.87,29.87ZM116,88a51.63,51.63,0,0,1,7.75-27.27l71.51,71.51A52,52,0,0,1,116,88Z\"/></svg>", "tela-cheia": "<svg viewBox=\"0 0 256 256\" width=\"15\" height=\"15\" fill=\"currentColor\"><path d=\"M220,48V96a12,12,0,0,1-24,0V77l-35.51,35.52a12,12,0,0,1-17-17L179,60H160a12,12,0,0,1,0-24h48A12,12,0,0,1,220,48ZM95.51,143.51,60,179V160a12,12,0,0,0-24,0v48a12,12,0,0,0,12,12H96a12,12,0,0,0,0-24H77l35.52-35.51a12,12,0,0,0-17-17ZM208,148a12,12,0,0,0-12,12v19l-35.51-35.52a12,12,0,0,0-17,17L179,196H160a12,12,0,0,0,0,24h48a12,12,0,0,0,12-12V160A12,12,0,0,0,208,148ZM77,60H96a12,12,0,0,0,0-24H48A12,12,0,0,0,36,48V96a12,12,0,0,0,24,0V77l35.51,35.52a12,12,0,0,0,17-17Z\"/></svg>", "tela-normal": "<svg viewBox=\"0 0 256 256\" width=\"15\" height=\"15\" fill=\"currentColor\"><path d=\"M140,104V64a12,12,0,0,1,24,0V75l35.51-35.52a12,12,0,0,1,17,17L181,92h11a12,12,0,0,1,0,24H152A12,12,0,0,1,140,104Zm-36,36H64a12,12,0,0,0,0,24H75L39.51,199.51a12,12,0,0,0,17,17L92,181v11a12,12,0,0,0,24,0V152A12,12,0,0,0,104,140Zm77,24h11a12,12,0,0,0,0-24H152a12,12,0,0,0-12,12v40a12,12,0,0,0,24,0V181l35.51,35.52a12,12,0,0,0,17-17ZM104,52A12,12,0,0,0,92,64V75L56.49,39.51a12,12,0,0,0-17,17L75,92H64a12,12,0,0,0,0,24h40a12,12,0,0,0,12-12V64A12,12,0,0,0,104,52Z\"/></svg>", "pra-ilha": "<svg viewBox=\"0 0 256 256\" width=\"15\" height=\"15\" fill=\"currentColor\"><path d=\"M132,136v64a12,12,0,0,1-24,0V165L48.49,224.49a12,12,0,0,1-17-17L91,148H56a12,12,0,0,1,0-24h64A12,12,0,0,1,132,136ZM208,28H80A20,20,0,0,0,60,48V92a12,12,0,0,0,24,0V52H204V172H164a12,12,0,0,0,0,24h44a20,20,0,0,0,20-20V48A20,20,0,0,0,208,28Z\"/></svg>", "x": "<svg viewBox=\"0 0 256 256\" width=\"15\" height=\"15\" fill=\"currentColor\"><path d=\"M208.49,191.51a12,12,0,0,1-17,17L128,145,64.49,208.49a12,12,0,0,1-17-17L111,128,47.51,64.49a12,12,0,0,1,17-17L128,111l63.51-63.52a12,12,0,0,1,17,17L145,128Z\"/></svg>", "menor": "<svg viewBox=\"0 0 256 256\" width=\"15\" height=\"15\" fill=\"currentColor\"><path d=\"M228,128a12,12,0,0,1-12,12H40a12,12,0,0,1,0-24H216A12,12,0,0,1,228,128Z\"/></svg>"};
  var host, raiz, ligado = false, cheia = false, esconder = null, arr = null;
  function falar(o) { try { window.chrome.webview.postMessage(o); } catch (e) { } }
  // YouTube, Teams e outros não deixam montar a tela a partir de texto (Trusted Types): tudo é montado peça por peça
  var NS = 'http://www.w3.org/2000/svg';
  function attrs(e, a) { var r = /([\w:-]+)="([^"]*)"/g, x; while ((x = r.exec(a))) e.setAttribute(x[1], x[2]); }
  function icone(txt) {
    var svg = document.createElementNS(NS, 'svg'), abre = /<svg([^>]*)>/.exec(txt), re = /<(\w+)((?:\s+[\w:-]+="[^"]*")*)\s*\/?>/g, m;
    if (abre) attrs(svg, abre[1]);
    var corpo = txt.replace(/^<svg[^>]*>/, '').replace(/<\/svg>$/, '');
    while ((m = re.exec(corpo))) { var e = document.createElementNS(NS, m[1]); attrs(e, m[2]); svg.appendChild(e); }
    return svg;
  }
  function el(tag, props, filhos) {
    var e = document.createElement(tag); for (var k in props) e.setAttribute(k, props[k]);
    (filhos || []).forEach(function (f) { e.appendChild(typeof f === 'string' ? document.createTextNode(f) : f); }); return e;
  }
  function trocarIcone(b, txt) { while (b.firstChild) b.removeChild(b.firstChild); b.appendChild(icone(txt)); }
  function montar() {
    host = document.createElement('div');
    host.style.cssText = 'position:fixed;inset:0;pointer-events:none;z-index:2147483647';
    raiz = host.attachShadow({ mode: 'closed' });
    var estilo = document.createElement('style');
    estilo.textContent = ''
      + '.b{position:fixed;left:0;right:0;top:0;height:40px;display:flex;align-items:center;gap:8px;padding:0 10px;background:linear-gradient(180deg,rgba(0,0,0,.88),rgba(0,0,0,0));color:#fff;font:600 12px Inter,Segoe UI,system-ui,sans-serif;opacity:0;transition:opacity .2s;pointer-events:none;cursor:grab;user-select:none}'
      + '.b.on{opacity:1;pointer-events:auto}.b:active{cursor:grabbing}'
      + '.o{display:flex;gap:4px}.o i{width:4px;height:9px;border-radius:2px;background:#fff;display:block;animation:p 5s infinite}'
      + '@keyframes p{0%,46%,50%,100%{transform:scaleY(1)}48%{transform:scaleY(.1)}}'
      + '.t{flex:1;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}'
      + 'button{width:28px;height:28px;border:0;border-radius:8px;background:rgba(255,255,255,.14);color:#fff;display:grid;place-items:center;cursor:pointer;padding:0}'
      + 'button:hover{background:rgba(255,255,255,.28)}'
      + '.c{position:fixed;right:0;bottom:0;width:20px;height:20px;cursor:nwse-resize;pointer-events:none}.c.on{pointer-events:auto}'
      + '.c::after{content:"";position:absolute;right:5px;bottom:5px;width:8px;height:8px;border-right:2px solid rgba(255,255,255,.55);border-bottom:2px solid rgba(255,255,255,.55);border-radius:0 0 3px 0;opacity:0;transition:opacity .2s}'
      + '.c.on::after{opacity:1}';
    raiz.appendChild(estilo);
    raiz.appendChild(el('div', { class: 'b', id: 'b' }, [
      el('span', { class: 'o' }, [el('i'), el('i')]), el('span', { class: 't', id: 't' }),
      el('button', { id: 'letra', title: 'Letra flutuante' }, [icone(I['letra-mic'])]),
      el('button', { id: 'cheia', title: 'Tela cheia' }, [icone(I['tela-cheia'])]),
      el('button', { id: 'voltar', title: 'Voltar para a ilha' }, [icone(I['pra-ilha'])]),
      el('button', { id: 'fechar', title: 'Fechar (continua na ilha)' }, [icone(I.x)])]));
    raiz.appendChild(el('div', { class: 'c', id: 'c' }));
    (document.body || document.documentElement).appendChild(host);
    var b = raiz.getElementById('b'), c = raiz.getElementById('c');
    function botao(id, o) { raiz.getElementById(id).addEventListener('click', function (e) { e.stopPropagation(); falar({ ilhotaBarra: o }); }); }
    botao('letra', 'letra'); botao('voltar', 'voltar'); botao('fechar', 'fechar');
    raiz.getElementById('cheia').addEventListener('click', function (e) { e.stopPropagation(); falar({ ilhotaBarra: 'cheia' }); });
    b.addEventListener('dblclick', function (e) { if (!e.composedPath().some(function (x) { return x.tagName === 'BUTTON'; })) falar({ ilhotaBarra: 'cheia' }); });
    // arrastar e redimensionar: a ilha move a janela pelo quanto o mouse andou (na tela)
    function comecar(e, tipo) {
      if (e.button !== 0 || e.composedPath().some(function (x) { return x.tagName === 'BUTTON'; })) return;
      if (cheia && tipo === 'mover') return;
      e.preventDefault(); arr = { tipo: tipo, x: e.screenX, y: e.screenY };
      try { e.target.setPointerCapture(e.pointerId); } catch (x) { }
      falar({ ilhotaBarra: 'inicio', tipo: tipo });
    }
    b.addEventListener('pointerdown', function (e) { comecar(e, 'mover'); });
    c.addEventListener('pointerdown', function (e) { comecar(e, 'tamanho'); });
    function mover(e) { if (!arr) return; var k = window.devicePixelRatio || 1; falar({ ilhotaBarra: 'passo', dx: Math.round((e.screenX - arr.x) * k), dy: Math.round((e.screenY - arr.y) * k) }); }
    function soltar() { if (!arr) return; arr = null; falar({ ilhotaBarra: 'soltou' }); }
    b.addEventListener('pointermove', mover); c.addEventListener('pointermove', mover);
    b.addEventListener('pointerup', soltar); c.addEventListener('pointerup', soltar);
    b.addEventListener('pointercancel', soltar); c.addEventListener('pointercancel', soltar);
    // aparece com o mouse perto do topo; some sozinha
    document.addEventListener('mousemove', function (e) {
      if (!ligado) return;
      var perto = e.clientY < 70 || arr;
      b.classList.toggle('on', !!perto); c.classList.add('on');
      clearTimeout(esconder); esconder = setTimeout(function () { if (!arr) { b.classList.remove('on'); c.classList.remove('on'); } }, 1800);
    }, true);
    document.addEventListener('mouseleave', function () { if (!arr) { b.classList.remove('on'); c.classList.remove('on'); } });
  }
  window.__ilhotaBarra = function (on, titulo, musica, emCheia) {
    if (!host) montar();
    ligado = on; cheia = !!emCheia;
    host.style.display = on ? 'block' : 'none';
    raiz.getElementById('t').textContent = titulo || '';
    raiz.getElementById('letra').style.display = musica ? '' : 'none';
    trocarIcone(raiz.getElementById('cheia'), cheia ? I['tela-normal'] : I['tela-cheia']);
    raiz.getElementById('cheia').title = cheia ? 'Sair da tela cheia' : 'Tela cheia';
    raiz.getElementById('b').classList.toggle('on', on);
    clearTimeout(esconder); if (on) esconder = setTimeout(function () { raiz.getElementById('b').classList.remove('on'); }, 2500);
  };
})();
