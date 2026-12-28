// Explorador da Ilhota. Conversa com app/Ilhota/Explorador.cs: pedir(tipo, dados) devolve a resposta; window.exp recebe os avisos.
(function () {
  'use strict';
  var $ = function (s) { return document.querySelector(s); }, web = window.chrome && window.chrome.webview, ESC = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' };
  function esc(t) { return String(t).replace(/[&<>"']/g, function (c) { return ESC[c]; }); }
  function svg(n, t, cheio) { var i = window.ICONES[n]; return i ? '<svg width="' + (t || 18) + '" height="' + (t || 18) + '" viewBox="0 0 256 256" fill="currentColor" aria-hidden="true">' + (cheio ? i.f : i.b) + '</svg>' : ''; }
  function norm(t) { return String(t).toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, ''); }
  var espera = {}, numero = 0;
  function mandar(tipo, d) { var o = Object.assign({ tipo: tipo }, d || {}); if (web) web.postMessage(JSON.stringify(o)); }
  function pedir(tipo, d) { return new Promise(function (ok) { var n = ++numero; espera[n] = ok; mandar(tipo, Object.assign({ n: n }, d || {})); }); }

  // ---------------------------------------------------------------- estado
  var cfg = {}, abas = [], at = 0, lugares = { pastas: [], discos: [], lixeira: 0 }, recortados = {}, prontas = false, colator = new Intl.Collator('pt-BR', { numeric: true, sensitivity: 'base' });
  function opc(k, p) { return cfg[k] === undefined ? p : cfg[k]; }
  function guardar(k, v) { cfg[k] = v; mandar('guardar', { explorador: cfg }); }
  // cada pasta lembra o seu jeito (lista ou grade, tamanho, ordem); as outras seguem o padrão, que começa em lista
  function chaveVer(a) { a = a || A(); return a && a.caminho ? a.caminho.toLowerCase().replace(/\\$/, '') : ''; }
  function pv(k, p, a) { var o = (cfg.vistas || {})[chaveVer(a)]; if (o && o[k] !== undefined) return o[k]; var g = cfg.padrao || {}; return g[k] !== undefined ? g[k] : p; }
  function mudarVer(m, vivo) { var v = cfg.vistas = cfg.vistas || {}, c = chaveVer(), o = Object.assign({}, v[c], m); delete v[c]; v[c] = o; var l = Object.keys(v); if (l.length > 400) l.slice(0, l.length - 400).forEach(function (x) { delete v[x]; }); if (!vivo) mandar('guardar', { explorador: cfg }); }
  function verEmTodas() { cfg.padrao = { vista: pv('vista', 'lista'), tam: pv('tam', 92), ordem: pv('ordem', 'nome'), desc: pv('desc', false) }; cfg.vistas = {}; mandar('guardar', { explorador: cfg }); abas.forEach(ordenar); desenhar(); recado('Todas as pastas ficam deste jeito'); }
  function A() { return abas[at]; }
  function lixo(a) { return (a || A()).caminho === 'lixeira'; } function inicio(a) { return (a || A()).caminho === 'inicio'; } function comum(a) { return !lixo(a) && !inicio(a); }
  function junta(p, n) { return p.replace(/\\$/, '') + '\\' + n; } function pai(p) { p = p.replace(/\\$/, ''); if (/^\\\\[^\\]+\\[^\\]+$/.test(p) || /^[a-z]:$/i.test(p)) return 'inicio'; var i = p.lastIndexOf('\\'); var r = p.slice(0, i); return /^[a-z]:$/i.test(r) ? r + '\\' : r; }
  function nomeDe(p) { if (p === 'inicio') return 'Início'; if (p === 'lixeira') return 'Lixeira'; var l = lugares.pastas.concat(lugares.discos).find(function (x) { return x.caminho.toLowerCase() === p.toLowerCase(); }); return l ? l.nome : p.replace(/\\$/, '').split('\\').pop(); }
  function raiz(p) { return p.startsWith('\\\\') ? p.split('\\').slice(0, 4).join('\\').toLowerCase() : p.slice(0, 2).toLowerCase(); }

  // ---------------------------------------------------------------- tipos de arquivo
  var TIPO = {}, NOMES = { imagem: 'Imagem', video: 'Vídeo', audio: 'Áudio', pdf: 'PDF', doc: 'Documento', planilha: 'Planilha', slides: 'Apresentação', zip: 'Compactado', texto: 'Texto', codigo: 'Código', app: 'Programa', atalho: 'Atalho', disco: 'Imagem de disco', outro: 'Arquivo' };
  [['imagem', 'arq-imagem', '#4aa8ff', 'png jpg jpeg jfif gif webp avif bmp ico svg heic tif tiff raw psd'], ['video', 'video', '#b07cff', 'mp4 m4v mov webm mkv avi wmv flv ts'], ['audio', 'audio', '#ff6fa3', 'mp3 m4a aac wav ogg opus flac wma'], ['pdf', 'pdf', '#ff6b5e', 'pdf'], ['doc', 'doc', '#5b9dff', 'doc docx odt rtf'], ['planilha', 'planilha', '#3ccb7f', 'xls xlsx xlsm ods csv'], ['slides', 'fotos', '#ff9a4d', 'ppt pptx odp'], ['zip', 'zip', '#e0b04a', 'zip rar 7z tar gz xz'], ['texto', 'texto', '#a9b4c0', 'txt md log ini cfg conf srt vtt'], ['codigo', 'terminal', '#53c7c0', 'js ts json html htm css xml py cs java c cpp h rs go php sh bat cmd ps1 yml yaml toml lua sql'], ['app', 'app', '#a9b4c0', 'exe msi appx'], ['atalho', 'link', '#a9b4c0', 'lnk url'], ['disco', 'disco', '#a9b4c0', 'iso img vhd vhdx']].forEach(function (t) { t[3].split(' ').forEach(function (e) { TIPO[e] = { t: t[0], ic: t[1], cor: t[2] }; }); });
  var OUTRO = { t: 'outro', ic: 'arquivo', cor: '#a9b4c0' };
  function ext(n) { var i = n.lastIndexOf('.'); return i > 0 ? n.slice(i + 1).toLowerCase() : ''; }
  function tipo(x) { return TIPO[ext(x.n)] || OUTRO; }
  function aVista(x) { return !x.p && (!opc('ext', true) || /^(lnk|url)$/.test(ext(x.n))) && ext(x.n) ? x.n.slice(0, x.n.lastIndexOf('.')) : x.n; }
  function cara(x, t) {
    if (x.p) return '<span class="cara"><span class="pasta">' + svg('pasta', 24, true) + '</span></span>';
    var k = tipo(x), u = '', base = 'https://arquivo.ilhota.app/', q = '?s=' + Math.min(512, Math.round(t * (window.devicePixelRatio || 1))) + '&m=' + x.m + '&p=' + encodeURIComponent(x.c);
    if (/^(imagem|video|pdf)$/.test(k.t)) u = base + 'mini' + q; else if (/^(app|atalho)$/.test(k.t)) u = base + 'icone' + q;
    return '<span class="cara"><span class="folha" style="--c:' + k.cor + '">' + svg(k.ic, 24, true) + '</span>' + (u ? '<img alt="" draggable="false" src="' + esc(u) + '"' + (/icone/.test(u) ? ' class="ic"' : '') + '>' : '') + '</span>';
  }
  document.addEventListener('load', function (e) { if (e.target.tagName === 'IMG' && e.target.closest('.cara')) e.target.classList.add('veio'); }, true);
  document.addEventListener('error', function (e) { if (e.target.tagName === 'IMG' && e.target.closest('.cara')) e.target.remove(); }, true);
  function tam(b) { if (b < 1024) return b + ' B'; var u = ['KB', 'MB', 'GB', 'TB'], i = -1; do { b /= 1024; i++; } while (b >= 1000 && i < 3); return (b < 10 ? b.toFixed(1).replace('.', ',') : Math.round(b)) + ' ' + u[i]; }
  function quando(ms) { var d = new Date(ms), h = new Date(), hora = d.toLocaleTimeString('pt-BR', { hour: '2-digit', minute: '2-digit' }); if (d.toDateString() === h.toDateString()) return 'Hoje, ' + hora; h.setDate(h.getDate() - 1); if (d.toDateString() === h.toDateString()) return 'Ontem, ' + hora; return d.toLocaleDateString('pt-BR') + ' ' + hora; }

  // ---------------------------------------------------------------- abas e caminho
  function novaAba(p, atras) { abas.splice(at + 1, 0, { caminho: '', volta: [], vai: [], itens: [], ver: [], sel: {}, foco: '', rol: 0, q: '', achados: null }); if (!atras || abas.length === 1) at = abas.length === 1 ? 0 : at + 1; ir(p, false, abas[atras && abas.length > 1 ? at + 1 : at]); }
  function ir(p, dasSetas, a, marcar) {
    a = a || A(); if (!p) p = 'inicio'; if (/^[a-z]:$/i.test(p)) p += '\\';
    if (a.caminho && a.caminho !== p && !dasSetas) { a.volta.push({ p: a.caminho, rol: a.rol, foco: a.foco }); a.vai = []; }
    var mudou = a.caminho !== p; a.caminho = p; if (mudou) { a.itens = []; a.ver = []; a.sel = {}; a.foco = ''; a.rol = 0; a.q = ''; a.achados = null; a.erro = null; }
    a.carregando = true; a.marcar = marcar || null; if (a === A()) { desenharTudo(); }
    vigiar(); return carregar(a);
  }
  function seta(d) { var a = A(), de = d < 0 ? a.volta : a.vai, para = d < 0 ? a.vai : a.volta, x = de.pop(); if (!x) return; var antes = a.caminho; para.push({ p: antes, rol: a.rol, foco: a.foco }); ir(x.p, true, a).then(function () { a.rol = x.rol; if (x.foco && !a.foco) { a.foco = x.foco; a.sel[x.foco] = 1; } if (a === A()) { area.scrollTop = a.rol; pintar(); rodape(); } }); }
  function subir() { var a = A(), p = a.caminho; if (inicio(a)) return; ir(lixo(a) ? 'inicio' : pai(p), false, a, p); }
  // pasta protegida: pergunta numa janelinha, como o Windows; quem autoriza mesmo é o aviso dele, que vem em seguida
  function liberar() {
    var a = A(), p = a.caminho;
    perguntar('Permitir abrir “' + nomeDe(p) + '”?', 'O Windows protege esta pasta. Se você permitir, vai poder ver o que tem nela daqui em diante, sem poder mudar nada.', [['sim', svg('cadeado', 15) + 'Permitir', 'principal']]).then(function (r) {
      if (r !== 'sim' || a.caminho !== p) return; a.pedindo = true; if (a === A()) desenhar();
      pedir('liberar', { caminho: p }).then(function (r) { a.pedindo = false; if (a.caminho !== p) return; if (r.ok) return carregar(a).then(function () { if (a.erro === 'acesso') recado('O Windows recusou a permissão para esta pasta'); }); if (a === A()) desenhar(); if (!r.desistiu) recado('O Windows recusou a permissão para esta pasta'); });
    });
  }
  function nomeDe(p) { return p.replace(/\\+$/, '').split('\\').pop() || p; }
  function carregar(a) {
    var p = a.caminho; if (p === 'inicio') { a.carregando = false; lugaresNovos(); if (a === A()) desenhar(); return Promise.resolve(); }
    return pedir('listar', { caminho: p, ocultos: opc('ocultos', false) }).then(function (r) {
      if (a.caminho !== p) return; a.carregando = false; var nova = r.erro === 'acesso' && a.negada !== p; a.negada = r.erro === 'acesso' ? p : ''; a.erro = r.erro || null; if (nova && a === A()) setTimeout(function () { if (a === A() && a.caminho === p && a.erro === 'acesso' && veu.hidden) liberar(); }, 0);
      a.itens = (r.itens || []).map(function (x) { return { n: x[0], p: x[1], t: x[2], m: x[3], o: x[4], c: x[5] || junta(p, x[0]), de: x[6] }; });
      var tem = {}; a.itens.forEach(function (x) { tem[x.c] = 1; }); Object.keys(a.sel).forEach(function (c) { if (!tem[c] && !a.achados) delete a.sel[c]; });
      ordenar(a); if (a.marcar) { var l = [].concat(a.marcar).map(function (c) { return c.toLowerCase(); }), m = a.ver.filter(function (x) { return l.indexOf(x.c.toLowerCase()) >= 0; }); if (m.length) { a.sel = {}; m.forEach(function (x) { a.sel[x.c] = 1; }); a.foco = m[0].c; } a.marcar = null; if (a === A()) { desenhar(); trazer(a.foco); return; } }
      if (a === A()) desenhar();
    });
  }
  function ordenar(a) {
    var o = pv('ordem', 'nome', a), s = pv('desc', false, a) ? -1 : 1, q = norm(a.q.trim()), l = a.achados || (q ? a.itens.filter(function (x) { var n = norm(x.n); return q.split(/\s+/).every(function (p) { return n.indexOf(p) >= 0; }); }) : a.itens);
    if (lixo(a) && !cfg.ordemLixo) { o = 'data'; s = -1; }
    a.ver = l.slice().sort(function (x, y) { if (x.p !== y.p) return y.p - x.p; var d = o === 'data' ? x.m - y.m : o === 'tam' ? x.t - y.t : o === 'tipo' ? colator.compare(x.p ? '' : tipo(x).t + ext(x.n), y.p ? '' : tipo(y).t + ext(y.n)) : 0; return (d || colator.compare(x.n, y.n)) * s; });
    a.pos = {}; a.ver.forEach(function (x, i) { a.pos[x.c] = i; });
  }
  var vigiando = ''; function vigiar() { var l = abas.map(function (a) { return a.caminho; }).filter(function (p, i, t) { return p !== 'inicio' && p !== 'lixeira' && t.indexOf(p) === i; }), s = l.join('|'); if (s !== vigiando) { vigiando = s; mandar('vigiar', { itens: l }); } }
  function fecharAba(i) { if (abas.length === 1) { mandar('janela', { acao: 'fechar' }); return; } fechadas.push(abas[i].caminho); abas.splice(i, 1); if (at > i || at >= abas.length) at = Math.max(0, at - 1); desenharTudo(); vigiar(); } var fechadas = [];
  function trocarAba(i) { if (i < 0 || i >= abas.length || i === at) return; if (editando) editando.blur(); at = i; desenharTudo(); }

  // ---------------------------------------------------------------- desenho
  var area = $('#area'), chao = $('#chao'), vazio = $('#vazio'), G = { cols: 1, w: 0, h: 0 };
  vazio.addEventListener('click', function (e) { var b = e.target.closest('[data-liberar]'); if (b && !b.disabled) liberar(); });
  function desenharTudo() { desenharAbas(); desenharLado(); desenharTrilha(); $('#q').value = A().q; desenhar(); area.scrollTop = A().rol; pintar(); mandar('titulo', { texto: nomeDe(A().caminho) }); }
  function desenharAbas() {
    $('#abas').innerHTML = abas.map(function (a, i) { return '<div class="aba' + (i === at ? ' on' : '') + '" role="tab" tabindex="-1" aria-selected="' + (i === at) + '" data-aba="' + i + '" style="app-region:no-drag" title="' + esc(a.caminho) + '"><span>' + esc(nomeDe(a.caminho)) + '</span><i data-x="' + i + '" role="button" aria-label="Fechar a aba">' + svg('x', 11) + '</i></div>'; }).join('');
    $('#volta').disabled = !A().volta.length; $('#vai').disabled = !A().vai.length; $('#sobe').disabled = inicio();
  }
  function desenharLado() {
    var p = A().caminho.toLowerCase(), b = function (c, nome, ic, extra) { return '<button class="lg' + (c.toLowerCase() === p ? ' on' : '') + '" data-ir="' + esc(c) + '" title="' + esc(nome) + '">' + svg(ic, 17, c.toLowerCase() === p) + '<span>' + esc(nome) + '</span>' + (extra || '') + '</button>'; };
    var fix = opc('fixadas', []);
    $('#lado').innerHTML = b('inicio', 'Início', 'casa') + lugares.pastas.map(function (x) { return b(x.caminho, x.nome, x.ic); }).join('') +
      (fix.length || lugares.drive ? '<div class="lg-t">Fixadas</div>' + (lugares.drive ? b(lugares.drive, 'Google Drive', 'nuvem') : '') + fix.map(function (c) { return b(c, nomeDe(c), 'pasta'); }).join('') : '') +
      '<div class="lg-t">Este PC</div>' + lugares.discos.map(function (d) { return b(d.caminho, d.nome, d.ic, usoHtml(d)).replace('class="lg', 'class="lg disco'); }).join('') + '<span style="flex:1"></span>' + b('lixeira', 'Lixeira', 'lixeira', lugares.lixeira ? '<small>' + lugares.lixeira + '</small>' : '');
  }
  function usoHtml(d) { var u = d.total ? (d.total - d.livre) / d.total : 0; return '<span class="uso' + (u > .92 ? ' cheio' : '') + '" title="' + tam(d.livre) + ' livres de ' + tam(d.total) + '"><b style="width:' + (u * 100).toFixed(1) + '%"></b></span>'; }
  function desenharTrilha() {
    var p = A().caminho, t = $('#trilha'); if (!comum()) { t.innerHTML = '<button data-ir="' + p + '">' + nomeDe(p) + '</button>'; return; }
    var l = [], x = p, conhecida; while (x !== 'inicio' && l.length < 40) { conhecida = lugares.pastas.some(function (y) { return y.caminho.toLowerCase() === x.toLowerCase(); }); l.unshift(x); if (conhecida) break; x = pai(x); }
    if (l.length > 4) l = [l[0], null].concat(l.slice(-2)); t.innerHTML = l.map(function (c) { return c ? '<button data-ir="' + esc(c) + '" title="' + esc(c) + '">' + esc(nomeDe(c)) + '</button>' : '<button data-ir="' + esc(pai(l[2])) + '" title="' + esc(pai(l[2])) + '">…</button>'; }).join(svg('direita', 11));
  }
  function editarTrilha() { var t = $('#trilha'), i = document.createElement('input'); i.value = comum() ? A().caminho : ''; i.setAttribute('aria-label', 'Caminho'); i.spellcheck = false; t.innerHTML = ''; t.appendChild(i); i.focus(); i.select();
    i.onkeydown = function (e) { e.stopPropagation(); if (e.key === 'Escape') { i.onblur = null; desenharTrilha(); area.focus(); } if (e.key === 'Enter') { var v = i.value.trim().replace(/^"|"$/g, ''); if (!v) return; if (/^[a-z]:$/i.test(v)) v += '\\'; pedir('existe', { caminho: v }).then(function (r) { if (r.ok) { i.onblur = null; ir(v); area.focus(); } else if (r.arquivo) { i.onblur = null; ir(pai(v), false, null, v); area.focus(); } else { recado('Não achei esse caminho'); i.select(); } }); } }; i.onblur = desenharTrilha; }

  function emLista() { return pv('vista', 'lista') === 'lista' || lixo(); }
  var COLS = 'minmax(150px, 1fr) minmax(0, 150px) minmax(0, 110px) minmax(0, 90px)';
  function desenhar() {
    var a = A(), li = emLista(); area.className = 'area ' + (li ? 'lista' : 'grade'); $('#modo').innerHTML = svg(pv('vista', 'lista') === 'lista' ? 'grade' : 'linhas', 18); $('#modo').title = pv('vista', 'lista') === 'lista' ? 'Ver em grade' : 'Ver em lista';
    var ca = $('#cabeca'); ca.hidden = !li || inicio(); if (!ca.hidden) { ca.style.gridTemplateColumns = COLS; var o = lixo() && !cfg.ordemLixo ? 'data' : pv('ordem', 'nome'), de = lixo() && !cfg.ordemLixo ? true : pv('desc', false); ca.innerHTML = [['nome', 'Nome'], ['data', lixo() ? 'Apagado em' : 'Mudou em'], ['tipo', 'Tipo'], ['tam', 'Tamanho']].map(function (x) { return '<button data-ordem="' + x[0] + '" class="' + (o === x[0] ? 'on' + (de ? ' desc' : '') : '') + '">' + x[1] + (o === x[0] ? svg('acima', 11) : '') + '</button>'; }).join(''); }
    vazio.hidden = true; pool = {}; chao.innerHTML = '';
    if (inicio(a)) { chao.style.height = 'auto'; chao.innerHTML = inicioHtml(); rodape(); return; }
    if (!a.carregando && !a.ver.length && !a.procurando) {
      var m = { acesso: ['cadeado', 'Pasta protegida', ''], sumiu: ['pasta', 'Esta pasta não existe mais', ''], outro: ['pasta', 'Não consegui abrir esta pasta', ''] }[a.erro] || (a.q ? ['busca', 'Nada com esse nome', ''] : lixo() ? ['lixeira', 'A Lixeira está vazia', ''] : ['pasta', 'Pasta vazia', '']);
      vazio.innerHTML = svg(m[0], 44) + '<b>' + m[1] + '</b>' + (a.erro === 'acesso' ? (a.pedindo ? '<span>Responda ao aviso do Windows</span>' : '<button class="bt" data-liberar>Permitir</button>') : ''); vazio.hidden = false;
    }
    medir(); pintar(); rodape();
  }
  function medir() {
    var w = area.clientWidth, n = A().ver.length; if (emLista()) { G = { cols: 1, w: w - 20, h: 40, x: 10, y: 2 }; } else { var t = pv('tam', 92), cw = t + 44; G = { cols: Math.max(1, Math.floor((w - 20) / cw)), h: t + 62, x: 10, y: 4, t: t }; G.w = (w - 20) / G.cols; chao.style.setProperty('--t', t + 'px'); }
    chao.style.height = Math.ceil(n / G.cols) * G.h + 16 + 'px';
  }
  var pool = {};
  // só existem na página os itens à vista (uma pasta com 100 mil arquivos abre igual a uma com 10)
  function pintar() {
    var a = A(); if (inicio(a)) return; var de = Math.max(0, Math.floor((area.scrollTop - G.y) / G.h) - 2) * G.cols, ate = Math.min(a.ver.length, (Math.ceil((area.scrollTop + area.clientHeight) / G.h) + 2) * G.cols), viva = {}, f = document.createDocumentFragment();
    for (var i = de; i < ate; i++) {
      var x = a.ver[i], e = pool[x.c]; viva[x.c] = 1;
      if (e && e.assina !== x.n + x.t + x.m) { e.remove(); e = null; }
      if (!e) { e = document.createElement('div'); e.assina = x.n + x.t + x.m; e.className = 'it'; e.setAttribute('role', 'option'); e.dataset.c = x.c; e.innerHTML = dentro(x); if (emLista()) e.style.gridTemplateColumns = COLS; pool[x.c] = e; f.appendChild(e); }
      e.style.cssText += ';left:' + (G.x + (i % G.cols) * G.w) + 'px;top:' + (G.y + Math.floor(i / G.cols) * G.h) + 'px;width:' + (G.w - (emLista() ? 0 : 4)) + 'px;height:' + (G.h - (emLista() ? 2 : 4)) + 'px';
      e.classList.toggle('sel', !!a.sel[x.c]); e.setAttribute('aria-selected', !!a.sel[x.c]); e.classList.toggle('foco', a.foco === x.c && document.activeElement === area); e.classList.toggle('cortado', !!recortados[x.c]); e.classList.toggle('oculto', !!x.o);
    }
    Object.keys(pool).forEach(function (c) { if (!viva[c]) { if (editando && pool[c].contains(editando)) return; pool[c].remove(); delete pool[c]; } }); chao.appendChild(f);
  }
  function dentro(x) {
    var nm = '<span class="nome" title="' + esc(x.n) + '">' + esc(aVista(x)) + '</span>'; if (!emLista()) return cara(x, pv('tam', 92)) + nm;
    return '<span class="nl">' + cara(x, 24) + nm + (A().achados || x.de ? '<small title="' + esc(pai(x.de || x.c)) + '">' + esc(pai(x.de || x.c)) + '</small>' : '') + '</span><span>' + quando(x.m) + '</span><span>' + (x.p ? 'Pasta' : NOMES[tipo(x).t]) + '</span><span>' + (x.p && !lixo() ? '' : tam(x.t)) + '</span>';
  }
  function rodape() {
    var a = A(), s = escolhidos(); if (inicio(a)) { $('#conta').textContent = ''; $('#acoes').innerHTML = ''; return; }
    var b = s.reduce(function (t, x) { return t + (x.p ? 0 : x.t); }, 0), n = a.ver.length;
    $('#conta').textContent = a.carregando && !n ? '' : (s.length ? (s.length === 1 ? aVista(s[0]) : s.length + ' escolhidos') + (b ? ', ' + tam(b) : '') : n === 1 ? '1 item' : n.toLocaleString('pt-BR') + ' itens') + (a.procurando ? ' · procurando nas pastas de dentro…' : '');
    $('#acoes').innerHTML = lixo(a) ? (s.length ? '<button class="bt" data-f="restaurar">Restaurar</button>' : n ? '<button class="bt" data-f="esvaziar">Esvaziar a Lixeira</button>' : '') : s.length ? [['copiar', 'copiar', 'Copiar'], ['cortar', 'cortar', 'Recortar'], ['renomear', 'renomear', 'Renomear'], ['apagar', 'lixo', 'Mandar para a Lixeira']].map(function (x) { return '<button class="ib" data-f="' + x[0] + '" aria-label="' + x[2] + '" title="' + x[2] + '">' + svg(x[1], 17) + '</button>'; }).join('') : '';
  }
  function inicioHtml() {
    return '<div class="inicio"><h2>Pastas</h2><div class="ini-g">' + lugares.pastas.concat(lugares.drive ? [{ nome: 'Google Drive', ic: 'nuvem', caminho: lugares.drive }] : [], opc('fixadas', []).map(function (c) { return { nome: nomeDe(c), ic: 'pasta', caminho: c }; })).map(function (x) { return '<button class="ini-c" data-ir="' + esc(x.caminho) + '">' + svg(x.ic, 22) + '<span>' + esc(x.nome) + '</span></button>'; }).join('') + '</div><h2>Este PC</h2><div class="ini-g">' +
      lugares.discos.map(function (d) { return '<button class="ini-c ini-d" data-ir="' + esc(d.caminho) + '">' + svg(d.ic, 22) + '<span>' + esc(d.nome) + '</span><small>' + tam(d.livre) + ' livres</small>' + usoHtml(d) + '</button>'; }).join('') + '</div></div>';
  }
  function trazer(c) { var i = A().pos && A().pos[c]; if (i === undefined) return; var y = G.y + Math.floor(i / G.cols) * G.h; if (y < area.scrollTop) area.scrollTop = y - 4; else if (y + G.h > area.scrollTop + area.clientHeight) area.scrollTop = y + G.h - area.clientHeight + 8; pintar(); }
  function lugaresNovos() { pedir('lugares').then(function (l) { if (!l || !l.pastas) return; lugares = l; if (!abas.length) return; desenharLado(); desenharTrilha(); desenharAbas(); if (inicio()) desenhar(); }); }
  area.addEventListener('scroll', function () { A().rol = area.scrollTop; pintar(); }, { passive: true });
  new ResizeObserver(function () { if (abas.length && !inicio()) { medir(); pintar(); } }).observe(area);
  area.addEventListener('focus', pintar); area.addEventListener('blur', pintar);

  // ---------------------------------------------------------------- escolher
  function escolhidos() { var a = A(); return a.ver.filter(function (x) { return a.sel[x.c]; }); }
  function so(c) { var a = A(); a.sel = {}; if (c) a.sel[c] = 1; a.foco = a.ancora = c || ''; pintar(); rodape(); }
  function ate(c, somar) { var a = A(), i = a.pos[a.ancora], j = a.pos[c]; if (i === undefined) { so(c); return; } if (!somar) a.sel = {}; for (var k = Math.min(i, j); k <= Math.max(i, j); k++) a.sel[a.ver[k].c] = 1; a.foco = c; pintar(); rodape(); }
  function item(c) { var a = A(), i = a.pos && a.pos[c]; return i === undefined ? null : a.ver[i]; }
  var gesto = null, laco = $('#laco');
  area.addEventListener('pointerdown', function (e) {
    if (inicio() || e.target.closest('.nome-ed') || e.offsetX > area.clientWidth && e.target === area) return; if (editando) editando.blur(); fecharMenu();
    var el = e.target.closest('.it'), c = el && el.dataset.c, a = A(); if (e.button > 2) return; if (e.button === 1) { e.preventDefault(); if (c && item(c).p && !lixo()) novaAba(c, true), desenharAbas(); return; }
    if (c) {
      if (e.button === 0 && e.shiftKey) ate(c, e.ctrlKey); else if (e.button === 0 && e.ctrlKey) { if (a.sel[c]) delete a.sel[c]; else a.sel[c] = 1; a.foco = a.ancora = c; pintar(); rodape(); } else if (!a.sel[c]) so(c); else { a.foco = c; if (e.button === 0) gesto = { so: c }; }
      if (e.button === 0) { gesto = Object.assign(gesto || {}, { x: e.clientX, y: e.clientY, item: true }); }
    } else {
      if (!e.ctrlKey && !e.shiftKey) so(''); if (e.button) return; var r = area.getBoundingClientRect(); gesto = { laco: true, x: e.clientX - r.left, y: e.clientY - r.top + area.scrollTop, antes: Object.assign({}, a.sel) }; area.setPointerCapture(e.pointerId);
    }
  });
  area.addEventListener('pointermove', function (e) {
    if (!gesto) return;
    if (gesto.item) { if (Math.hypot(e.clientX - gesto.x, e.clientY - gesto.y) > 6 && !lixo()) { gesto = null; var l = escolhidos().map(function (x) { return x.c; }); if (l.length) { document.body.classList.add('levando'); mandar('arrastar', { itens: l }); } } return; }
    var r = area.getBoundingClientRect(), y = e.clientY - r.top; if (y < 24) area.scrollTop -= 14; if (y > r.height - 24) area.scrollTop += 14; var x1 = Math.max(0, e.clientX - r.left), y1 = Math.max(0, y + area.scrollTop), L = Math.min(x1, gesto.x), T = Math.min(y1, gesto.y), W = Math.abs(x1 - gesto.x), H = Math.abs(y1 - gesto.y);
    if (W < 4 && H < 4 && laco.hidden) return; laco.hidden = false; laco.style.cssText = 'left:' + L + 'px;top:' + T + 'px;width:' + W + 'px;height:' + H + 'px';
    var a = A(); a.sel = Object.assign({}, gesto.antes); for (var li = Math.max(0, Math.floor((T - G.y) / G.h)); li <= Math.floor((T + H - G.y) / G.h); li++) for (var co = 0; co < G.cols; co++) { var i = li * G.cols + co, ix = G.x + co * G.w; if (i < a.ver.length && ix < L + W - 6 && ix + G.w > L + 10) a.sel[a.ver[i].c] = 1; } pintar(); rodape();
  });
  function solta() { if (gesto && gesto.item && gesto.so) so(gesto.so); gesto = null; laco.hidden = true; } area.addEventListener('pointerup', solta); area.addEventListener('pointercancel', solta);
  area.addEventListener('dblclick', function (e) { var el = e.target.closest('.it'); if (el && !e.target.closest('.nome-ed') && !e.ctrlKey && !e.shiftKey) abrir([item(el.dataset.c)]); });
  function abrir(l) {
    l = l.filter(Boolean); if (!l.length) return; if (lixo()) { espiar(); return; } if (l.length === 1 && l[0].p) { ir(l[0].c); return; }
    if (l.length > 12) { perguntar('Abrir ' + l.length + ' itens de uma vez?', '', [['abre', 'Abrir todos', 'forte']]).then(function (r) { if (r) l.forEach(abre1); }); return; } l.forEach(abre1);
  }
  function abre1(x) { if (x.p) { novaAba(x.c, true); desenharAbas(); return; } pedir('abrir', { caminho: x.c }).then(function (r) { if (r.pasta) ir(r.pasta); else if (r.semApp) mandar('abrirCom', { caminho: x.c }); else if (!r.ok) recado('Não consegui abrir. ' + (r.texto || '')); }); }

  // ---------------------------------------------------------------- copiar, mover, apagar
  var ERROS = { acesso: 'O Windows não deixou mexer nisso', uso: 'Tem algo aberto em outro programa. Feche e tente de novo', cheio: 'Não cabe: falta espaço no disco', comprido: 'O nome ou o caminho ficou comprido demais', mesmo: 'O lugar é o mesmo', sumiu: 'Um dos itens não existe mais' };
  function obra(txt) { var e = document.createElement('div'), o = { n: 0 }; e.className = 'obra'; e.innerHTML = '<span></span><i class="bar"><b></b></i><button class="ib mini" aria-label="Parar">' + svg('x', 13) + '</button>'; e.firstChild.textContent = txt; var t = setTimeout(function () { $('#obras').appendChild(e); }, 350); e.lastChild.onclick = function () { mandar('parar', { op: o.n }); e.firstChild.textContent = 'Parando…'; }; o.fim = function () { clearTimeout(t); e.remove(); delete obras[o.n]; }; o.anda = function (tt, f) { e.querySelector('b').style.width = (tt ? f / tt * 100 : 0) + '%'; }; return o; } var obras = {};
  function recado(txt, bt, f) { var e = document.createElement('div'); e.className = 'obra'; e.innerHTML = '<span></span>' + (bt ? '<button class="bt"></button>' : ''); e.firstChild.textContent = txt; if (bt) { e.lastChild.textContent = bt; e.lastChild.onclick = function () { e.remove(); f(); }; } $('#obras').querySelectorAll('.obra:not(:has(.bar))').forEach(function (x) { x.remove(); }); $('#obras').appendChild(e); setTimeout(function () { e.remove(); }, bt ? 7000 : 4000); }
  function longo(tipo, d, txt) { var o = obra(txt), p = pedir(tipo, d); o.n = numero; obras[o.n] = o; return p.then(function (r) { o.fim(); return r; }); }
  function itens(n) { return n === 1 ? '1 item' : n + ' itens'; }
  function fazer(acao, l, destino, mais) {
    if (!l.length) return Promise.resolve(); mais = mais || {};
    if (destino) { var d = destino.toLowerCase().replace(/\\$/, ''); if (l.some(function (c) { c = c.toLowerCase(); return d === c || d.indexOf(c + '\\') === 0; })) { recado('Não dá para pôr uma pasta dentro dela mesma'); return Promise.resolve(); } if (acao === 'mover') { l = l.filter(function (c) { return pai(c).toLowerCase().replace(/\\$/, '') !== d; }); if (!l.length) return Promise.resolve(); } }
    var vez = destino && !mais.conflito ? (acao === 'copiar' && l.every(function (c) { return pai(c).toLowerCase().replace(/\\$/, '') === destino.toLowerCase().replace(/\\$/, ''); }) ? Promise.resolve('ambos') : pedir('conflitos', { itens: l, destino: destino }).then(function (c) {
      if (!c.length) return 'livre'; return perguntar(c.length === 1 ? 'Já existe “' + c[0] + '” nessa pasta' : 'Já existem ' + c.length + ' itens com o mesmo nome', c.length === 1 ? 'Substituir uma pasta junta o que há nas duas.' : c.slice(0, 4).join(', ') + (c.length > 4 ? '…' : ''), [['trocar', 'Substituir'], ['pular', 'Pular'], ['ambos', 'Manter os dois', 'forte']]).then(function (r) { if (r === 'pular') { l = l.filter(function (x) { return c.indexOf(x.split('\\').pop()) < 0; }); return l.length ? 'ambos' : null; } return r; });
    })) : Promise.resolve(mais.conflito || '');
    return vez.then(function (conf) {
      if (conf === null || conf === undefined) return; var frase = { copiar: 'Copiando ', mover: 'Movendo ', lixeira: 'Mandando para a Lixeira: ', apagar: 'Apagando ' }[acao] + itens(l.length);
      return longo('fazer', { acao: acao, itens: l, destino: destino, conflito: conf, daArea: !!mais.daArea, doWindows: !!mais.doWindows }, frase).then(function (r) {
        if (r.ok) { var t = { copiar: r.quantos === 1 ? 'Copiado' : itens(r.quantos) + ' copiados', mover: r.quantos === 1 ? 'Movido' : itens(r.quantos) + ' movidos', lixeira: (l.length === 1 ? 'Foi' : itens(l.length) + ' foram') + ' para a Lixeira', apagar: 'Apagado' }[acao]; if (acao === 'apagar' || conf === 'trocar') recado(t); else recado(t, 'Desfazer', desfazer); if (destino && A().caminho.toLowerCase() === destino.toLowerCase() && r.novos) { A().marcar = r.novos; } }
        else if (r.parou) recado('Parado'); else if (r.erro === 'acesso' && !mais.doWindows) recado(ERROS.acesso, 'Tentar pelo Windows', function () { fazer(acao, l, destino, Object.assign({}, mais, { doWindows: true, conflito: conf || 'livre' })); }); else recado(ERROS[r.erro] || 'Não deu certo. ' + (r.texto || r.erro || ''));
        renovar(); if (acao === 'lixeira') lugaresNovos(); return r;
      });
    });
  }
  function renovar() { abas.forEach(function (a) { if (comum(a) || (lixo(a) && a === A())) carregar(a); }); }
  function apagar(deVez) {
    var l = escolhidos().map(function (x) { return x.c; }); if (!l.length) return; if (lixo()) { perguntar('Apagar de vez ' + itens(l.length) + '?', 'Não dá para desfazer.', [['sim', 'Apagar de vez', 'perigo']]).then(function (r) { if (r) pedir('apagarDaLixeira', { itens: l }).then(function (x) { if (!x.ok) recado('Uma parte não saiu'); renovar(); lugaresNovos(); }); }); return; }
    pedir('temLixeira', { itens: l }).then(function (tem) { if (tem && !deVez) { fazer('lixeira', l, null); return; } perguntar('Apagar de vez ' + itens(l.length) + '?', tem ? 'Não vai para a Lixeira. Não dá para desfazer.' : 'Este lugar não tem Lixeira. Não dá para desfazer.', [['sim', 'Apagar de vez', 'perigo']]).then(function (r) { if (r) fazer('apagar', l, null); }); });
  }
  function desfazer() { pedir('desfazer').then(function (r) { recado(r.nada ? 'Nada para desfazer' : r.ok ? 'Desfeito: ' + r.texto : 'Só consegui desfazer uma parte'); renovar(); lugaresNovos(); }); }
  function copiar(recortar) { var l = escolhidos(); if (!l.length || lixo()) return; recortados = {}; if (recortar) l.forEach(function (x) { recortados[x.c] = 1; }); pintar(); pedir('copiar', { itens: l.map(function (x) { return x.c; }), recortar: !!recortar }); recado((recortar ? 'Recortado: ' : 'Copiado: ') + (l.length === 1 ? aVista(l[0]) : itens(l.length))); }
  function colar(onde) { var d = onde || A().caminho; if (d === 'inicio' || d === 'lixeira') return; pedir('naArea').then(function (r) { if (r.itens.length) { recortados = {}; fazer(r.recortar ? 'mover' : 'copiar', r.itens, d, { daArea: true }); } else if (r.imagem) pedir('imagemDaArea', { caminho: d }).then(function (x) { if (x.ok) A().marcar = x.caminho; renovar(); }); else recado('Não há nada copiado para colar'); }); }
  function criar(pasta) { if (!comum()) return; pedir('criar', { caminho: A().caminho, nome: pasta ? 'Nova pasta' : 'Novo texto.txt', pasta: pasta }).then(function (r) { if (!r.ok) { recado(ERROS[r.erro] || r.texto); return; } A().q = ''; A().achados = null; $('#q').value = ''; var a = A(); a.marcar = r.caminho; carregar(a).then(function () { renomear(); }); }); }
  var editando = null;
  function renomear() {
    var a = A(), l = escolhidos(); if (!l.length || lixo()) return; var x = l[0]; trazer(x.c); var el = pool[x.c]; if (!el) return; var n = el.querySelector('.nome'), i = document.createElement('input'); i.className = 'nome-ed'; i.value = x.n; i.spellcheck = false; i.setAttribute('aria-label', 'Nome novo'); n.hidden = true; n.after(i); editando = i; i.focus(); var p = x.p ? -1 : x.n.lastIndexOf('.'); i.setSelectionRange(0, p > 0 ? p : x.n.length);
    var fim = function (vale) { if (editando !== i) return; editando = null; var v = i.value.trim(); i.remove(); n.hidden = false; area.focus(); if (!vale || !v || v === x.n) return; if (l.length > 1) { emLote(l, v, x); return; } pedir('renomear', { caminho: x.c, nome: v }).then(function (r) { if (!r.ok) { recado(ERROS[r.erro] || r.texto); return; } a.marcar = r.caminho; if (a.achados) procurar(); else carregar(a); }); };
    i.onkeydown = function (e) { e.stopPropagation(); if (e.key === 'Enter') fim(true); if (e.key === 'Escape') fim(false); }; i.onblur = function () { fim(true); };
  }
  // vários de uma vez: "viagem.jpg" vira "viagem (1).jpg", "viagem (2).jpg"…
  function emLote(l, v, x) { var e = !x.p && ext(v) === ext(x.n) && ext(x.n) ? v.slice(0, v.lastIndexOf('.')) : v, i = 0, ruim = 0; (function vai() { if (i >= l.length) { recado(ruim ? ruim + ' não mudaram de nome' : itens(l.length) + ' renomeados'); renovar(); return; } var y = l[i++]; pedir('renomear', { caminho: y.c, nome: e + ' (' + i + ')' + (y.p || !ext(y.n) ? '' : '.' + ext(y.n)) }).then(function (r) { if (!r.ok) ruim++; vai(); }); })(); }

  // ---------------------------------------------------------------- procurar
  var tempoQ = null, numQ = 0;
  function procurar() { var a = A(), q = a.q.trim(); clearTimeout(tempoQ); a.achados = null; a.procurando = false; mandar('procurar', { q: '' }); $('#q-limpa').hidden = !a.q; ordenar(a); area.scrollTop = 0; if (q.length > 1 && comum(a)) { a.procurando = true; tempoQ = setTimeout(function () { a.lista = []; pedir('procurar', { caminho: a.caminho, q: q, ocultos: opc('ocultos', false) }); numQ = numero; delete espera[numQ]; }, 280); } desenhar(); }
  $('#q').addEventListener('input', function () { A().q = this.value; A().sel = {}; procurar(); });
  $('#q').addEventListener('keydown', function (e) { e.stopPropagation(); if (e.key === 'Escape') { if (A().q) { this.value = A().q = ''; procurar(); } else area.focus(); } if (e.key === 'ArrowDown' || e.key === 'Enter') { e.preventDefault(); area.focus(); if (A().ver.length) { so(A().ver[0].c); if (e.key === 'Enter' && A().ver.length === 1) abrir(A().ver); } } });
  $('#q-limpa').onclick = function () { $('#q').value = A().q = ''; procurar(); $('#q').focus(); };

  // ---------------------------------------------------------------- espiar (espaço)
  var veu = $('#veu'), espiando = null;
  function espiar() { var l = escolhidos(), x = l[0]; if (!x) return; espiando = x; var k = tipo(x), u = 'https://arquivo.ilhota.app/ver?m=' + x.m + '&p=' + encodeURIComponent(x.c), e = ext(x.n), h = '', ficha = '<div class="ficha">' + cara(x, 128) + '<b>' + esc(x.n) + '</b><span id="fi">' + (x.p ? 'Contando…' : NOMES[k.t] + ', ' + tam(x.t)) + '</span><span>Mudou em ' + quando(x.m) + '</span></div>';
    if (!x.p) { if (k.t === 'imagem' && !/^(heic|tiff?|raw|psd)$/.test(e)) h = '<img alt="" src="' + esc(u) + '">'; else if (k.t === 'video' && !/^(avi|wmv|flv|ts)$/.test(e)) h = '<video controls autoplay src="' + esc(u) + '"></video>'; else if (k.t === 'audio' && e !== 'wma') h = '<div class="ficha">' + cara(x, 128) + '<b>' + esc(x.n) + '</b><audio controls autoplay src="' + esc(u) + '"></audio></div>'; else if (k.t === 'pdf') h = '<iframe title="PDF" src="' + esc(u) + '"></iframe>'; }
    veu.innerHTML = '<div class="espia" role="dialog" aria-label="Espiar"><header><b>' + esc(x.n) + '</b>' + (lixo() ? '' : '<button class="bt" data-v="abrir">Abrir</button>') + '<button class="ib" data-v="fechar" aria-label="Fechar">' + svg('x', 16) + '</button></header><div class="tela">' + (h || ficha) + '</div></div>'; veu.hidden = false; var t = veu.querySelector('.tela'), m = t.querySelector('img:not(.cara img), video, audio'); if (m) m.onerror = function () { if (espiando === x) t.innerHTML = ficha; };
    if (x.p) longo('tamanho', { itens: [x.c] }, 'Contando').then(function (r) { var f = $('#fi'); if (f && espiando === x) f.textContent = r.q.toLocaleString('pt-BR') + (r.q === 1 ? ' arquivo, ' : ' arquivos, ') + tam(r.t); });
    if (!h && !x.p && (/^(texto|codigo|outro)$/.test(k.t) || e === 'csv')) pedir('texto', { caminho: x.c }).then(function (r) { if (espiando !== x || !r || r.texto === undefined || r.erro) return; var p = document.createElement('pre'); p.textContent = r.texto + (r.cortado ? '\n\n(o arquivo continua)' : ''); t.innerHTML = ''; t.appendChild(p); });
  }
  function pararEspiar() { espiando = null; veu.hidden = true; veu.innerHTML = ''; area.focus(); }
  veu.addEventListener('click', function (e) { if (!espiando) return; var b = e.target.closest('[data-v]'); if (e.target === veu || (b && b.dataset.v === 'fechar')) pararEspiar(); else if (b) { var x = espiando; pararEspiar(); abrir([x]); } });

  var resposta = null;
  function perguntar(t, p, bts) { return new Promise(function (ok) { fecharMenu(); espiando = null; veu.innerHTML = '<div class="cx" role="alertdialog" aria-label="' + esc(t) + '"><h2>' + esc(t) + '</h2>' + (p ? '<p>' + esc(p) + '</p>' : '') + '<div class="bts"><button class="bt" data-r="">Cancelar</button>' + bts.map(function (b) { return '<button class="bt ' + (b[2] || '') + '" data-r="' + b[0] + '">' + b[1] + '</button>'; }).join('') + '</div></div>'; veu.hidden = false; resposta = function (r) { resposta = null; veu.hidden = true; veu.innerHTML = ''; area.focus(); ok(r || null); }; veu.querySelector('.bts').lastChild.focus(); veu.onclick = function (e) { if (!resposta) return; var b = e.target.closest('[data-r]'); if (b) resposta(b.dataset.r); else if (e.target === veu) resposta(''); }; }); }

  // ---------------------------------------------------------------- menu do botão direito
  var menu = $('#menu'), feitos = {};
  function abrirMenu(l, x, y) {
    feitos = {}; menu.innerHTML = l.filter(Boolean).map(function (m, i) { if (m === '-') return '<hr>'; if (m.html) { feitos[i] = m; return m.html; } feitos[i] = m; return '<button class="mi' + (m.perigo ? ' perigo' : '') + '" role="menuitem" data-m="' + i + '"' + (m.nao ? ' disabled' : '') + (m.on !== undefined ? ' aria-checked="' + m.on + '"' : '') + '>' + svg(m.ic, 17) + '<span>' + esc(m.t) + '</span>' + (m.on !== undefined ? '<i class="chave"></i>' : m.k ? '<small>' + m.k + '</small>' : '') + '</button>'; }).join('');
    menu.hidden = false; menu.style.left = Math.max(8, Math.min(innerWidth - menu.offsetWidth - 8, x)) + 'px'; menu.style.top = Math.max(8, Math.min(innerHeight - menu.offsetHeight - 8, y)) + 'px';
  }
  function fecharMenu() { menu.hidden = true; }
  menu.addEventListener('click', function (e) { var b = e.target.closest('[data-m]'); if (!b) return; var m = feitos[b.dataset.m]; if (!m.fica) fecharMenu(); m.f(); });
  document.addEventListener('pointerdown', function (e) { if (!menu.hidden && !e.target.closest('#menu') && !e.target.closest('#opcoes')) fecharMenu(); }, true); window.addEventListener('blur', fecharMenu);
  document.addEventListener('contextmenu', function (e) {
    e.preventDefault(); if (e.target.closest('input, .menu, .veu')) return; var x = e.clientX, y = e.clientY, lg = e.target.closest('.lg, .ini-c, .trilha button');
    if (lg) { var c = lg.dataset.ir, fx = opc('fixadas', []).indexOf(c) >= 0; if (c === 'lixeira') { abrirMenu([{ ic: 'lixeira', t: 'Abrir', f: function () { ir(c); } }, { ic: 'lixo', t: 'Esvaziar a Lixeira', perigo: true, nao: !lugares.lixeira, f: esvaziar }], x, y); return; } abrirMenu([{ ic: 'pasta', t: 'Abrir', f: function () { ir(c); } }, { ic: 'nova', t: 'Abrir em nova aba', f: function () { novaAba(c); desenharTudo(); } }, c !== 'inicio' && fx ? { ic: 'alfinete', t: 'Tirar das fixadas', f: function () { fixar(c); } } : null, c !== 'inicio' ? { ic: 'info', t: 'Propriedades', f: function () { mandar('propriedades', { caminho: c }); } } : null], x, y); return; }
    if (!e.target.closest('.meio') || e.target.closest('.barra, .pe') || inicio()) return; var el = e.target.closest('.it'); if (el && !A().sel[el.dataset.c]) so(el.dataset.c); menuItens(el, x, y);
  });
  function fixar(c) { var l = opc('fixadas', []).slice(), i = l.indexOf(c); if (i >= 0) l.splice(i, 1); else l.push(c); guardar('fixadas', l); desenharLado(); if (inicio()) desenhar(); }
  function esvaziar() { perguntar('Esvaziar a Lixeira?', 'Tudo o que está nela é apagado de vez.', [['sim', 'Esvaziar', 'perigo']]).then(function (r) { if (r) pedir('esvaziar').then(function () { lugaresNovos(); renovar(); recado('Lixeira vazia'); }); }); }
  function restaurar() { var l = escolhidos().map(function (x) { return x.c; }); pedir('restaurar', { itens: l }).then(function (r) { recado(r.ok ? 'De volta ao lugar de antes' : 'Uma parte não voltou'); renovar(); lugaresNovos(); }); }
  function menuItens(el, x, y) {
    var s = escolhidos(), u = s.length === 1 ? s[0] : null, a = A();
    if (lixo()) { abrirMenu(el ? [{ ic: 'voltar', t: 'Restaurar', f: restaurar }, { ic: 'olhar', t: 'Espiar', k: 'Espaço', nao: !u, f: espiar }, '-', { ic: 'lixo', t: 'Apagar de vez', k: 'Del', perigo: true, f: apagar }] : [{ ic: 'lixo', t: 'Esvaziar a Lixeira', perigo: true, nao: !a.itens.length, f: esvaziar }], x, y); return; }
    if (!el) { abrirMenu([{ ic: 'pasta', t: 'Nova pasta', k: 'Ctrl+Shift+N', f: function () { criar(true); } }, { ic: 'texto', t: 'Novo texto', f: function () { criar(false); } }, '-', { ic: 'colar', t: 'Colar', k: 'Ctrl+V', f: function () { colar(); } }, { ic: 'desfazer', t: 'Desfazer', k: 'Ctrl+Z', f: desfazer }, { ic: 'refaz', t: 'Atualizar', k: 'F5', f: renovar }, '-', { ic: 'alfinete', t: opc('fixadas', []).indexOf(a.caminho) >= 0 ? 'Tirar das fixadas' : 'Fixar esta pasta', f: function () { fixar(a.caminho); } }, { ic: 'terminal', t: 'Abrir o terminal aqui', f: function () { mandar('terminal', { caminho: a.caminho }); } }, { ic: 'info', t: 'Propriedades', f: function () { mandar('propriedades', { caminho: a.caminho }); } }], x, y); return; }
    var zip = u && ext(u.n) === 'zip' && !u.p, cams = s.map(function (q) { return q.c; });
    abrirMenu([{ ic: u && u.p ? 'pasta' : 'abrirem', t: 'Abrir', k: 'Enter', f: function () { abrir(s); } }, u && u.p ? { ic: 'nova', t: 'Abrir em nova aba', f: function () { novaAba(u.c); desenharTudo(); } } : u ? { ic: 'app', t: 'Abrir com…', f: function () { mandar('abrirCom', { caminho: u.c }); } } : null, { ic: 'olhar', t: 'Espiar', k: 'Espaço', nao: !u, f: espiar }, a.achados && u ? { ic: 'local', t: 'Abrir o local', f: function () { ir(pai(u.c), false, null, u.c); } } : null, '-',
      { ic: 'cortar', t: 'Recortar', k: 'Ctrl+X', f: function () { copiar(true); } }, { ic: 'copiar', t: 'Copiar', k: 'Ctrl+C', f: function () { copiar(); } }, u && u.p ? { ic: 'colar', t: 'Colar dentro', f: function () { colar(u.c); } } : null, { ic: 'link', t: 'Copiar o caminho', k: 'Ctrl+Shift+C', f: caminhos }, '-',
      { ic: 'renomear', t: 'Renomear', k: 'F2', f: renomear }, zip ? { ic: 'zipar', t: 'Extrair aqui', f: function () { longo('extrair', { caminho: u.c }, 'Extraindo').then(feitoZip); } } : { ic: 'zipar', t: 'Compactar em ZIP', f: function () { longo('zipar', { itens: cams }, 'Compactando').then(feitoZip); } }, u && u.p ? { ic: 'alfinete', t: opc('fixadas', []).indexOf(u.c) >= 0 ? 'Tirar das fixadas' : 'Fixar', f: function () { fixar(u.c); } } : null, '-',
      { ic: 'lixo', t: 'Mandar para a Lixeira', k: 'Del', perigo: true, f: function () { apagar(); } }, { ic: 'info', t: 'Propriedades', k: 'Alt+Enter', nao: !u, f: function () { mandar('propriedades', { caminho: u.c }); } }, { ic: 'tres', t: 'Mais opções do Windows', f: function () { pedir('menu', { itens: cams }).then(function (r) { if (r.renomear) renomear(); }); } }], x, y);
  }
  function feitoZip(r) { if (!r.ok) { recado(r.parou ? 'Parado' : ERROS[r.erro] || r.texto || 'Não deu certo'); return; } A().marcar = r.caminho; renovar(); recado('Pronto', 'Desfazer', desfazer); }
  function caminhos() { mandar('copiarTexto', { texto: escolhidos().map(function (x) { return x.c; }).join('\r\n') }); recado('Caminho copiado'); }

  // ---------------------------------------------------------------- arrastar e soltar
  var alvoEl = null;
  function alvoDe(e) { var i = e.target.closest && e.target.closest('.it'), l = e.target.closest && e.target.closest('.lg, .trilha button, .ini-c'), ab = e.target.closest && e.target.closest('.aba'); if (i && item(i.dataset.c) && item(i.dataset.c).p && !lixo() && !A().sel[i.dataset.c]) return [i, i.dataset.c]; if (l && l.dataset.ir !== 'inicio') return [l, l.dataset.ir]; if (ab) { var c = abas[+ab.dataset.aba].caminho; return c !== 'inicio' ? [ab, c] : null; } return e.target.closest && e.target.closest('.meio') && !inicio() ? [$('.meio'), A().caminho] : null; }
  function marcaAlvo(el) { if (el === alvoEl) return; if (alvoEl) alvoEl.classList.remove('alvo'); alvoEl = el; if (el) el.classList.add('alvo'); }
  document.addEventListener('dragover', function (e) { if ([].indexOf.call(e.dataTransfer.types, 'Files') < 0) return; e.preventDefault(); var a = alvoDe(e); marcaAlvo(a && a[0]); e.dataTransfer.dropEffect = !a ? 'none' : e.ctrlKey ? 'copy' : 'move'; if (e.dataTransfer.effectAllowed === 'copy' && a) e.dataTransfer.dropEffect = 'copy'; });
  document.addEventListener('dragleave', function (e) { if (!e.relatedTarget) marcaAlvo(null); });
  document.addEventListener('drop', function (e) { e.preventDefault(); var a = alvoDe(e); marcaAlvo(null); if (!a || !web) return; web.postMessageWithAdditionalObjects(JSON.stringify({ tipo: 'soltos', destino: a[1], modo: e.ctrlKey ? 'copiar' : e.shiftKey ? 'mover' : '' }), e.dataTransfer.files); });

  // ---------------------------------------------------------------- teclado e botões
  var letras = '', letrasEm = 0;
  document.addEventListener('keydown', function (e) {
    var k = e.key, c = e.ctrlKey, s = e.shiftKey, l = k.toLowerCase(); if (resposta) { if (k === 'Escape') resposta(''); return; }
    if (!menu.hidden) { if (k === 'Escape') fecharMenu(); else if (k === 'ArrowDown' || k === 'ArrowUp') { var m = [].slice.call(menu.querySelectorAll('.mi:not(:disabled)')), i = m.indexOf(document.activeElement); (m[(i + (k === 'ArrowDown' ? 1 : -1) + m.length) % m.length] || m[0]).focus(); } else if (k !== 'Enter' && k !== ' ') return; else return; e.preventDefault(); return; }
    if (espiando) { if (k === 'Escape' || k === ' ') { e.preventDefault(); pararEspiar(); } else if (/^Arrow/.test(k)) { e.preventDefault(); andar(k, false); espiar(); } return; }
    if (e.target.tagName === 'INPUT') return; var f = true;
    if (c && l === 't' && s) { if (fechadas.length) { novaAba(fechadas.pop()); desenharTudo(); } } else if (c && l === 't') { novaAba('inicio'); desenharTudo(); } else if (c && l === 'w') fecharAba(at); else if (c && l === 'n' && s) criar(true); else if (c && l === 'n') mandar('janela', { acao: 'nova', caminho: comum() ? A().caminho : null });
    else if (c && k === 'Tab') trocarAba((at + (s ? -1 : 1) + abas.length) % abas.length); else if (c && /^[1-9]$/.test(k)) trocarAba(k === '9' ? abas.length - 1 : +k - 1);
    else if (c && l === 'l' || e.altKey && l === 'd' || k === 'F4') editarTrilha(); else if (c && l === 'f' || k === 'F3') $('#q').focus(); else if (c && l === 'c' && s) caminhos(); else if (c && l === 'c') copiar(); else if (c && l === 'x') copiar(true); else if (c && l === 'v') colar(); else if (c && l === 'z') desfazer();
    else if (c && l === 'a') { A().sel = {}; A().ver.forEach(function (x) { A().sel[x.c] = 1; }); pintar(); rodape(); } else if (c && l === 'h') { guardar('ocultos', !opc('ocultos', false)); renovar(); }
    else if (e.altKey && k === 'ArrowLeft' || k === 'BrowserBack' || k === 'Backspace') seta(-1); else if (e.altKey && k === 'ArrowRight' || k === 'BrowserForward') seta(1); else if (e.altKey && k === 'ArrowUp') subir(); else if (e.altKey && k === 'Enter') { var u = escolhidos()[0]; mandar('propriedades', { caminho: u ? u.c : A().caminho }); }
    else if (k === 'F5' || c && l === 'r') { renovar(); lugaresNovos(); } else if (k === 'F2') renomear(); else if (k === 'Delete') apagar(s);
    else if (e.target !== document.body && !area.contains(e.target) && /^(Enter| )$/.test(k)) return;
    else if (k === 'Enter') abrir(escolhidos()); else if (k === ' ' && !letrasVale()) espiar(); else if (k === 'Escape') { if (A().q) { $('#q').value = A().q = ''; procurar(); } else { recortados = {}; so(''); } }
    else if (/^(Arrow|Home|End|Page)/.test(k)) { if (inicio()) return; area.focus(); andar(k, s); } else if (k.length === 1 && !c && !e.altKey) digitar(k); else f = false; if (f) e.preventDefault();
  });
  function letrasVale() { return letras && Date.now() - letrasEm < 800; }
  function digitar(k) { var t = Date.now(); letras = t - letrasEm < 800 ? letras + norm(k) : norm(k); letrasEm = t; var a = A(), n = a.ver.length; if (!n) return; var de = a.pos[a.foco] === undefined ? 0 : a.pos[a.foco] + (letras.length === 1 ? 1 : 0); for (var i = 0; i < n; i++) { var x = a.ver[(de + i) % n]; if (norm(x.n).indexOf(letras) === 0) { so(x.c); trazer(x.c); return; } } }
  function andar(k, s) { var a = A(), n = a.ver.length; if (!n) return; var i = a.pos[a.foco], pag = Math.max(1, Math.floor(area.clientHeight / G.h)) * G.cols, j = i === undefined ? 0 : i + ({ ArrowRight: 1, ArrowLeft: -1, ArrowDown: G.cols, ArrowUp: -G.cols, PageDown: pag, PageUp: -pag }[k] || 0); if (k === 'Home') j = 0; if (k === 'End') j = n - 1; if (k === 'ArrowUp' && j < 0) j = i; if (k === 'ArrowDown' && j >= n) j = Math.floor(i / G.cols) < Math.floor((n - 1) / G.cols) ? n - 1 : i; j = Math.max(0, Math.min(n - 1, j)); var c = a.ver[j].c; if (s) ate(c); else so(c); trazer(c); }
  document.addEventListener('mouseup', function (e) { if (e.button === 3) { e.preventDefault(); seta(-1); } if (e.button === 4) { e.preventDefault(); seta(1); } });
  document.addEventListener('mousedown', function (e) { if (e.button === 1 || e.button > 2) e.preventDefault(); });
  document.addEventListener('auxclick', function (e) { if (e.button !== 1) return; var ab = e.target.closest('.aba'), l = e.target.closest('.lg, .ini-c'); if (ab) fecharAba(+ab.dataset.aba); else if (l) { novaAba(l.dataset.ir, true); desenharAbas(); } });
  document.addEventListener('click', function (e) {
    var x = e.target.closest('[data-x]'), ab = e.target.closest('.aba'), g = e.target.closest('[data-ir]'), j = e.target.closest('[data-jan]'), o = e.target.closest('[data-ordem]'), f = e.target.closest('[data-f]');
    if (x) fecharAba(+x.dataset.x); else if (ab) trocarAba(+ab.dataset.aba); else if (j) mandar('janela', { acao: j.dataset.jan }); else if (g) { if (e.ctrlKey) { novaAba(g.dataset.ir, true); desenharAbas(); } else if (g.dataset.ir !== A().caminho) { ir(g.dataset.ir); area.focus(); } }
    else if (e.target.closest('.trilha')) { if (!e.target.closest('input')) editarTrilha(); } else if (o) { var k = o.dataset.ordem, igual = pv('ordem', 'nome') === k; cfg.ordemLixo = lixo(); mudarVer({ ordem: k, desc: igual ? !pv('desc', false) : k === 'data' || k === 'tam' }); abas.forEach(ordenar); desenhar(); }
    else if (f) ({ copiar: copiar, cortar: function () { copiar(true); }, renomear: renomear, apagar: function () { apagar(); }, restaurar: restaurar, esvaziar: esvaziar })[f.dataset.f]();
  });
  $('#volta').onclick = function () { seta(-1); }; $('#vai').onclick = function () { seta(1); }; $('#sobe').onclick = subir; $('#aba-nova').onclick = function () { novaAba('inicio'); desenharTudo(); };
  $('#modo').onclick = function () { mudarVer({ vista: pv('vista', 'lista') === 'lista' ? 'grade' : 'lista' }); desenhar(); };
  $('#borda-topo').addEventListener('pointerdown', function (e) { if (!e.button) mandar('janela', { acao: 'topo' }); });
  $('#opcoes').onclick = function () {
    if (!menu.hidden) { fecharMenu(); return; } var r = this.getBoundingClientRect(), O = [['nome', 'Nome'], ['data', 'Data'], ['tipo', 'Tipo'], ['tam', 'Tamanho']];
    var lig = function (k, t, ic, p) { return { ic: ic, t: t, on: opc(k, p), fica: true, f: function () { guardar(k, !opc(k, p)); fecharMenu(); $('#opcoes').onclick(); if (k === 'ocultos') renovar(); else desenhar(); } }; };
    abrirMenu([{ html: '<div class="linha">' + svg('fotos', 17) + '<b>Tamanho</b><input type="range" id="tamanho" min="56" max="200" step="4" aria-label="Tamanho" value="' + pv('tam', 92) + '"></div>' }, '-'].concat(O.map(function (o) { return { ic: pv('ordem', 'nome') === o[0] ? 'check' : 'ordem', t: 'Ordenar por ' + o[1].toLowerCase(), f: function () { mudarVer({ ordem: o[0], desc: o[0] === 'data' || o[0] === 'tam' }); abas.forEach(ordenar); desenhar(); } }; }), ['-', { ic: 'copiar', t: 'Usar assim em todas as pastas', f: verEmTodas }, '-', lig('ext', 'Mostrar .jpg, .pdf…', 'texto', true), lig('ocultos', 'Mostrar ocultos', 'olhar', false), '-', { ic: 'engrenagem', t: 'Ajustes da Ilhota', f: function () { mandar('ajustes'); } }]), r.right - 250, r.bottom + 6);
    $('#tamanho').oninput = function () { mudarVer({ tam: +this.value, vista: 'grade' }, true); desenhar(); }; $('#tamanho').onchange = function () { mudarVer({ tam: +this.value }); };
  };

  // ---------------------------------------------------------------- o que o programa manda
  function visual(c) { document.documentElement.classList.toggle('clara', c.visual === 'clara'); var cor = /^#[0-9a-f]{6}$/i.test(c.cor || '') ? c.cor : '#ffffff', r = parseInt(cor.slice(1), 16), luz = ((r >> 16) * 299 + (r >> 8 & 255) * 587 + (r & 255) * 114) / 1000; if (c.visual === 'clara' && luz > 185) { cor = '#1f4fe0'; luz = 90; } document.documentElement.style.setProperty('--cor', cor); document.documentElement.style.setProperty('--cor-txt', luz > 150 ? '#000' : '#fff'); }
  window.exp = {
    comecar: function (c, i) { cfg = c.explorador && typeof c.explorador === 'object' ? c.explorador : {}; visual(c); document.body.classList.toggle('max', !!i.max); prontas = true; novaAba(i.caminho || 'inicio'); if (i.marcar && i.marcar.length) A().marcar = i.marcar; lugaresNovos(); area.focus(); this.maximizada(i.max); },
    config: function (c) { visual(c); var n = c.explorador; if (n && JSON.stringify(n) !== JSON.stringify(cfg)) { cfg = n; if (abas.length) { abas.forEach(ordenar); desenharLado(); desenhar(); } } },
    resposta: function (n, d) { var f = espera[n]; delete espera[n]; if (f) f(d); },
    andou: function (n, t, f) { if (obras[n]) obras[n].anda(t, f); },
    achou: function (n, l, fim) { var a = A(); if (n !== numQ || !a.q) return; a.lista = (a.lista || []).concat(l.map(function (x) { return { n: x[0], p: x[1], t: x[2], m: x[3], o: x[4], c: x[5] }; })); a.achados = a.lista; if (fim) a.procurando = false; ordenar(a); desenhar(); },
    mudou: function (l) { abas.forEach(function (a) { if (l.indexOf(a.caminho) >= 0 && !(editando && a === A()) && !a.achados) carregar(a); }); },
    abrirAba: function (p, l) { l = l && l.length ? l : null; if (abas.length === 1 && inicio()) ir(p, false, null, l); else { var i = abas.findIndex(function (a) { return a.caminho.toLowerCase() === p.toLowerCase(); }); if (i >= 0) { trocarAba(i); if (l) { A().marcar = l; carregar(A()); } } else { at = abas.length - 1; novaAba(p); if (l) A().marcar = l; desenharTudo(); } } },
    maximizada: function (m) { document.body.classList.toggle('max', m); $('[data-jan=maximizar]').innerHTML = svg(m ? 'restaura' : 'maxim', 15); },
    arrastou: function () { document.body.classList.remove('levando'); gesto = null; marcaAlvo(null); },
    soltos: function (l, d, modo) { if (!l.length || !d || d === 'inicio') return; if (d === 'lixeira') { fazer('lixeira', l, null); return; } fazer(modo || (raiz(l[0]) === raiz(d) ? 'mover' : 'copiar'), l, d); }
  };
  [['#aba-nova', 'nova', 15], ['#volta', 'esquerda', 17], ['#vai', 'direita', 17], ['#sobe', 'acima', 17], ['#ic-busca', 'busca', 16], ['#q-limpa', 'x', 12], ['#opcoes', 'controles', 18], ['[data-jan=minimizar]', 'minim', 15], ['[data-jan=maximizar]', 'maxim', 15], ['[data-jan=fechar]', 'x', 14]].forEach(function (x) { $(x[0]).innerHTML = svg(x[1], x[2]); });
})();
