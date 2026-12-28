// 0.32: Notas. O mesmo arquivo serve a aba da ilha (index.html) e as notas fora dela: adesivas e janelas separadas (mesa.html).
// Quem guarda é o programa (Sistema/Notas.cs); aqui cada mudança vai nota por nota, e a dos outros chega por Notas.receber.
// nota: { id, t: título, h: texto (HTML limpo), c: cor, fx: no topo, q: quando, ad: adesiva { p: mesa|frente, tela, x, y, w, h }, solta: janela { tela, x, y, w, h }, lx: excluída em }
(function () {
  'use strict';
  var CORES = [['Padrão', '#8b8f98', '#e9eaee'], ['Amarelo', '#ffd95e', '#ffe58a'], ['Laranja', '#ffab66', '#ffc797'], ['Rosa', '#ff94b4', '#ffbdd0'], ['Roxo', '#bda0ff', '#d8c7ff'], ['Azul', '#7fbcff', '#b4d8ff'], ['Verde', '#86d99a', '#b8ebc3']];
  var lista = [], host = { enviar: function () { } }, sel = '', busca = '', aba = null, casa = null, modo = '', vistas = new Map(), pop = null, popDe = null, esperando = {}, desfaz = null, desfazTimer = null, levando = false;
  var MESES = ['janeiro', 'fevereiro', 'março', 'abril', 'maio', 'junho', 'julho', 'agosto', 'setembro', 'outubro', 'novembro', 'dezembro'];
  function esc(t) { return String(t || '').replace(/[&<>"']/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]; }); }
  function svg(n, t, f) { var i = (window.ICONES || {})[n]; return i ? '<svg width="' + (t || 18) + '" height="' + (t || 18) + '" viewBox="0 0 256 256" fill="currentColor" aria-hidden="true">' + (f ? i.f : i.b) + '</svg>' : ''; }
  function norm(t) { return String(t || '').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, ''); }
  function nota(id) { return lista.find(function (n) { return n.id === id; }); }
  function vivas() { return lista.filter(function (n) { return !n.lx; }).sort(function (a, b) { return (b.fx ? 1 : 0) - (a.fx ? 1 : 0) || b.q - a.q; }); }
  function excluidas() { return lista.filter(function (n) { return n.lx; }).sort(function (a, b) { return b.lx - a.lx; }); }
  function cor(n) { return CORES[n.c] || CORES[0]; }

  // ---------- texto: só as marcas que os botões fazem. Vale para o que é colado e para o que vem do arquivo.
  var FICA = { B: 'b', STRONG: 'b', I: 'i', EM: 'i', U: 'u', S: 's', STRIKE: 's', DEL: 's', MARK: 'mark', H1: 'h3', H2: 'h3', H3: 'h3', H4: 'h3', P: 'p', DIV: 'p', BR: 'br', UL: 'ul', OL: 'ol', LI: 'li' };
  var FORA = { SCRIPT: 1, STYLE: 1, HEAD: 1, TITLE: 1, TEMPLATE: 1, SVG: 1, MATH: 1, IFRAME: 1, OBJECT: 1 };
  function limpar(html) {
    var d = new DOMParser().parseFromString('<body>' + String(html || ''), 'text/html');
    function passa(no) {
      var s = ''; no.childNodes.forEach(function (x) {
        if (x.nodeType === 3) { s += esc(x.nodeValue); return; } if (x.nodeType !== 1 || FORA[x.tagName.toUpperCase()]) return;
        var t = FICA[x.tagName], dentro = t === 'br' ? '' : passa(x); if (!t) { s += dentro; return; } if (t === 'br') { s += '<br>'; return; }
        s += '<' + t + (t === 'ul' && x.classList.contains('ck') ? ' class="ck"' : t === 'li' && x.classList.contains('ok') ? ' class="ok"' : '') + '>' + dentro + '</' + t + '>';
      }); return s;
    }
    return passa(d.body);
  }
  function puro(h) { var d = new DOMParser().parseFromString('<body>' + String(h || '').replace(/<\/?(li|p|h3|ul|ol|br)\b[^>]*>/g, ' '), 'text/html'); return d.body.textContent.replace(/\s+/g, ' ').trim(); }
  function nome(n) { return n.t || puro(n.h).slice(0, 60) || 'Nova nota'; }
  function quando(q) {
    var d = new Date(q), h = new Date(), o = new Date(); o.setDate(h.getDate() - 1); var hora = ('0' + d.getHours()).slice(-2) + ':' + ('0' + d.getMinutes()).slice(-2);
    return d.toDateString() === h.toDateString() ? 'Hoje, ' + hora : d.toDateString() === o.toDateString() ? 'Ontem, ' + hora : d.getDate() + ' de ' + MESES[d.getMonth()] + (d.getFullYear() !== h.getFullYear() ? ' de ' + d.getFullYear() : '');
  }

  // ---------- guardar: a letra digitada espera um instante; o resto vai na hora
  function manda(n) { clearTimeout(esperando[n.id]); delete esperando[n.id]; host.enviar({ tipo: 'notas', op: 'salvar', nota: n }); }
  function salvar(n, depois) { if (!depois) { manda(n); pintar(); return; } n.q = Date.now(); clearTimeout(esperando[n.id]); esperando[n.id] = setTimeout(function () { manda(n); }, 400); }
  function receber(l) {
    var velhas = {}; lista.forEach(function (n) { velhas[n.id] = n; });
    // o que está sendo digitado aqui ainda não chegou lá: não perde a letra
    lista = (Array.isArray(l) ? l : []).filter(function (n) { return n && n.id; }).map(function (n) { var v = velhas[n.id]; return v && esperando[n.id] ? v : v ? troca(v, n) : n; });
    pintar();
  }
  function troca(v, n) { Object.keys(v).forEach(function (k) { if (!(k in n)) delete v[k]; }); return Object.assign(v, n); }

  function nova() { var n = { id: Date.now().toString(36) + Math.random().toString(36).slice(2, 7), t: '', h: '', c: 0, q: Date.now(), ad: null, solta: null }; lista.push(n); sel = n.id; busca = ''; salvar(n); if (aba) { aba.querySelector('.nt-q').value = ''; var t = aba.querySelector('.nt-tit'); if (t) t.focus(); } return n; }
  function excluir(n) {
    var ad = n.ad, so = n.solta, l = vivas(), i = l.indexOf(n); n.lx = Date.now(); n.ad = null; n.solta = null; if (sel === n.id) sel = ((l[i + 1] || l[i - 1]) || {}).id || '';
    avisar('Nota excluída', function () { delete n.lx; n.ad = ad; n.solta = so; sel = n.id; salvar(n); }); salvar(n);
  }
  function avisar(t, f) { desfaz = { t: t, f: f }; clearTimeout(desfazTimer); desfazTimer = setTimeout(function () { desfaz = null; pintarAviso(); }, 7000); pintarAviso(); }
  function pintarAviso() { var e = aba && aba.querySelector('.nt-aviso'); if (!e) return; e.hidden = !desfaz; e.innerHTML = desfaz ? '<span>' + esc(desfaz.t) + '</span><button data-nt="desfazer">Desfazer</button>' : ''; }

  // ---------- editor (na aba e na janela separada)
  var BOTOES = [['h', 'titulo', 'Título'], ['bold', 'negrito', 'Negrito'], ['italic', 'italico', 'Itálico'], ['underline', 'sublinhado', 'Sublinhado'], ['strikeThrough', 'riscado', 'Tachado'], ['mark', 'realce', 'Realce'], 0, ['ck', 'lista-ck', 'Lista de tarefas'], ['insertUnorderedList', 'lista-pontos', 'Lista com marcadores'], ['insertOrderedList', 'lista-numeros', 'Lista numerada'], 0, ['undo', 'desfazer', 'Desfazer']];
  function botao(nt, ic, rot, mais) { return '<button class="nt-ib" data-nt="' + nt + '" aria-label="' + rot + '" title="' + rot + '"' + (mais || '') + '>' + svg(ic, 18) + '</button>'; }
  function editorHtml(n, solta) {
    return '<div class="nt-cab"><input class="nt-tit" maxlength="120" autocomplete="off" spellcheck="false" placeholder="Título" aria-label="Título" value="' + esc(n.t) + '">' + botao('adesiva', 'nota', 'Nota adesiva') + (solta ? '' : botao('soltar', 'abrir-fora', 'Abrir em janela separada')) + botao('mais', 'mais3', 'Mais opções', ' aria-haspopup="menu"') + '</div>' +
      '<div class="nt-tx" contenteditable="true" spellcheck="false" role="textbox" aria-multiline="true" aria-label="Texto da nota">' + limpar(n.h) + '</div>' +
      '<div class="nt-fer" role="toolbar" aria-label="Formatação">' + BOTOES.map(function (b) { return b ? '<button class="nt-ib" data-f="' + b[0] + '" aria-label="' + b[2] + '" title="' + b[2] + '">' + svg(b[1], 18) + '</button>' : '<hr>'; }).join('') + '</div>';
  }
  // atualiza um editor que já está na tela sem mexer em quem está escrevendo
  function acertar(el, n) {
    var t = el.querySelector('.nt-tit'), x = el.querySelector('.nt-tx'), a = document.activeElement, b = el.querySelector('[data-nt="adesiva"]');
    if (t && t !== a && t.value !== (n.t || '')) t.value = n.t || ''; if (x && x !== a && x._h !== n.h) { x.innerHTML = limpar(n.h); x._h = n.h; }
    if (b) { b.classList.toggle('on', !!n.ad); b.setAttribute('aria-pressed', !!n.ad); }
  }

  // ---------- a aba
  function tela() { return '<div class="nt notas-aba" id="notas-aba"></div>'; }
  function montar(el) {
    aba = el; if (!el) return;
    el.innerHTML = '<div class="nt-lado"><div class="nt-busca"><input class="nt-q" autocomplete="off" spellcheck="false" placeholder="Pesquisar" aria-label="Pesquisar notas" value="' + esc(busca) + '"><button class="nt-nova" data-nt="nova" aria-label="Nova nota" title="Nova nota">' + svg('mais', 18) + '</button></div><div class="nt-lista"></div><div class="nt-aviso" role="status" hidden></div><button class="nt-lixeira" data-nt="lixeira" aria-haspopup="menu" hidden></button></div><div class="nt-ed"></div>';
    pintar();
  }
  function pintarAba() {
    var l = vivas(), q = norm(busca), v = l.filter(function (n) { return !q || norm(n.t + ' ' + puro(n.h)).indexOf(q) >= 0; }), lx = excluidas();
    if (!l.some(function (n) { return n.id === sel; })) sel = (l[0] || {}).id || '';
    var html = v.map(function (n) { var p = puro(n.h); return '<button class="nt-it' + (n.id === sel ? ' on' : '') + '" data-sel="' + esc(n.id) + '"' + (n.id === sel ? ' aria-current="true"' : '') + ' style="--n:' + cor(n)[1] + '"><b>' + esc(nome(n)) + '</b>' + (n.t && p ? '<span>' + esc(p.slice(0, 90)) + '</span>' : '') + '<small>' + quando(n.q) + '</small>' + (n.fx ? svg('alfinete', 14, true) : '') + '</button>'; }).join('') || '<p>' + (q ? 'Nenhuma nota encontrada.' : 'Nenhuma nota.') + '</p>';
    var li = aba.querySelector('.nt-lista'); if (li._h !== html) { var y = li.scrollTop, foco = document.activeElement && li.contains(document.activeElement) && document.activeElement.dataset.sel; li._h = html; li.innerHTML = html; li.scrollTop = y; if (foco) { var f = li.querySelector('[data-sel="' + CSS.escape(foco) + '"]'); if (f) f.focus({ preventScroll: true }); } }
    var b = aba.querySelector('.nt-lixeira'); b.hidden = !lx.length; b.innerHTML = svg('lixo', 15) + 'Lixeira (' + lx.length + ')'; pintarAviso();
    var ed = aba.querySelector('.nt-ed'), n = nota(sel), chave = !n ? 'vazio' : n.solta ? 'solta:' + n.id : n.id;
    if (ed.dataset.chave !== chave) {
      ed.dataset.chave = chave; ed.dataset.id = n ? n.id : ''; ed.classList.toggle('so', !n || !!n.solta);
      ed.innerHTML = !n ? '<button class="nt-bt pri" data-nt="nova">' + svg('mais', 16) + 'Nova nota</button>' : n.solta ? '<span>Esta nota está em uma janela separada.</span><button class="nt-bt" data-nt="prender">Trazer para a ilha</button>' : editorHtml(n);
      var x = ed.querySelector('.nt-tx'); if (x) x._h = n.h;
    }
    if (n && !n.solta) acertar(ed, n);
  }

  // ---------- fora da ilha: adesivas e janelas separadas. Uma página por monitor; info.chave diz qual é este.
  function info() { return host.info ? host.info() : { chave: '', telas: [], principal: true, w: innerWidth, h: innerHeight }; }
  function minha(o) { var i = info(); return o.tela === i.chave || (i.principal && (i.telas || []).indexOf(o.tela) < 0); }
  function pintarFora() {
    var quer = new Map(); lista.forEach(function (n) { if (n.lx) return; if (n.ad && n.ad.p === modo && minha(n.ad)) quer.set(n.id + ':a', [n, n.ad]); if (modo === 'frente' && n.solta && minha(n.solta)) quer.set(n.id + ':s', [n, n.solta]); });
    vistas.forEach(function (v, k) { if (!quer.has(k) && !v.leva) { if (popDe && v.el.contains(popDe)) fecharPop(); v.el.remove(); vistas.delete(k); } });
    quer.forEach(function (q, k) {
      var n = q[0], o = q[1], v = vistas.get(k), s = k.slice(-2) === ':s';
      if (!v) {
        var el = document.createElement('section'); el.className = 'nt ' + (s ? 'nt-solta' : 'nt-ades'); el.dataset.id = n.id; el.dataset.k = k; el.setAttribute('aria-label', s ? 'Nota em janela separada' : 'Nota adesiva');
        el.innerHTML = s ? '<header class="nt-pega"><span class="nt-olhos" aria-hidden="true"><i></i><i></i></span><span></span>' + botao('prender', 'pra-ilha', 'Voltar para a ilha') + botao('fecharSolta', 'x', 'Fechar') + '</header>' + editorHtml(n, true) + '<i class="nt-canto" aria-hidden="true"></i>'
          : '<header class="nt-pega"><b></b>' + botao('opcoes', 'mais3', 'Opções da nota adesiva', ' aria-haspopup="menu"') + botao('fecharAdesiva', 'x', 'Fechar nota adesiva') + '</header><div class="nt-tx" contenteditable="true" spellcheck="false" role="textbox" aria-multiline="true" aria-label="Texto da nota">' + limpar(n.h) + '</div><i class="nt-canto" aria-hidden="true"></i>';
        casa.appendChild(el); v = { el: el }; vistas.set(k, v); el.querySelector('.nt-tx')._h = n.h;
      }
      if (v.leva) return; if (!s) { v.el.style.setProperty('--n', cor(n)[2]); v.el.querySelector('header b').textContent = n.t || ''; } acertar(v.el, n); lugar(v.el, o, s);
    });
    host.mudou && host.mudou();
  }
  function lugar(el, o, s) {
    var i = info(), w = Math.max(s ? 340 : 180, Math.min(i.w - 16, o.w || (s ? 440 : 240))), h = Math.max(s ? 260 : 130, Math.min(i.h - 16, o.h || (s ? 430 : 210)));
    el.style.width = w + 'px'; el.style.height = h + 'px'; el.style.left = Math.max(60 - w, Math.min(i.w - 60, o.x)) + 'px'; el.style.top = Math.max(0, Math.min(i.h - 40, o.y)) + 'px';
  }
  function partes() { var l = []; vistas.forEach(function (v) { if (v.el.style.visibility !== 'hidden') l.push(v.el.getBoundingClientRect()); }); if (pop && casa) l.push(pop.getBoundingClientRect()); return l; }
  function arrastar(e, el, canto) {
    var v = vistas.get(el.dataset.k), n = nota(el.dataset.id); if (!v || !n || e.button) return; var o = el.dataset.k.slice(-2) === ':s' ? n.solta : n.ad, x0 = e.screenX, y0 = e.screenY, r = el.getBoundingClientRect(), a = { x: r.left, y: r.top, w: r.width, h: r.height }, cx = e.clientX, cy = e.clientY, i = info(), alvo = e.currentTarget || el, foi = false, ultimo = 0;
    e.preventDefault(); fecharPop(); alvo = e.target.closest(canto ? '.nt-canto' : '.nt-pega'); alvo.setPointerCapture(e.pointerId); v.leva = true; levando = true; el.classList.add('leva'); casa.appendChild === undefined || (el.style.zIndex = 5);
    function anda(m) {
      var dx = m.clientX - cx, dy = m.clientY - cy; if (!foi && Math.hypot(dx, dy) < 3) return; foi = true;
      if (canto) { o.w = Math.round(a.w + dx); o.h = Math.round(a.h + dy); lugar(el, o, el.dataset.k.slice(-2) === ':s'); o.w = el.offsetWidth; o.h = el.offsetHeight; }
      else {
        o.x = Math.round(a.x + dx); o.y = Math.round(a.y + dy); o.tela = i.chave;
        // o mouse foi para outro monitor: a nota aparece na página de lá e esta só continua seguindo o mouse
        var k = window.devicePixelRatio || 1, meu = +String(i.chave).split(':')[0], g = meu + m.clientX * k; if (m.clientX < 0 || m.clientX >= i.w) (i.telas || []).forEach(function (t) { var p = t.split(':'), e1 = +p[0], w = +p[1]; if (t !== i.chave && g >= e1 && g < e1 + w) { o.tela = t; o.x = Math.round(o.x + (meu - e1) / k); } });
        el.style.visibility = o.tela === i.chave ? '' : 'hidden'; if (o.tela === i.chave) lugar(el, o, el.dataset.k.slice(-2) === ':s');
        if ((i.telas || []).length > 1 && performance.now() - ultimo > 40) { ultimo = performance.now(); host.enviar({ tipo: 'notas', op: 'vivo', nota: n }); }
      }
      host.mudou && host.mudou();
    }
    function solta() { alvo.removeEventListener('pointermove', anda); alvo.removeEventListener('pointerup', solta); alvo.removeEventListener('pointercancel', solta); v.leva = false; levando = false; el.classList.remove('leva'); el.style.zIndex = ''; el.style.visibility = ''; if (foi) manda(n); pintar(); }
    alvo.addEventListener('pointermove', anda); alvo.addEventListener('pointerup', solta); alvo.addEventListener('pointercancel', solta);
  }

  function pintar() { if (aba && aba.isConnected) pintarAba(); if (casa) pintarFora(); if (popDe && !popDe.isConnected) fecharPop(); }

  // ---------- janelinha de opções
  function fecharPop() { if (!pop) return; pop.remove(); pop = null; popDe = null; host.mudou && host.mudou(); }
  function item(nt, ic, t, mais) { return '<button role="menuitem" data-nt="' + nt + '"' + (mais || '') + '>' + svg(ic, 16) + '<span>' + t + '</span></button>'; }
  function cores(n) { return '<small>Cor</small><div class="nt-cores">' + CORES.map(function (c, i) { return '<button data-cor="' + i + '" style="--n:' + c[1] + '" aria-label="' + c[0] + '" title="' + c[0] + '" aria-pressed="' + ((n.c || 0) === i) + '"></button>'; }).join('') + '</div>'; }
  function abrirPop(b, qual, n) {
    var era = popDe === b; fecharPop(); if (era) return; popDe = b; pop = document.createElement('div'); pop.className = 'nt nt-pop'; pop.setAttribute('role', 'menu'); pop.dataset.id = n ? n.id : '';
    pop.innerHTML = qual === 'lixeira' ? '<small>As notas são apagadas após 30 dias.</small><div class="nt-rol">' + excluidas().map(function (x) { return item('restaurar', 'desfazer', esc(nome(x)), ' data-id="' + esc(x.id) + '" title="Restaurar"'); }).join('') + '</div><hr>' + item('esvaziar', 'lixo', 'Esvaziar lixeira') :
      qual === 'opcoes' ? '<small>Posição</small>' + [['mesa', 'desktop2', 'Área de trabalho'], ['frente', 'janelas', 'Sempre visível']].map(function (o) { return '<button role="menuitemradio" aria-checked="' + (n.ad && n.ad.p === o[0]) + '" data-pos="' + o[0] + '">' + svg(o[1], 16) + '<span>' + o[2] + '</span>' + (n.ad && n.ad.p === o[0] ? svg('ok', 15) : '') + '</button>'; }).join('') + cores(n) + '<hr>' + item('abrirNotas', 'nota', 'Abrir em Notas') + item('excluir', 'lixo', 'Excluir') :
      item('fixar', 'alfinete', n.fx ? 'Desafixar do topo' : 'Fixar no topo') + item('duplicar', 'copiar', 'Duplicar') + cores(n) + '<hr>' + item('excluir', 'lixo', 'Excluir');
    (casa || aba).appendChild(pop); var r = b.getBoundingClientRect(), c = casa ? { left: 0, top: 0, width: innerWidth, height: innerHeight } : aba.getBoundingClientRect(), w = pop.offsetWidth, h = pop.offsetHeight, x = r.right - c.left - w, y = r.bottom - c.top + 6; if (y + h > c.height - 4) y = r.top - c.top - h - 6;
    pop.style.left = Math.max(4, Math.min(x, c.width - w - 4)) + 'px'; pop.style.top = Math.max(4, y) + 'px'; host.mudou && host.mudou();
  }

  // ---------- botões de formatação
  function no() { var s = getSelection(), a = s.anchorNode; return a ? (a.nodeType === 1 ? a : a.parentElement) : null; }
  function formatar(f, ed) {
    var x = no(), tx = x && x.closest('.nt-tx'); if (!tx || !ed.contains(tx)) { tx = ed.querySelector('.nt-tx'); tx.focus(); getSelection().selectAllChildren(tx); getSelection().collapseToEnd(); x = no(); }
    var s = getSelection();
    if (f === 'h') document.execCommand('formatBlock', false, x.closest('h3') ? 'p' : 'h3');
    else if (f === 'mark') { var m = x.closest('mark'); if (m) m.replaceWith.apply(m, [].slice.call(m.childNodes)); else if (!s.isCollapsed) { var r = s.getRangeAt(0), e = document.createElement('mark'); e.append(r.extractContents()); e.querySelectorAll('mark').forEach(function (k) { k.replaceWith.apply(k, [].slice.call(k.childNodes)); }); r.insertNode(e); s.selectAllChildren(e); } }
    else if (f === 'ck' || f === 'insertUnorderedList') {
      var u = x.closest('ul'), quero = f === 'ck'; if (u && tx.contains(u) && u.classList.contains('ck') !== quero) u.classList.toggle('ck', quero);
      else { var antes = new Set(tx.querySelectorAll('ul')); document.execCommand('insertUnorderedList'); var novo = [].slice.call(tx.querySelectorAll('ul')).find(function (k) { return !antes.has(k); }); if (novo) { novo.classList.toggle('ck', quero); if (s.anchorNode === tx) s.collapse(novo.querySelector('li'), 0); } }
    } else document.execCommand(f);
    escreveu(tx);
  }
  function escreveu(tx) { var d = tx.closest('[data-id]'), n = d && nota(d.dataset.id); if (!n) return; n.h = tx.textContent.trim() || tx.querySelector('li') ? limpar(tx.innerHTML) : ''; if (!n.h && tx.innerHTML && !tx.querySelector('li,h3')) tx.innerHTML = ''; tx._h = n.h; salvar(n, true); pintar(); }

  // ---------- eventos (um ouvinte só; nada se perde quando algo é redesenhado)
  document.addEventListener('pointerdown', function (e) {
    var t = e.target; if (!t.closest) return; if (pop && !pop.contains(t) && !(popDe && popDe.contains(t))) fecharPop(); if (!t.closest('.nt')) return;
    if (t.closest('[data-f]')) e.preventDefault(); // o texto continua escolhido
    if (casa) { if (t.closest('.nt-tx, input')) host.foco && host.foco(); var el = t.closest('[data-k]'); if (el && t.closest('.nt-canto')) arrastar(e, el, true); else if (el && t.closest('.nt-pega') && !t.closest('button')) arrastar(e, el, false); }
  });
  document.addEventListener('mousedown', function (e) { if (e.target.closest && e.target.closest('.nt [data-f]')) e.preventDefault(); });
  document.addEventListener('click', function (e) {
    var t = e.target; if (!t.closest || !t.closest('.nt')) return; var li = t.closest('.ck > li'), b = t.closest('button');
    if (!b) { if (li && t === li && e.clientX - li.getBoundingClientRect().left < 26) { li.classList.toggle('ok'); escreveu(li.closest('.nt-tx')); } return; }
    e.stopPropagation(); var d = b.dataset, dono = b.closest('[data-id]'), n = nota(d.id || (dono && dono.dataset.id));
    if (d.f) { formatar(d.f, b.closest('.nt-ed, .nt-solta')); return; }
    if (d.sel) { sel = d.sel; pintar(); return; }
    if (d.cor) { n.c = +d.cor; fecharPop(); salvar(n); return; }
    if (d.pos) { n.ad.p = d.pos; fecharPop(); salvar(n); return; }
    switch (d.nt) {
      case 'nova': nova(); break;
      case 'adesiva': if (n.ad) { n.ad = null; salvar(n); } else { var k = vivas().filter(function (x) { return x.ad; }).length % 5; n.ad = { p: host.posicao ? host.posicao() : 'frente', tela: info().chave, x: Math.max(20, info().w - 290 - k * 34), y: 90 + k * 46, w: 240, h: 210 }; salvar(n); host.fechar && host.fechar(); } break;
      case 'fecharAdesiva': n.ad = null; salvar(n); break;
      case 'soltar': n.solta = { tela: info().chave, x: Math.round(info().w / 2 - 220), y: Math.round(Math.max(70, info().h / 2 - 240)), w: 440, h: 430 }; salvar(n); host.fechar && host.fechar(); break;
      case 'prender': n.solta = null; salvar(n); if (casa) host.enviar({ tipo: 'abrirNotas', id: n.id }); break;
      case 'fecharSolta': n.solta = null; salvar(n); break;
      case 'mais': abrirPop(b, 'nota', n); break; case 'opcoes': abrirPop(b, 'opcoes', n); break; case 'lixeira': abrirPop(b, 'lixeira'); break;
      case 'fixar': n.fx = !n.fx; fecharPop(); salvar(n); break;
      case 'duplicar': fecharPop(); var c = JSON.parse(JSON.stringify(n)); c.id = Date.now().toString(36) + Math.random().toString(36).slice(2, 7); c.ad = c.solta = null; c.fx = false; c.q = Date.now(); lista.push(c); sel = c.id; salvar(c); break;
      case 'excluir': fecharPop(); excluir(n); break;
      case 'abrirNotas': fecharPop(); host.enviar({ tipo: 'abrirNotas', id: n.id }); break;
      case 'desfazer': if (desfaz) { var f = desfaz.f; desfaz = null; f(); pintarAviso(); } break;
      case 'restaurar': delete n.lx; sel = n.id; fecharPop(); salvar(n); break;
      case 'esvaziar': // não tem volta: o primeiro clique só pergunta
        if (!confirma) { confirma = true; b.classList.add('perigo'); b.querySelector('span').textContent = 'Apagar ' + excluidas().length + ' definitivamente'; setTimeout(function () { confirma = false; }, 5000); }
        else { fecharPop(); confirma = false; var ids = excluidas().map(function (x) { return x.id; }); lista = lista.filter(function (x) { return !x.lx; }); host.enviar({ tipo: 'notas', op: 'apagar', ids: ids }); pintar(); } break;
    }
  }, true);
  var confirma = false;
  document.addEventListener('input', function (e) {
    var t = e.target; if (!t.closest || !t.closest('.nt')) return;
    if (t.classList.contains('nt-q')) { busca = t.value; pintar(); return; }
    if (t.classList.contains('nt-tit')) { var n = nota(t.closest('[data-id]').dataset.id); if (n) { n.t = t.value; salvar(n, true); pintar(); } return; }
    if (t.classList.contains('nt-tx')) { if (e.inputType === 'insertParagraph') { var x = no(), li = x && x.closest('.ck > li.ok'); if (li && !li.textContent.trim()) li.classList.remove('ok'); } escreveu(t); }
  });
  document.addEventListener('paste', function (e) {
    var t = e.target.closest && e.target.closest('.nt-tx'); if (!t) return; e.preventDefault(); var d = e.clipboardData, h = d.getData('text/html'), p = d.getData('text/plain');
    var limpo = h ? limpar(h.replace(/^[\s\S]*<!--StartFragment-->|<!--EndFragment-->[\s\S]*$/g, '')) : ''; if (limpo) document.execCommand('insertHTML', false, limpo); else if (p) document.execCommand('insertText', false, p);
  });
  document.addEventListener('drop', function (e) { if (e.target.closest && e.target.closest('.nt-tx')) e.preventDefault(); });
  document.addEventListener('focusout', function (e) { if (!e.target.closest || !e.target.closest('.nt')) return; var d = e.target.closest('[data-id]'), n = d && nota(d.dataset.id); if (n && esperando[n.id]) manda(n); if (casa) setTimeout(function () { var a = document.activeElement; if (!(a && a.closest && a.closest('.nt'))) host.semFoco && host.semFoco(); }, 0); });
  document.addEventListener('keydown', function (e) {
    if (e.key === 'Escape' && pop) { var b = popDe; fecharPop(); if (b && b.focus) b.focus(); e.stopImmediatePropagation(); e.preventDefault(); return; }
    var tit = e.target.classList && e.target.classList.contains('nt-tit'); if (tit && e.key === 'Enter') { e.preventDefault(); var tx = e.target.closest('[data-id]').querySelector('.nt-tx'); tx.focus(); }
    if (casa && e.key === 'Escape' && e.target.closest && e.target.closest('.nt')) e.target.blur();
  }, true);

  window.Notas = {
    ligar: function (h) { host = h; }, receber: receber, tela: tela, montar: montar, pintar: pintar, limpar: limpar, puro: puro, partes: partes, lista: function () { return lista; },
    fora: function (el, m) { casa = el; modo = m; }, escolher: function (id) { if (nota(id)) { sel = id; busca = ''; } }, fecharPop: fecharPop,
    juntar: function (n) { lista.push(n); manda(n); }
  };
})();
