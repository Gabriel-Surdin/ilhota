// Peças da área de trabalho (app/Ilhota/JanelaMesa.cs). A lista mora em config.mesa.pecas: { t: tipo, tela, x, y, g: p|m|g, txt }.
(function () {
  'use strict';
  var $ = function (s) { return document.querySelector(s); }, web = window.chrome && window.chrome.webview, casa = $('#mesa'), menu = $('#menu'), M = { pecas: [] }, info = { area: { x: 0, y: 0, w: innerWidth, h: innerHeight }, chave: '', principal: true, telas: [] }, cfg = {}, midia = null, tempo = null, tempoEm = 0, atalhos = null, els = new Map();
  var ESC = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }, Z = { p: .78, m: 1, g: 1.3 }, CHEIA = { tempo: 176, musica: 128, atalhos: 420, relogio: 180 }; // altura com tudo dentro: o lugar é escolhido antes de o tempo e os ícones chegarem
  function esc(t) { return String(t || '').replace(/[&<>"']/g, function (c) { return ESC[c]; }); }
  function mandar(o) { if (web) web.postMessage(JSON.stringify(o)); }
  function svg(n, t, f) { var i = window.ICONES[n]; return i ? '<svg width="' + t + '" height="' + t + '" viewBox="0 0 256 256" fill="currentColor" aria-hidden="true">' + (f ? i.f : i.b) + '</svg>' : ''; }
  function minhas() { return M.pecas.filter(function (p) { return p.tela === info.chave || p.tela === 'todas' || (info.principal && (info.telas || []).indexOf(p.tela) < 0); }); }
  // peça nas duas telas: um lugar guardado para cada uma
  function lugar(p) { return p.tela === 'todas' && p.em && p.em[info.chave] || (typeof p.x === 'number' ? p : null); }
  function muda(p, x, y) { if (p.tela === 'todas') { p.em = p.em || {}; p.em[info.chave] = { x: x, y: y }; } else { p.x = x; p.y = y; } }
  function guardar() { mandar({ tipo: 'guardar', mesa: M }); }
  function dois(n) { return (n < 10 ? '0' : '') + n; }

  var D = {
    relogio: function () { var d = new Date(); return '<div class="r-h"><span>' + dois(d.getHours()) + '</span><span class="r-o"><i></i><i></i></span><span>' + dois(d.getMinutes()) + '</span></div><div class="r-d">' + maiuscula(d.toLocaleDateString('pt-BR', { weekday: 'long', day: 'numeric', month: 'long' })) + '</div>'; },
    calendario: function () {
      var h = new Date(), a = h.getFullYear(), m = h.getMonth(), ini = new Date(a, m, 1).getDay(), n = new Date(a, m + 1, 0).getDate(), s = '<h2 class="c-t">' + maiuscula(h.toLocaleDateString('pt-BR', { month: 'long' })) + '</h2><div class="c-g">' + 'DSTQQSS'.split('').map(function (x) { return '<span class="s">' + x + '</span>'; }).join('');
      for (var i = 0; i < Math.ceil((ini + n) / 7) * 7; i++) { var d = new Date(a, m, i - ini + 1); s += '<span class="' + (d.getMonth() !== m ? 'f' : d.getDate() === h.getDate() ? 'h' : '') + '">' + d.getDate() + '</span>'; } return s + '</div>';
    },
    tempo: function () {
      if (!tempo) return '<div class="t-c">' + svg('nuvem-sol', 40, true) + '<div class="fraco">' + (cfg.cidadeGeo ? 'Buscando o tempo…' : 'Escolha sua cidade em Ajustes, Painel.') + '</div></div>';
      return '<div class="t-c">' + svg(icone(tempo.c, tempo.dia), 52, true) + '<span class="t-g">' + tempo.t + '°</span><div><div class="corta"><b>' + esc(cfg.cidadeGeo.nome) + '</b></div><div class="fraco">' + tempo.max + '° / ' + tempo.min + '°</div></div></div><div class="t-h">' + tempo.h.map(function (h) { return '<div><span class="fraco">' + h.h + 'h</span>' + svg(icone(h.c, h.dia), 20, true) + '<b>' + h.t + '°</b></div>'; }).join('') + '</div>';
    },
    musica: function () { var t = midia && midia.tem; return '<div class="m-c"' + (t && midia.capa ? ' style="background-image:url(&quot;' + esc(midia.capa) + '&quot;)"' : '') + '>' + (t && midia.capa ? '' : svg('musica', 34)) + '</div><div class="m-d"><div class="corta"><b>' + (t ? esc(midia.titulo) : 'Nada tocando') + '</b></div><div class="corta fraco">' + (t ? esc(midia.artista) : '') + '</div>' + (t ? '<div class="m-b"><button data-c="anterior" aria-label="Anterior">' + svg('anterior', 18, true) + '</button><button data-c="tocar" aria-label="Tocar ou pausar">' + svg(midia.tocando ? 'pausar' : 'tocar', 20, true) + '</button><button data-c="proxima" aria-label="Próxima">' + svg('proxima', 18, true) + '</button></div>' : '') + '</div>'; },
    nota: function (p) { return '<textarea spellcheck="false" placeholder="Escreva aqui" aria-label="Nota">' + esc(p.txt) + '</textarea>'; },
    atalhos: function () { return atalhos && atalhos.length ? atalhos.map(function (a, i) { return '<button data-a="' + i + '" title="' + esc(a.nome) + '"><i' + (a.icone ? ' style="background-image:url(' + a.icone + ')"' : '') + '>' + (a.pasta ? svg('pasta', 44, true) : '') + '</i><span>' + esc(a.nome) + '</span></button>'; }).join('') : '<p>' + (atalhos ? 'Nada na área de trabalho' : '') + '</p>'; }
  };
  function maiuscula(t) { return t.charAt(0).toUpperCase() + t.slice(1); }
  function icone(c, dia) { return c === 0 || c === 1 ? (dia ? 'sol' : 'lua') : c === 2 ? (dia ? 'nuvem-sol' : 'nuvem-lua') : c === 3 ? 'nuvem' : c < 50 ? 'neblina' : c < 70 || (c >= 80 && c < 83) ? 'chuva' : c < 90 ? 'neve' : 'raio'; }

  // o relógio nasce sem fundo; as outras seguem a escolha geral, e cada uma pode ter a dela
  function comFundo(p) { return typeof p.f === 'boolean' ? p.f : p.t !== 'relogio' && M.fundo !== 'nao'; }

  function pintar(tipo) { els.forEach(function (e, p) { if (tipo && p.t !== tipo) return; if (p.t === 'nota' && e.contains(document.activeElement)) return; var h = D[p.t](p); if (e.h !== h) { e.h = h; e.innerHTML = h; } }); por(); }
  function desenhar() {
    var l = minhas().filter(function (p) { return D[p.t]; }); els.forEach(function (e, p) { if (l.indexOf(p) < 0) { e.remove(); els.delete(p); } });
    l.forEach(function (p) { var e = els.get(p); if (!e) { e = document.createElement('section'); e.className = 'p ' + p.t; casa.appendChild(e); els.set(p, e); tamanhos.observe(e); } e.style.zoom = Z[p.g] || 1; var f = comFundo(p); e.classList.toggle('cartao', f); e.classList.toggle('limpa', !f); });
    pintar(); if (l.some(function (p) { return p.t === 'atalhos'; }) && !atalhos) mandar({ tipo: 'atalhos' }); if (l.some(function (p) { return p.t === 'tempo'; })) buscarTempo();
  }
  // peça nova acha um lugar livre; as outras ficam onde a pessoa deixou, sem sair da tela
  function por() {
    var k = devicePixelRatio || 1, a = { x: info.area.x / k, y: info.area.y / k, w: info.area.w / k, h: info.area.h / k }, postas = [], novo = false;
    els.forEach(function (e, p) { var z = Z[p.g] || 1; e.W = e.offsetWidth * z; e.H = e.offsetHeight * z; e.R = Math.max(e.H, (CHEIA[p.t] || 0) * z); var l = lugar(p); if (l) postas.push({ x: l.x, y: l.y, w: e.W, h: e.R }); });
    els.forEach(function (e, p) {
      var l = lugar(p); if (!l) { achou: for (var x = a.x + a.w - e.W - 28; x >= a.x; x -= 40) for (var y = a.y + 28; y + e.R <= a.y + a.h - 8; y += 20) { if (!postas.some(function (q) { return x < q.x + q.w + 14 && x + e.W + 14 > q.x && y < q.y + q.h + 14 && y + e.R + 14 > q.y; })) { l = { x: x, y: y }; break achou; } } l = l || { x: a.x + 28, y: a.y + 28 }; muda(p, l.x, l.y); postas.push({ x: l.x, y: l.y, w: e.W, h: e.R }); novo = true; }
      var z = Z[p.g] || 1, X = Math.max(a.x, Math.min(a.x + a.w - e.W, l.x)), Y = Math.max(a.y, Math.min(a.y + a.h - e.H, l.y)); e.style.left = X / z + 'px'; e.style.top = Y / z + 'px'; e.X = X; e.Y = Y;
    });
    forma(); if (novo) guardar();
  }
  function forma() { var k = devicePixelRatio || 1, l = []; els.forEach(function (e) { l.push({ x: Math.floor(e.X * k) - 6, y: Math.floor(e.Y * k) - 6, w: Math.ceil(e.W * k) + 12, h: Math.ceil(e.H * k) + 12 }); }); if (!menu.hidden) l.push({ x: menu.offsetLeft * k, y: menu.offsetTop * k, w: menu.offsetWidth * k, h: menu.offsetHeight * k }); if (leva) l = [{ x: 0, y: 0, w: innerWidth * k, h: innerHeight * k }]; mandar({ tipo: 'forma', partes: l }); }

  var leva = null, tamanhos = new ResizeObserver(function () { if (!leva) por(); }); // o conteúdo cresceu: não deixa sair da tela
  function de(e) { var s = e.target.closest('.p'), r = null; els.forEach(function (x, p) { if (x === s) r = p; }); return r; }
  casa.addEventListener('pointerdown', function (e) { fechar(); if (e.button || e.target.closest('button, textarea')) return; var p = de(e); if (!p) return; var el = els.get(p); leva = { p: p, e: el, dx: e.clientX - el.X, dy: e.clientY - el.Y, x0: e.clientX, y0: e.clientY }; el.setPointerCapture(e.pointerId); });
  casa.addEventListener('pointermove', function (e) { if (!leva) return; if (!leva.foi) { if (Math.hypot(e.clientX - leva.x0, e.clientY - leva.y0) < 4) return; leva.foi = true; leva.e.classList.add('leva'); mandar({ tipo: 'mexendo', sim: true }); forma(); } var q = alinhar(leva, e.clientX - leva.dx, e.clientY - leva.dy, e.altKey ? 'livre' : M.alinhar || 'guias'); muda(leva.p, q.x, q.y); por(); });
  // ---------- alinhar: linhas no centro, nas bordas e nas outras peças (Alt solta de tudo)
  var riscos = document.createElement('div'); riscos.id = 'riscos'; document.body.appendChild(riscos);
  function alinhar(l, x, y, modo) {
    var k = devicePixelRatio || 1, a = { x: info.area.x / k, y: info.area.y / k, w: info.area.w / k, h: info.area.h / k }, w = l.e.W, h = l.e.H, linhas = [];
    x = Math.max(a.x, Math.min(a.x + a.w - w, x)); y = Math.max(a.y, Math.min(a.y + a.h - h, y));
    var cx = a.x + a.w / 2, cy = a.y + a.h / 2, G = 32;
    if (modo === 'grade') { x = cx + Math.round((x - cx) / G) * G; y = cy + Math.round((y - cy) / G) * G; if (Math.abs(x + w / 2 - cx) < G / 2) x = cx - w / 2; if (Math.abs(y + h / 2 - cy) < G / 2) y = cy - h / 2; }
    if (modo !== 'livre') {
      var X = [[cx, a.y, a.y + a.h, 'c'], [a.x + 28, a.y, a.y + a.h, 'i'], [a.x + a.w - 28, a.y, a.y + a.h, 'f']], Y = [[cy, a.x, a.x + a.w, 'c'], [a.y + 28, a.x, a.x + a.w, 'i'], [a.y + a.h - 28, a.x, a.x + a.w, 'f']];
      els.forEach(function (e) {
        if (e === l.e) return; var y1 = Math.min(y, e.Y), y2 = Math.max(y + h, e.Y + e.H), x1 = Math.min(x, e.X), x2 = Math.max(x + w, e.X + e.W);
        X.push([e.X, y1, y2, 'i'], [e.X + e.W, y1, y2, 'f'], [e.X + e.W / 2, y1, y2, 'c'], [e.X - 14, y1, y2, 'f'], [e.X + e.W + 14, y1, y2, 'i']);
        Y.push([e.Y, x1, x2, 'i'], [e.Y + e.H, x1, x2, 'f'], [e.Y + e.H / 2, x1, x2, 'c'], [e.Y - 14, x1, x2, 'f'], [e.Y + e.H + 14, x1, x2, 'i']);
      });
      var perto = function (L, p, t) { var m = null; L.forEach(function (q) { var d = q[0] - (q[3] === 'i' ? p : q[3] === 'f' ? p + t : p + t / 2); if (Math.abs(d) <= (modo === 'grade' ? .5 : 7) && (!m || Math.abs(d) < Math.abs(m.d))) m = { d: d, q: q }; }); return m; };
      var mx = perto(X, x, w), my = perto(Y, y, h); if (mx) { x += mx.d; linhas.push('<i style="left:' + mx.q[0] + 'px;top:' + mx.q[1] + 'px;height:' + (mx.q[2] - mx.q[1]) + 'px"></i>'); } if (my) { y += my.d; linhas.push('<b style="top:' + my.q[0] + 'px;left:' + my.q[1] + 'px;width:' + (my.q[2] - my.q[1]) + 'px"></b>'); }
    }
    riscos.className = modo; riscos.style.backgroundPosition = cx + 'px ' + cy + 'px'; riscos.innerHTML = linhas.join(''); return { x: x, y: y };
  }
  function solta() { if (!leva) return; var l = leva; leva = null; riscos.className = ''; riscos.innerHTML = ''; l.e.classList.remove('leva'); if (l.foi) { muda(l.p, l.e.X, l.e.Y); mandar({ tipo: 'mexendo', sim: false }); por(); guardar(); } }
  casa.addEventListener('pointerup', solta); casa.addEventListener('pointercancel', solta);
  casa.addEventListener('click', function (e) { var c = e.target.closest('[data-c]'); if (c) mandar({ tipo: 'midia', c: c.dataset.c }); });
  casa.addEventListener('dblclick', function (e) { var a = e.target.closest('[data-a]'); if (a) mandar({ tipo: 'abrir', caminho: atalhos[+a.dataset.a].caminho }); });
  casa.addEventListener('focusin', function (e) { if (e.target.tagName === 'TEXTAREA') return; }); casa.addEventListener('pointerdown', function (e) { if (e.target.tagName === 'TEXTAREA') mandar({ tipo: 'foco' }); });
  var tn = null; casa.addEventListener('input', function (e) { var p = de(e); if (!p) return; p.txt = e.target.value; clearTimeout(tn); tn = setTimeout(guardar, 700); });
  casa.addEventListener('focusout', function (e) { if (e.target.tagName !== 'TEXTAREA') return; clearTimeout(tn); var p = de(e); if (p) els.get(p).h = D.nota(p); guardar(); mandar({ tipo: 'semFoco' }); });
  document.addEventListener('contextmenu', function (e) {
    e.preventDefault(); var p = de(e); if (!p) return; menu.innerHTML = '<div class="g">' + [['p', 'P'], ['m', 'M'], ['g', 'G']].map(function (x) { return '<button data-g="' + x[0] + '" class="' + (x[0] === (p.g || 'm') ? 'on' : '') + '" aria-label="Tamanho ' + x[1] + '">' + x[1] + '</button>'; }).join('') + '</div><button data-fundo role="menuitemcheckbox" aria-checked="' + comFundo(p) + '">' + svg(comFundo(p) ? 'certo' : 'quadro', 14) + 'Com fundo</button>' +
      '<button data-meio="x">' + svg('centro-h', 14) + 'Centralizar de lado a lado</button><button data-meio="y">' + svg('centro-v', 14) + 'Centralizar na altura</button>' +
      ((info.telas || []).length > 1 ? '<div class="g">' + info.telas.map(function (c, i) { return [c, 'Tela ' + (i + 1)]; }).concat([['todas', 'Todas']]).map(function (x) { return '<button data-tela="' + x[0] + '" class="' + (x[0] === p.tela ? 'on' : '') + '">' + x[1] + '</button>'; }).join('') + '</div>' : '') + '<button data-tira>' + svg('x', 14) + 'Tirar daqui</button>'; menu.hidden = false; menu.p = p;
    menu.style.left = Math.min(e.clientX, innerWidth - 258) + 'px'; menu.style.top = Math.min(e.clientY, innerHeight - menu.offsetHeight - 8) + 'px'; forma();
  });
  menu.addEventListener('click', function (e) { var b = e.target.closest('button'), p = menu.p; if (!b) return; if (b.dataset.g) p.g = b.dataset.g; else if (b.dataset.fundo !== undefined) p.f = !comFundo(p); else if (b.dataset.tela) p.tela = b.dataset.tela;
    else if (b.dataset.meio) { var e2 = els.get(p), k = devicePixelRatio || 1, a = info.area; muda(p, b.dataset.meio === 'x' ? a.x / k + (a.w / k - e2.W) / 2 : e2.X, b.dataset.meio === 'y' ? a.y / k + (a.h / k - e2.H) / 2 : e2.Y); } else M.pecas = M.pecas.filter(function (x) { return x !== p; }); fechar(); desenhar(); guardar(); });
  function fechar() { if (!menu.hidden) { menu.hidden = true; forma(); } }

  // visual "Cor da música": as peças pegam a cor da capa, escura o bastante para o texto branco
  var daMusica = false, capaVista = null;
  function corDaCapa() {
    var u = daMusica && midia && midia.tem && midia.capa || ''; if (u === capaVista) return; capaVista = u; var h = document.documentElement;
    if (!u) { h.style.removeProperty('--bg'); h.style.removeProperty('--card'); return; }
    var i = new Image(); i.onload = function () {
      try {
        var c = document.createElement('canvas'); c.width = c.height = 24; var x = c.getContext('2d'); x.drawImage(i, 0, 0, 24, 24); var d = x.getImageData(0, 0, 24, 24).data, s = [0, 0, 0], t = 0;
        for (var j = 0; j < d.length; j += 4) { var a = Math.max(d[j], d[j + 1], d[j + 2]), b = Math.min(d[j], d[j + 1], d[j + 2]), p = (a - b) / 255 + .04; s[0] += d[j] * p; s[1] += d[j + 1] * p; s[2] += d[j + 2] * p; t += p; }
        s = s.map(function (v) { return v / t; }); var m = Math.min(1, 74 / Math.max(1, s[0] * .3 + s[1] * .59 + s[2] * .11)); if (capaVista !== u) return;
        h.style.setProperty('--bg', 'rgb(' + s.map(function (v) { return Math.round(v * m); }).join(',') + ')'); h.style.setProperty('--card', 'rgba(255,255,255,.12)');
      } catch (e) { }
    }; i.src = u;
  }

  function buscarTempo() {
    var g = cfg.cidadeGeo; if (!g || Date.now() - tempoEm < 15 * 60000) return; tempoEm = Date.now();
    fetch('https://api.open-meteo.com/v1/forecast?latitude=' + g.lat + '&longitude=' + g.lon + '&current=temperature_2m,weather_code,is_day&hourly=temperature_2m,weather_code,is_day&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=2').then(function (r) { return r.json(); }).then(function (d) {
      var i = d.hourly.time.findIndex(function (t) { return new Date(t) > new Date(); }), h = []; for (var j = i; h.length < 5 && j < d.hourly.time.length; j += 2) h.push({ h: new Date(d.hourly.time[j]).getHours(), t: Math.round(d.hourly.temperature_2m[j]), c: d.hourly.weather_code[j], dia: !!d.hourly.is_day[j] });
      tempo = { t: Math.round(d.current.temperature_2m), c: d.current.weather_code, dia: !!d.current.is_day, max: Math.round(d.daily.temperature_2m_max[0]), min: Math.round(d.daily.temperature_2m_min[0]), h: h }; pintar('tempo');
    }).catch(function () { tempoEm = Date.now() - 13 * 60000; });
  }
  (function minuto() { var d = new Date(); setTimeout(function () { pintar('relogio'); pintar('calendario'); if (minhas().some(function (p) { return p.t === 'tempo'; })) buscarTempo(); minuto(); }, 60000 - d.getSeconds() * 1000 - d.getMilliseconds() + 40); })();
  new ResizeObserver(function () { if (!leva) por(); }).observe(casa); document.fonts.ready.then(por);
  window.mesa = {
    config: function (c, i) {
      info = i; var cid = JSON.stringify(cfg.cidadeGeo); cfg = c; if (JSON.stringify(c.cidadeGeo) !== cid) { tempo = null; tempoEm = 0; }
      var T = c.mesa && c.mesa.tema || 'ilhota', claro = T === 'clara' || T === 'ilhota' && c.visual === 'clara', cor = T === 'ilhota' && /^#[0-9a-f]{6}$/i.test(c.cor || '') ? c.cor : claro ? '#0d0d0d' : '#ffffff', r = parseInt(cor.slice(1), 16), luz = ((r >> 16) * 299 + (r >> 8 & 255) * 587 + (r & 255) * 114) / 1000; if (claro && luz > 185) { cor = '#1f4fe0'; luz = 90; } var h = document.documentElement; h.classList.toggle('clara', claro); h.classList.toggle('vidro', T === 'ilhota' && c.visual === 'vidro'); daMusica = T === 'ilhota' && (c.visual || 'musica') === 'musica'; corDaCapa(); h.style.setProperty('--cor', cor); h.style.setProperty('--cor-txt', luz > 150 ? '#000' : '#fff');
      if (leva) return; var n = c.mesa && Array.isArray(c.mesa.pecas) ? c.mesa : { pecas: [] };
      // reaproveita as peças que já estão na tela (a nota que está sendo escrita não perde letra)
      n = Object.assign({}, n, { pecas: n.pecas.map(function (p) { var v = M.pecas.find(function (q) { return q.t === p.t && q.tela === p.tela; }); if (!v) return Object.assign({}, p); var escrevendo = p.t === 'nota' && els.get(v) && els.get(v).contains(document.activeElement), txt = v.txt; Object.assign(v, p); if (typeof p.x !== 'number') { delete v.x; delete v.y; } if (typeof p.f !== 'boolean') delete v.f; if (escrevendo) v.txt = txt; return v; }) }); M = n; desenhar();
    },
    midia: function (m) { midia = m; pintar('musica'); corDaCapa(); }, atalhos: function (l) { atalhos = l || []; pintar('atalhos'); }, saiu: function () { fechar(); if (document.activeElement && document.activeElement !== document.body) document.activeElement.blur(); }
  };
})();
