// 0.28: o que a Ilhota faz no lugar do Windows, em cima da tela: volume e brilho, print, copiados (Win+V) e encaixe.
// Cada peça é uma caixa própria. window.pecasIlha vem do app.js (o mesmo enviar, os mesmos ícones e a mesma área de clique).
(function () {
  'use strict';
  var P = window.pecasIlha, svg = P.svg, esc = P.esc, enviar = P.enviar, K = function () { return window.devicePixelRatio || 1; };
  function caixa(id, papel, nome) { var e = document.createElement('div'); e.id = id; e.className = 'tc ' + id; e.hidden = true; if (papel) e.setAttribute('role', papel); e.setAttribute('aria-label', nome); document.body.appendChild(e); return e; }
  function parte(e, r) { return P.parteDe({ x: e.offsetLeft, y: e.offsetTop, w: e.offsetWidth, h: e.offsetHeight }, r); }
  // logo abaixo da ilha (ou acima, se ela mora embaixo)
  function junto(e, vao) { var l = P.lugar(), h = document.body.classList.contains('visita') ? 0 : P.alturaIlha(); e.style.left = Math.max(8, Math.min(innerWidth - e.offsetWidth - 8, l.cx - e.offsetWidth / 2)) + 'px'; e.style.top = Math.round(l.cima ? innerHeight - l.ib - h - vao - e.offsetHeight : l.iy + h + vao) + 'px'; }

  // ---------------------------------------------------------------- volume e brilho
  var osd = caixa('osd', 'status', 'Volume'), osdFim = null;
  osd.innerHTML = '<span class="osd-ic"></span><i class="osd-barra"><b></b></i><span class="osd-num"></span>';
  function mostrarOsd(d) {
    if (!print.hidden) return; osd.classList.remove('recado');
    var sem = d.v < 0, novo = osd.hidden; osd.hidden = false;
    osd.querySelector('.osd-ic').innerHTML = svg(d.tipo === 'brilho' ? 'sol' : d.mudo || !d.v ? 'mudo' : 'som', 19);
    osd.classList.toggle('mudo', !!d.mudo); osd.classList.toggle('sem', sem);
    osd.querySelector('b').style.width = Math.max(0, d.v) + '%'; osd.querySelector('.osd-num').textContent = sem ? 'Este monitor não deixa' : d.mudo ? 'Mudo' : d.v;
    osdFica(novo, 1500);
  }
  function osdFica(novo, ms) {
    junto(osd, 10); if (novo) enviar({ tipo: 'topo' }); P.reenviar();
    clearTimeout(osdFim); osdFim = setTimeout(function () { osd.classList.add('saindo'); osdFim = setTimeout(function () { osd.hidden = true; osd.classList.remove('saindo'); P.reenviar(); }, 180); }, ms); osd.classList.remove('saindo');
  }
  // um recado curto no mesmo lugar (print copiado, texto copiado)
  function recado(t) { var novo = osd.hidden; osd.hidden = false; osd.classList.remove('sem', 'mudo'); osd.classList.add('recado'); osd.querySelector('.osd-ic').innerHTML = svg('check', 18); osd.querySelector('.osd-num').textContent = t; osdFica(novo, 2600); }

  // ---------------------------------------------------------------- copiados: Win+V
  var colar = caixa('colar', 'dialog', 'Copiados'), clLista = [], clVe = [], clSel = 0;
  colar.innerHTML = '<label class="cl-busca">' + svg('busca', 16) + '<input id="cl-q" autocomplete="off" spellcheck="false" placeholder="Procurar no que você copiou" aria-label="Procurar no que você copiou"><button class="cl-limpar" type="button">Limpar</button></label><div class="cl-lista" role="listbox"></div>';
  var clQ = colar.querySelector('input'), clL = colar.querySelector('.cl-lista');
  function abrirColar(l) {
    if (!colar.hidden) { fecharColar(true); return; }
    P.fechar(); clLista = l || []; clQ.value = ''; clSel = 0; colar.hidden = false; colar.style.height = Math.min(440, innerHeight - 160) + 'px'; clDesenhar(); junto(colar, 10); P.reenviar(); enviar({ tipo: 'painel', aberto: true }); clQ.focus();
  }
  function clDesenhar() {
    colar.querySelector('.cl-limpar').hidden = !clLista.some(function (c) { return !c.fixo; });
    var q = P.norm(clQ.value.trim()); clVe = clLista.filter(function (c) { return !q || P.norm(c.texto || '').indexOf(q) >= 0; }); clSel = Math.max(0, Math.min(clSel, clVe.length - 1));
    clL.innerHTML = clVe.length ? clVe.map(function (c, i) {
      return '<button class="cl-item' + (i === clSel ? ' sel' : '') + (c.fixo ? ' fixo' : '') + '" role="option" aria-selected="' + (i === clSel) + '" tabindex="-1" data-i="' + i + '">' + (c.tipo === 'imagem' ? '<i class="cl-img" style="background-image:url(' + c.mini + ')"></i><span class="fraco">Imagem ' + esc(c.texto) + '</span>' : (c.tipo === 'link' ? svg('link', 15) : '') + '<span class="cl-txt">' + esc(c.texto.slice(0, 400)) + '</span>') + '<span class="cl-acoes"><i class="cl-fixar" data-cl="copiadoFixar" title="' + (c.fixo ? 'Desafixar' : 'Fixar') + '">' + svg('alfinete', 14, c.fixo) + '</i><i data-cl="copiadoTirar" title="Remover">' + svg('x', 13) + '</i></span></button>';
    }).join('') : '<p class="cl-vazio">' + (clLista.length ? 'Nada com esse nome.' : 'O que você copiar aparece aqui.') + '</p>';
    var s = clL.querySelector('.sel'); if (s) s.scrollIntoView({ block: 'nearest' });
  }
  function fecharColar(volta) { if (colar.hidden) return; colar.hidden = true; P.reenviar(); if (volta) enviar({ tipo: 'colar' }); }
  function clEscolher(i) { var c = clVe[i]; if (!c) return; colar.hidden = true; P.reenviar(); enviar({ tipo: 'colar', id: c.id }); }
  clQ.addEventListener('input', function () { clSel = 0; clDesenhar(); });
  colar.addEventListener('keydown', function (e) {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { clSel += e.key === 'ArrowDown' ? 1 : -1; if (clSel < 0) clSel = clVe.length - 1; if (clSel >= clVe.length) clSel = 0; clDesenhar(); }
    else if (e.key === 'Enter') clEscolher(clSel); else if (e.key === 'Escape') fecharColar(true); else return;
    e.preventDefault(); e.stopPropagation();
  });
  clL.addEventListener('mousemove', function (e) { var b = e.target.closest('[data-i]'); if (b && +b.dataset.i !== clSel) { clSel = +b.dataset.i; clL.querySelectorAll('.cl-item').forEach(function (x, i) { x.classList.toggle('sel', i === clSel); }); } });
  // fixar, remover e limpar: o programa muda a lista e manda de volta (copiados)
  function copiados(l) { clLista = l || []; if (!colar.hidden) { var y = clL.scrollTop; clDesenhar(); clL.scrollTop = y; } }
  colar.querySelector('.cl-limpar').addEventListener('click', function (e) { e.preventDefault(); enviar({ tipo: 'copiadosLimpar' }); clQ.focus(); });
  clL.addEventListener('click', function (e) { var a = e.target.closest('[data-cl]'); if (a) { enviar({ tipo: a.dataset.cl, id: clVe[+a.closest('[data-i]').dataset.i].id }); clQ.focus(); return; } var b = e.target.closest('[data-i]'); if (b) clEscolher(+b.dataset.i); });

  // ---------------------------------------------------------------- encaixe
  var DESENHOS = [[[0, 0, .5, 1], [.5, 0, .5, 1]], [[0, 0, 2 / 3, 1], [2 / 3, 0, 1 / 3, 1]], [[0, 0, 1 / 3, 1], [1 / 3, 0, 1 / 3, 1], [2 / 3, 0, 1 / 3, 1]], [[0, 0, .5, 1], [.5, 0, .5, .5], [.5, .5, .5, .5]], [[0, 0, .5, .5], [.5, 0, .5, .5], [0, .5, .5, .5], [.5, .5, .5, .5]], [[.18, .08, .64, .84]], [[0, 0, 1, 1]]];
  var enc = caixa('enc', 'menu', 'Encaixar a janela'), prev = caixa('enc-prev', '', ''), encTecla = false, encSel = -1, encLivre = null, encZ = [], encG = [], prevAlvo = null, prevAntes = null, prevFim = null; prev.setAttribute('aria-hidden', 'true');
  enc.innerHTML = DESENHOS.map(function (d, g) { return '<div class="enc-d">' + d.map(function (z) { var n = encZ.push(z) - 1; encG[n] = g; return '<button class="enc-z" role="menuitem" tabindex="-1" data-z="' + n + '" aria-label="' + Math.round(z[2] * 100) + '% da largura, ' + Math.round(z[3] * 100) + '% da altura" style="left:' + z[0] * 100 + '%;top:' + z[1] * 100 + '%;width:' + z[2] * 100 + '%;height:' + z[3] * 100 + '%"><i></i></button>'; }).join('') + '</div>'; }).join('');
  function mostrarEncaixe(sim, tecla, livre) {
    if (!sim) { if (enc.hidden) return; enc.hidden = prev.hidden = true; prevAlvo = prevAntes = null; document.body.classList.remove('encaixando'); P.reenviar(); return; }
    P.fechar(); encTecla = !!tecla; encMouse = null; encSel = -1; var k = K(); encLivre = livre ? { x: livre.x / k, y: livre.y / k, w: livre.w / k, h: livre.h / k } : { x: 0, y: 0, w: innerWidth, h: innerHeight };
    enc.hidden = false; enc.style.left = (innerWidth - enc.offsetWidth) / 2 + 'px'; enc.style.top = '10px'; document.body.classList.add('encaixando'); encMarcar(tecla ? 0 : -1); enviar({ tipo: 'topo' }); P.reenviar();
    // pela posição final: medindo o que está na tela, a animação de descida deslocava a área que sente o mouse
    var X = enc.offsetLeft, Y = enc.offsetTop, l = [].map.call(enc.querySelectorAll('.enc-z'), function (b, i) { var d = b.parentNode, z = encZ[i]; return { g: encG[i], px: Math.round((X + d.offsetLeft + b.offsetLeft) * k), py: Math.round((Y + d.offsetTop + b.offsetTop) * k), pw: Math.round(b.offsetWidth * k), ph: Math.round(b.offsetHeight * k), x: z[0], y: z[1], w: z[2], h: z[3] }; });
    enviar({ tipo: 'encaixe', zonas: l }); if (tecla) { enviar({ tipo: 'painel', aberto: true }); enc.tabIndex = -1; enc.focus(); }
  }
  // a mesma conta do programa: folga inteira na beira, metade entre duas janelas
  function onde(z, a, v) { var x1 = a.x + a.w * z[0] + (z[0] < .01 ? v : v / 2), y1 = a.y + a.h * z[1] + (z[1] < .01 ? v : v / 2), x2 = a.x + a.w * (z[0] + z[2]) - (z[0] + z[2] > .99 ? v : v / 2), y2 = a.y + a.h * (z[1] + z[3]) - (z[1] + z[3] > .99 ? v : v / 2); if (z[2] > .99 && z[3] > .99) return { x: a.x, y: a.y, w: a.w, h: a.h }; return { x: x1, y: y1, w: x2 - x1, h: y2 - y1 }; }
  // mostra na tela onde a janela vai ficar
  function encMarcar(i) {
    encSel = i; enc.querySelectorAll('.enc-z').forEach(function (b, n) { b.classList.toggle('sel', n === i); }); prev.hidden = i < 0;
    if (i >= 0) porPrev(onde(encZ[i], encLivre, P.vao())); else prevAlvo = prevAntes = null;
    P.reenviar();
  }
  function porPrev(r) {
      // a área que a tela mostra é a da posição final junto com a de antes; se seguisse a animação, o retângulo saía cortado
      prevAntes = prevAlvo; prevAlvo = r; clearTimeout(prevFim); prevFim = setTimeout(function () { prevAntes = null; P.reenviar(); }, 260);
      if (!prevAntes) prev.style.transition = 'none'; prev.style.left = r.x + 'px'; prev.style.top = r.y + 'px'; prev.style.width = r.w + 'px'; prev.style.height = r.h + 'px'; if (!prevAntes) { prev.offsetWidth; prev.style.transition = ''; }
  }
  // arrastando na beira da tela, sem a barra: só o retângulo de onde ela vai ficar
  function encaixeBorda(z, livre) {
    if (!enc.hidden) return; if (!z) { prev.hidden = true; prevAlvo = prevAntes = null; P.reenviar(); return; }
    var k = K(), novo = prev.hidden; prev.hidden = false; porPrev(onde(z, { x: livre.x / k, y: livre.y / k, w: livre.w / k, h: livre.h / k }, P.vao())); if (novo) enviar({ tipo: 'topo' }); P.reenviar();
  }
  // mouse parado onde a caixa apareceu não escolhe nada: só vale quando ele se mexe
  var encMouse = null;
  enc.addEventListener('mousemove', function (e) { if (!encTecla) return; if (!encMouse) encMouse = { x: e.screenX, y: e.screenY }; if (Math.abs(e.screenX - encMouse.x) + Math.abs(e.screenY - encMouse.y) < 3) return; var b = e.target.closest('[data-z]'); if (b && +b.dataset.z !== encSel) encMarcar(+b.dataset.z); });
  function encFim(i) { mostrarEncaixe(false); enviar({ tipo: 'encaixe', i: i }); }
  enc.addEventListener('click', function (e) { var b = e.target.closest('[data-z]'); if (b && encTecla) encFim(+b.dataset.z); });
  enc.addEventListener('keydown', function (e) {
    var d = { ArrowRight: 1, ArrowDown: 1, Tab: e.shiftKey ? -1 : 1, ArrowLeft: -1, ArrowUp: -1 }[e.key];
    if (d) encMarcar((encSel + d + encZ.length) % encZ.length); else if (e.key === 'Enter') encFim(encSel); else if (e.key === 'Escape') encFim(-1); else return;
    e.preventDefault(); e.stopPropagation();
  });

  // ---------------------------------------------------------------- completar: outro app para o espaço que sobrou
  var comp = caixa('comp', 'dialog', 'Escolha o que fica aqui'), cpItens = [], cpR = null, cpT = null;
  function completar(d) {
    clearTimeout(cpT); if (!d) { if (comp.hidden) return; comp.hidden = true; comp.innerHTML = ''; enviar({ tipo: 'miniaturas', itens: [] }); P.reenviar(); return; }
    var k = K(); cpItens = d.itens; cpR = d.ret; comp.style.left = d.ret.x / k + 'px'; comp.style.top = d.ret.y / k + 'px'; comp.style.width = d.ret.w / k + 'px'; comp.style.height = d.ret.h / k + 'px';
    var w = d.ret.w / k - 40, n = Math.max(1, Math.min(d.itens.length, w > 760 ? 3 : w > 440 ? 2 : 1, 3));
    comp.innerHTML = '<div class="cp-cab"><b>O que fica aqui?</b><button class="cp-x" data-cp="-1" aria-label="Deixar vazio">' + svg('x', 14) + '</button></div><div class="cp-g" style="grid-template-columns:repeat(' + n + ',minmax(0,1fr))">' + d.itens.map(function (j, i) { return '<button class="cp-i" data-cp="' + i + '"><span class="cp-t"><i' + (j.icone ? ' style="background-image:url(' + j.icone + ')"' : '') + '></i><span>' + esc(j.titulo) + '</span></span><span class="cp-f" data-f="' + i + '"' + (j.foto ? ' style="background-image:url(' + j.foto + ')"' : j.min && j.icone ? ' style="background-image:url(' + j.icone + ');background-size:44px"' : '') + '></span></button>'; }).join('') + '</div>';
    comp.hidden = false; enviar({ tipo: 'topo' }); P.reenviar(); enviar({ tipo: 'painel', aberto: true }); comp.tabIndex = -1; comp.focus(); cpT = setTimeout(cpVivas, 200);
  }
  // as miniaturas vivas são desenhadas pelo Windows por cima: só as que estão inteiras à vista
  function cpVivas() {
    if (comp.hidden) return; var k = K(), g = comp.querySelector('.cp-g').getBoundingClientRect();
    enviar({ tipo: 'miniaturas', itens: [].map.call(comp.querySelectorAll('.cp-f'), function (f) { var j = cpItens[+f.dataset.f], r = f.getBoundingClientRect(); return j.min || r.top < g.top - 1 || r.bottom > g.bottom + 1 ? null : { id: j.id, x: Math.round(r.left * k), y: Math.round(r.top * k), w: Math.round(r.width * k), h: Math.round(r.height * k) }; }).filter(Boolean) });
  }
  comp.addEventListener('scroll', function () { enviar({ tipo: 'miniaturas', itens: [] }); clearTimeout(cpT); cpT = setTimeout(cpVivas, 120); }, true);
  function cpFim(i) { if (comp.hidden) return; var j = cpItens[i]; completar(null); enviar({ tipo: 'completar', id: j ? j.id : null }); }
  comp.addEventListener('click', function (e) { var b = e.target.closest('[data-cp]'); if (b) cpFim(+b.dataset.cp); });
  comp.addEventListener('keydown', function (e) {
    if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); cpFim(-1); return; }
    var d = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[e.key]; if (!d) return; var l = comp.querySelectorAll('.cp-i'), i = [].indexOf.call(l, document.activeElement); if (l.length) l[i < 0 ? 0 : (i + d + l.length) % l.length].focus(); e.preventDefault(); e.stopPropagation();
  });

  // ---------------------------------------------------------------- print
  var CORES = ['#ff3b30', '#ffd60a', '#30d158', '#0a84ff', '#ffffff', '#000000'];
  var FERR = [['mover', 'mouse', 'Mudar o pedaço'], ['seta', 'seta', 'Seta'], ['ret', 'ret', 'Quadro'], ['lapis', 'lapis', 'Lápis'], ['marca', 'marca', 'Marca-texto'], ['texto', 'textoic', 'Escrever'], ['borra', 'borra', 'Esconder']];
  var print = caixa('print', 'dialog', 'Print da tela'), foto = null, sel = null, ferr = 'mover', cor = CORES[0], tracos = [], gesto = null, alvo = null, fimEm = null, tela = null, longe = null, avisa = 0;
  // 0.34: todas as telas juntas. As medidas são em pixels da área de trabalho inteira; cada tela desenha o seu pedaço e conta às outras o que mudou.
  // fimEm = ponto onde o último gesto acabou (a barra aparece nessa tela); tela = a tela em que o mouse está; longe = gesto que está acontecendo em outra tela
  print.innerHTML = '<img class="pr-foto" alt="" draggable="false"><canvas class="pr-risco"></canvas><div class="pr-alvo" hidden></div><div class="pr-sel" hidden><i></i><i></i><i></i><i></i><span class="pr-tam"></span></div><div class="pr-dica">Arraste para escolher um pedaço, ou clique numa janela<span>Enter: esta tela</span><span class="pr-todas">Ctrl+A: todas as telas</span><span>Esc: sair</span></div><div class="pr-barra" hidden></div>';
  var imgEl = print.querySelector('img'), risco = print.querySelector('canvas'), selEl = print.querySelector('.pr-sel'), alvoEl = print.querySelector('.pr-alvo'), barra = print.querySelector('.pr-barra'), dica = print.querySelector('.pr-dica'), rx = risco.getContext('2d');
  function abrirPrint(d) {
    if (!d) { if (print.hidden) return; print.hidden = true; imgEl.removeAttribute('src'); document.body.classList.remove('printando'); foto = null; P.reenviar(); return; }
    P.fechar(); foto = d; sel = null; alvo = null; tracos = []; gesto = null; fimEm = null; longe = null; tela = null; ferr = 'mover'; var k = K(); print.querySelector('.pr-todas').hidden = d.telas.length < 2;
    print.hidden = false; print.classList.add('chegando'); document.body.classList.add('printando');
    imgEl.style.width = d.w / k + 'px'; imgEl.style.height = d.h / k + 'px'; imgEl.style.top = (d.dy || 0) / k + 'px';
    imgEl.onload = function () { print.classList.remove('chegando'); }; imgEl.src = d.img;
    risco.width = d.w; risco.height = d.h; risco.style.width = d.w / k + 'px'; risco.style.height = d.h / k + 'px'; risco.style.top = (d.dy || 0) / k + 'px';
    enviar({ tipo: 'topo' }); prPintar(); P.reenviar(); print.tabIndex = -1; print.focus();
  }
  // o ponto na área de trabalho; fora de qualquer tela, o lugar mais perto dentro de uma
  function pt(e) {
    var k = K(), x = e.clientX * k + foto.x, y = e.clientY * k - (foto.dy || 0) + foto.y, m = null, md = 1 / 0;
    foto.telas.forEach(function (t) { var q = { x: Math.max(t.x, Math.min(t.x + t.w, x)), y: Math.max(t.y, Math.min(t.y + t.h, y)) }, d = Math.hypot(q.x - x, q.y - y); if (d < md) { md = d; m = q; } });
    return m;
  }
  function todas() { var x = 1 / 0, y = 1 / 0, r = -1 / 0, b = -1 / 0; foto.telas.forEach(function (t) { x = Math.min(x, t.x); y = Math.min(y, t.y); r = Math.max(r, t.x + t.w); b = Math.max(b, t.y + t.h); }); return { x: x, y: y, w: r - x, h: b - y }; }
  function prenda() { var u = todas(); sel.x = Math.max(u.x, Math.min(u.x + u.w - sel.w, sel.x)); sel.y = Math.max(u.y, Math.min(u.y + u.h - sel.h, sel.y)); }
  function minha(p) { return p.x >= foto.x && p.x < foto.x + foto.w && p.y >= foto.y && p.y < foto.y + foto.h; }
  function barraAqui() { if (!fimEm || foto.telas.length < 2) return true; var u = { x: fimEm.x - .01, y: fimEm.y - .01 }; return minha(fimEm) || (minha(u) && !foto.telas.some(function (t) { return fimEm.x >= t.x && fimEm.x < t.x + t.w && fimEm.y >= t.y && fimEm.y < t.y + t.h; })); }
  function avisar() {
    if (!foto || foto.telas.length < 2 || avisa) return;
    avisa = requestAnimationFrame(function () {
      avisa = 0; if (!foto) return; var e = { sel: sel, alvo: alvo, ferr: ferr, cor: cor, onde: fimEm, tela: tela, gesto: gesto ? { modo: gesto.modo, a: gesto.a } : null };
      if (!gesto || gesto.modo === 'traco') e.tracos = tracos.concat(gesto && gesto.t ? [gesto.t] : []); enviar({ tipo: 'printVer', e: e });
    });
  }
  function chegou(e) {
    if (!foto || (gesto && !e.gesto)) return; gesto = null; sel = e.sel; alvo = e.alvo; ferr = e.ferr; cor = e.cor; fimEm = e.onde; tela = e.tela; longe = e.gesto; if (e.tracos) tracos = e.tracos; prPintar();
  }
  function prDesenhar() { prPintar(); avisar(); }
  function norma(a, b) { return { x: Math.min(a.x, b.x), y: Math.min(a.y, b.y), w: Math.abs(a.x - b.x), h: Math.abs(a.y - b.y) }; }
  function caixaDe(e, r) { var k = K(); e.hidden = !r; if (!r) return; e.style.left = (r.x - foto.x) / k + 'px'; e.style.top = (r.y - foto.y + (foto.dy || 0)) / k + 'px'; e.style.width = r.w / k + 'px'; e.style.height = r.h / k + 'px'; }
  function prPintar() {
    var k = K(), mexe = gesto || longe; caixaDe(selEl, sel); caixaDe(alvoEl, !sel && !mexe && alvo ? alvo : null); dica.hidden = !!sel || !!mexe; print.classList.toggle('com-sel', !!sel || (!mexe && !!alvo));
    print.dataset.ferr = sel ? ferr : 'mover';
    if (sel) selEl.querySelector('.pr-tam').textContent = Math.round(sel.w) + ' × ' + Math.round(sel.h);
    rx.setTransform(1, 0, 0, 1, 0, 0); rx.clearRect(0, 0, risco.width, risco.height); rx.setTransform(1, 0, 0, 1, -foto.x, -foto.y); tracos.concat(gesto && gesto.t ? [gesto.t] : []).forEach(function (t) { pintar(rx, t, true); });
    var pronta = sel && !(mexe && mexe.modo !== 'traco') && barraAqui(); barra.hidden = !pronta;
    if (pronta) {
      if (!barra.firstChild) barra.innerHTML = '<div class="pr-g">' + FERR.map(function (f) { return '<button data-f="' + f[0] + '" aria-label="' + f[2] + '" title="' + f[2] + '">' + svg(f[1], 18) + '</button>'; }).join('') + '</div><div class="pr-g pr-cores">' + CORES.map(function (c) { return '<button data-c="' + c + '" aria-label="Cor" style="--c:' + c + '"></button>'; }).join('') + '</div><div class="pr-g"><button data-a="desfazer" aria-label="Desfazer" title="Desfazer">' + svg('desfazer', 17) + '</button></div><div class="pr-g"><button data-a="texto" class="pr-t">Copiar o texto</button><button data-a="salvar" class="pr-t">Salvar</button><button data-a="copiar" class="pr-t pr-forte">Copiar</button></div>';
      barra.querySelectorAll('[data-f]').forEach(function (b) { b.classList.toggle('on', b.dataset.f === ferr); }); barra.querySelectorAll('[data-c]').forEach(function (b) { b.classList.toggle('on', b.dataset.c === cor); }); barra.querySelector('[data-a=desfazer]').disabled = !tracos.length;
      var bx = Math.max(8, Math.min(innerWidth - barra.offsetWidth - 8, (sel.x + sel.w - foto.x) / k - barra.offsetWidth)), by = (sel.y + sel.h - foto.y + (foto.dy || 0)) / k + 10;
      if (by + barra.offsetHeight > innerHeight - 8) by = (sel.y - foto.y + (foto.dy || 0)) / k - barra.offsetHeight - 10; if (by < 8 || by + barra.offsetHeight > innerHeight - 8) by = innerHeight - barra.offsetHeight - 16;
      barra.style.left = bx + 'px'; barra.style.top = by + 'px';
    }
  }
  function pintar(c, t, naTela) {
    var k = t.k || K(), g = t.g || 4 * k; c.save(); c.lineCap = c.lineJoin = 'round'; c.strokeStyle = c.fillStyle = t.cor; c.lineWidth = g;
    if (t.f === 'borra') { if (naTela) { c.imageSmoothingEnabled = false; var r = t.r, w = Math.max(1, Math.round(r.w / 14)), h = Math.max(1, Math.round(r.h / 14)); if (r.w > 2 && r.h > 2) { var m = document.createElement('canvas'); m.width = w; m.height = h; m.getContext('2d').drawImage(imgEl, r.x - foto.x, r.y - foto.y, r.w, r.h, 0, 0, w, h); c.drawImage(m, r.x, r.y, r.w, r.h); } } }
    else if (t.f === 'ret') { c.lineWidth = g; c.strokeRect(t.r.x, t.r.y, t.r.w, t.r.h); }
    else if (t.f === 'seta') { var a = Math.atan2(t.b.y - t.a.y, t.b.x - t.a.x), l = 18 * k, d = Math.hypot(t.b.x - t.a.x, t.b.y - t.a.y); if (d > 4) { l = Math.min(l, d * .6); c.beginPath(); c.moveTo(t.a.x, t.a.y); c.lineTo(t.b.x - Math.cos(a) * l * .7, t.b.y - Math.sin(a) * l * .7); c.stroke(); c.beginPath(); c.moveTo(t.b.x, t.b.y); c.lineTo(t.b.x - l * Math.cos(a - .5), t.b.y - l * Math.sin(a - .5)); c.lineTo(t.b.x - l * Math.cos(a + .5), t.b.y - l * Math.sin(a + .5)); c.closePath(); c.fill(); } }
    else if (t.f === 'texto') { c.font = '600 ' + 22 * k + 'px Inter, sans-serif'; c.textBaseline = 'top'; c.lineWidth = 4 * k; c.strokeStyle = t.cor === '#ffffff' || t.cor === '#ffd60a' ? 'rgba(0,0,0,.75)' : 'rgba(255,255,255,.85)'; t.txt.split('\n').forEach(function (x, i) { c.strokeText(x, t.a.x, t.a.y + i * 28 * k); c.fillText(x, t.a.x, t.a.y + i * 28 * k); }); }
    else { if (t.f === 'marca') { c.globalAlpha = .4; c.lineWidth = 18 * k; } c.beginPath(); t.p.forEach(function (q, i) { if (i) c.lineTo(q.x, q.y); else c.moveTo(q.x, q.y); }); if (t.p.length === 1) c.lineTo(t.p[0].x + .1, t.p[0].y); c.stroke(); }
    c.restore();
  }
  function canto(p) { var k = K(), l = [[sel.x, sel.y], [sel.x + sel.w, sel.y], [sel.x + sel.w, sel.y + sel.h], [sel.x, sel.y + sel.h]]; for (var i = 0; i < 4; i++) if (Math.abs(p.x - l[i][0]) < 14 * k && Math.abs(p.y - l[i][1]) < 14 * k) return { x: l[(i + 2) % 4][0], y: l[(i + 2) % 4][1] }; return null; }
  function dentro(p) { return sel && p.x >= sel.x && p.y >= sel.y && p.x <= sel.x + sel.w && p.y <= sel.y + sel.h; }
  print.addEventListener('pointerdown', function (e) {
    if (e.target.closest('.pr-barra, .pr-escreve')) return; if (escreve) { escreve.blur(); return; }
    if (e.button === 2) { if (sel) { sel = null; tracos = []; prDesenhar(); } else prFim('cancelar'); return; } if (e.button) return;
    e.preventDefault(); print.focus(); var p = pt(e); print.setPointerCapture(e.pointerId);
    var c = sel && canto(p);
    if (c) gesto = { modo: 'sel', a: c };
    else if (dentro(p) && ferr === 'mover') gesto = { modo: 'levar', a: p, s: { x: sel.x, y: sel.y } };
    else if (dentro(p) && ferr === 'texto') { escrever(p); return; }
    else if (dentro(p)) gesto = { modo: 'traco', a: p, t: ferr === 'seta' ? { f: ferr, cor: cor, a: p, b: p } : ferr === 'ret' || ferr === 'borra' ? { f: ferr, cor: cor, r: norma(p, p) } : { f: ferr, cor: cor, p: [p] } };
    else gesto = { modo: 'novo', a: p };
    if (gesto.t) gesto.t.k = K();
  });
  print.addEventListener('pointermove', function (e) {
    if (!foto) return; var p = pt(e);
    // o arrasto começou na outra tela e o mouse já está nesta: continua daqui
    if (!gesto && longe && longe.modo === 'sel' && e.buttons & 1) { gesto = { modo: 'sel', a: longe.a }; longe = null; print.setPointerCapture(e.pointerId); }
    if (!gesto && longe) return;
    if (!gesto && (!tela || tela.x !== foto.x || tela.y !== foto.y)) { tela = { x: foto.x, y: foto.y, w: foto.w, h: foto.h }; avisar(); }
    if (!gesto) { if (!sel) { var j = foto.janelas.find(function (w) { return p.x >= w.x && p.x <= w.x + w.w && p.y >= w.y && p.y <= w.y + w.h; }); var n = j ? { x: j.x, y: j.y, w: j.w, h: j.h } : null; if (JSON.stringify(n) !== JSON.stringify(alvo)) { alvo = n; prDesenhar(); } } return; }
    if (gesto.modo === 'novo' && Math.hypot(p.x - gesto.a.x, p.y - gesto.a.y) > 5 * K()) { gesto.modo = 'sel'; tracos = []; }
    if (gesto.modo === 'sel') sel = norma(gesto.a, p);
    if (gesto.modo === 'levar') { sel.x = gesto.s.x + p.x - gesto.a.x; sel.y = gesto.s.y + p.y - gesto.a.y; prenda(); }
    if (gesto.modo === 'traco') { var t = gesto.t; if (t.f === 'seta') t.b = p; else if (t.r) t.r = norma(gesto.a, p); else t.p.push(p); }
    prDesenhar();
  });
  print.addEventListener('pointerleave', function () { if (foto && !gesto && !longe && alvo && !sel) { alvo = null; prDesenhar(); } });
  print.addEventListener('pointerup', function (e) {
    if (!foto || !gesto) return; var g = gesto; gesto = null; fimEm = pt(e);
    if (g.modo === 'novo') { if (!sel && alvo) sel = alvo; else if (sel) { sel = null; tracos = []; } }
    if (g.modo === 'traco' && (g.t.p || (g.t.r && g.t.r.w > 3) || (g.t.b && g.t.b !== g.t.a))) tracos.push(g.t);
    if (sel && (sel.w < 6 || sel.h < 6)) sel = null; prDesenhar();
  });
  print.addEventListener('contextmenu', function (e) { e.preventDefault(); });
  var escreve = null;
  function escrever(p) {
    var k = K(), t = document.createElement('textarea'); t.className = 'pr-escreve'; t.rows = 1; t.style.left = (p.x - foto.x) / k + 'px'; t.style.top = (p.y - foto.y + (foto.dy || 0)) / k + 'px'; t.style.color = cor; t.setAttribute('aria-label', 'Texto'); print.appendChild(t); escreve = t;
    function cresce() { t.style.width = '40px'; t.style.width = t.scrollWidth + 12 + 'px'; t.style.height = 'auto'; t.style.height = t.scrollHeight + 'px'; } t.addEventListener('input', cresce);
    t.addEventListener('keydown', function (e) { e.stopPropagation(); if (e.key === 'Escape') { t.value = ''; t.blur(); } if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); t.blur(); } });
    t.addEventListener('blur', function () { if (escreve !== t) return; escreve = null; var x = t.value.trim(); t.remove(); if (x) tracos.push({ f: 'texto', cor: cor, a: p, txt: x, k: k }); print.focus(); prDesenhar(); }); setTimeout(function () { t.focus(); cresce(); }, 0);
  }
  barra.addEventListener('click', function (e) {
    var b = e.target.closest('button'); if (!b) return; if (escreve) escreve.blur();
    if (b.dataset.f) ferr = b.dataset.f; else if (b.dataset.c) { cor = b.dataset.c; if (ferr === 'mover' || ferr === 'borra') ferr = 'seta'; } else if (b.dataset.a === 'desfazer') tracos.pop(); else { prFim(b.dataset.a); return; }
    prDesenhar(); print.focus();
  });
  print.addEventListener('keydown', function (e) {
    var c = e.ctrlKey, t = e.key.toLowerCase();
    if (e.key === 'Escape') { if (sel) { sel = null; tracos = []; prDesenhar(); } else prFim('cancelar'); }
    else if (e.key === 'Enter' || (c && t === 'c')) { if (!sel) sel = tela || { x: foto.x, y: foto.y, w: foto.w, h: foto.h }; prFim('copiar'); }
    else if (c && t === 's') { if (!sel) sel = tela || { x: foto.x, y: foto.y, w: foto.w, h: foto.h }; prFim('salvar'); }
    else if (c && t === 'a') { sel = todas(); tracos = []; fimEm = tela ? { x: tela.x + 1, y: tela.y + 1 } : { x: foto.x + 1, y: foto.y + 1 }; prDesenhar(); }
    else if (c && t === 'z') { tracos.pop(); prDesenhar(); }
    else if (sel && /^Arrow/.test(e.key)) { var d = c ? 10 : 1; sel.x += e.key === 'ArrowRight' ? d : e.key === 'ArrowLeft' ? -d : 0; sel.y += e.key === 'ArrowDown' ? d : e.key === 'ArrowUp' ? -d : 0; prenda(); prDesenhar(); }
    else return;
    e.preventDefault(); e.stopPropagation();
  });
  function prFim(acao) {
    if (!foto) return; var o = { tipo: 'print', acao: acao };
    if (acao !== 'cancelar') {
      var s = { x: Math.round(sel.x), y: Math.round(sel.y), w: Math.round(sel.w), h: Math.round(sel.h) }; Object.assign(o, s);
      o.borrar = tracos.filter(function (t) { return t.f === 'borra'; }).map(function (t) { return t.r; });
      var l = tracos.filter(function (t) { return t.f !== 'borra'; });
      if (l.length) { var m = document.createElement('canvas'); m.width = s.w; m.height = s.h; var c = m.getContext('2d'); c.translate(-s.x, -s.y); l.forEach(function (t) { pintar(c, t, false); }); o.marcas = m.toDataURL('image/png'); }
    }
    enviar(o); abrirPrint(null);
  }

  // ---------------------------------------------------------------- ligação com a ilha
  window.trocasPartes = function () {
    if (!print.hidden) return [{ x: 0, y: 0, w: Math.ceil(innerWidth * K()), h: Math.ceil(innerHeight * K()), r: 0 }];
    var l = []; if (!osd.hidden) l.push(parte(osd, 26)); if (!colar.hidden) l.push(parte(colar, 26)); if (!enc.hidden) l.push(parte(enc, 26)); if (!prev.hidden) [prevAlvo, prevAntes].forEach(function (r) { if (r) l.push(P.parteDe(r, 18)); }); if (!comp.hidden) l.push(parte(comp, 18)); return l;
  };
  window.trocas = {
    osd: mostrarOsd, recado: recado, colar: abrirColar, copiados: copiados, print: abrirPrint, printVer: chegou, encaixe: mostrarEncaixe, encaixeSobre: encMarcar, encaixeBorda: encaixeBorda, completar: completar,
    // clicou fora: a caixa de copiados e a do encaixe fecham; o print também, para não prender a tela
    fora: function () { if (!colar.hidden || !enc.hidden || !print.hidden) P.enviar({ tipo: 'anotar', texto: 'clicou fora: ' + [!colar.hidden && 'copiados', !enc.hidden && 'encaixe', !print.hidden && 'print'].filter(Boolean).join(' ') }); fecharColar(false); if (!enc.hidden && encTecla) encFim(-1); cpFim(-1); if (!print.hidden) prFim('cancelar'); },
    guardar: function (k, v) { P.guardar(k, v); }, aberta: function () { return !colar.hidden || !print.hidden || !enc.hidden || !comp.hidden; }, emUso: function () { return !osd.hidden || !colar.hidden || !print.hidden || !enc.hidden || !comp.hidden; }
  };
})();
