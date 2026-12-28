// Ilhota — interface. Conversa com o programa (C#) por mensagens:
//   página → programa: forma, reserva, painel, salvar, energia, atualizar
//   programa → página: ilhota.iniciar(config, info), ilhota.foraDeFoco(), ilhota.atualizacao(estado)
(function () {
  'use strict';

  var dentroDoApp = !!(window.chrome && window.chrome.webview);
  var ultimaForma = '';
  function enviar(o) {
    if (!dentroDoApp) return;
    // voando (arrastando a ilha): a área visível fica a tela toda até soltar; ninguém pode encolher no meio do voo
    if (o.tipo === 'forma' && !o.voo && typeof voo !== 'undefined' && voo && voo.moveu) return;
    // 0.15.2: no formato Integrada a primeira parte (a ilha) sempre inclui as curvas dos lados — também durante as
    // animações de abrir/fechar (antes elas só apareciam no fim, quando a ilha acabava de crescer)
    if (o.tipo === 'forma' && !o.voo && o.partes && o.partes[0] && typeof formato === 'function' && formato() === 'integrada') {
      var kk = window.devicePixelRatio || 1, fil = Math.ceil((parseFloat(ilha.style.getPropertyValue('--fil')) || 12) * kk) + 2;
      o.partes[0] = { x: o.partes[0].x - fil, y: o.partes[0].y, w: o.partes[0].w + 2 * fil, h: o.partes[0].h, r: 0 };
    }
    if (o.tipo === 'forma' && !o.voo && typeof caixaBarraAberta === 'function') {
      var cxb = caixaBarraAberta();
      if (cxb) {
        posicionarCaixaBarra();
        // preserva as partes extras (menu, pergunta fixa, faixa reservada) de medirEnviar
        o.partes = formaCaixaBarra(cxb).concat(o.partes.slice(1));
      }
    }
    if (o.tipo === 'forma') { ultimaForma = JSON.stringify(o); mandarForma(o); return; }
    window.chrome.webview.postMessage(JSON.stringify(o));
  }
  // a dock é uma parte a mais de toda forma, não importa quem mandou
  var formaDaIlha = null;
  function mandarForma(o) {
    if (!o.voo) formaDaIlha = o;
    window.chrome.webview.postMessage(JSON.stringify(o.voo || typeof dockPartes !== 'function' || !dockEl ? o : { tipo: 'forma', partes: o.partes.concat(dockPartes(), trocaPartes(), window.trocasPartes ? window.trocasPartes() : []) }));
  }
  function reenviarForma() { if (dentroDoApp && formaDaIlha && !(voo && voo.moveu)) mandarForma(formaDaIlha); }

  var $ = function (s) { return document.querySelector(s); };
  var ilha = $('#ilha'), painel = $('#painel'), conteudo = $('#conteudo');
  var config = { cor: '#FFFFFF', aba: 'inicio' };
  var info = { versao: '' };
  var estadoAtualizacao = { estado: '' };

  window.ICONES.chip = { b: '<path d="M156,88H100a12,12,0,0,0-12,12v56a12,12,0,0,0,12,12h56a12,12,0,0,0,12-12V100A12,12,0,0,0,156,88Zm-12,56H112V112h32Zm88-4H220V116h12a12,12,0,0,0,0-24H220V56a20,20,0,0,0-20-20H164V24a12,12,0,0,0-24,0V36H116V24a12,12,0,0,0-24,0V36H56A20,20,0,0,0,36,56V92H24a12,12,0,0,0,0,24H36v24H24a12,12,0,0,0,0,24H36v36a20,20,0,0,0,20,20H92v12a12,12,0,0,0,24,0V220h24v12a12,12,0,0,0,24,0V220h36a20,20,0,0,0,20-20V164h12a12,12,0,0,0,0-24Zm-36,56H60V60H196Z"/>', f: '<path d="M104,104h48v48H104Zm136,48a8,8,0,0,1-8,8H216v40a16,16,0,0,1-16,16H160v16a8,8,0,0,1-16,0V216H112v16a8,8,0,0,1-16,0V216H56a16,16,0,0,1-16-16V160H24a8,8,0,0,1,0-16H40V112H24a8,8,0,0,1,0-16H40V56A16,16,0,0,1,56,40H96V24a8,8,0,0,1,16,0V40h32V24a8,8,0,0,1,16,0V40h40a16,16,0,0,1,16,16V96h16a8,8,0,0,1,0,16H216v32h16A8,8,0,0,1,240,152ZM168,96a8,8,0,0,0-8-8H96a8,8,0,0,0-8,8v64a8,8,0,0,0,8,8h64a8,8,0,0,0,8-8Z"/>' };
  window.ICONES.dock = { b: '<path d="M208,140H48a28,28,0,0,0-28,28v24a28,28,0,0,0,28,28H208a28,28,0,0,0,28-28V168A28,28,0,0,0,208,140Zm4,52a4,4,0,0,1-4,4H48a4,4,0,0,1-4-4V168a4,4,0,0,1,4-4H208a4,4,0,0,1,4,4Z"/><path d="M36,36H220a12,12,0,0,1,12,12v52a12,12,0,0,1-24,0V60H48v40a12,12,0,0,1-24,0V48A12,12,0,0,1,36,36Z"/>', f: '<path d="M208,140H48a28,28,0,0,0-28,28v24a28,28,0,0,0,28,28H208a28,28,0,0,0,28-28V168A28,28,0,0,0,208,140Z"/><path d="M36,36H220a12,12,0,0,1,12,12v52a12,12,0,0,1-24,0V60H48v40a12,12,0,0,1-24,0V48A12,12,0,0,1,36,36Z"/>' }; // nosso, no mesmo traço
  // ---------- ícones (Phosphor: grosso por padrão, preenchido quando está ligado ou selecionado)
  function svg(n, t, cheio) {
    var i = window.ICONES && window.ICONES[n]; if (!i) return '';
    t = t || 18;
    return '<svg width="' + t + '" height="' + t + '" viewBox="0 0 256 256" fill="currentColor" aria-hidden="true">' + (cheio ? i.f : i.b) + '</svg>';
  }
  function esc(t) { return String(t).replace(/[&<>"']/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]; }); }

  document.querySelectorAll('[data-icone]').forEach(function (e) { e.innerHTML = svg(e.dataset.icone, +e.dataset.tamanho || 18, e.hasAttribute('data-cheio')); });

  var ABAS = [
    ['inicio', 'casa', 'Início'], ['controles', 'controles', 'Controles'], ['pc', 'chip', 'PC'], ['jogos', 'jogos', 'Jogos'],
    ['musica', 'musica', 'Música'], ['whatsapp', 'msg', 'Conversas'], ['prateleira', 'prateleira', 'Prateleira'], ['claude', 'claude', 'Assistente'],
    ['personalizar', 'engrenagem', 'Ajustes'], ['energia', 'power', 'Energia']
  ];
  var CHEGA = { claude: 'parte 2' };
  // Ajustes > Abas: o que aparece (Início e Ajustes sempre aparecem)
  var SUBS = {
    musica: [['spotify', 'spotify', 'Spotify'], ['ytmusic', 'yt', 'YouTube Music']],
    whatsapp: [['whatsapp', 'zap', 'WhatsApp'], ['discord', 'discord', 'Discord'], ['teams', 'teams', 'Teams'], ['slack', 'slack', 'Slack']]
  };
  // Cada subaba de Música, Conversas e Prateleira tem uma peça independente, com o mesmo modelo e zonas.
  var ATALHOS_SUB = Object.keys(SUBS).reduce(function (l, aba) {
    return l.concat(SUBS[aba].map(function (x) {
      return { id: 'atalho-' + x[0], aba: aba, fonte: x[0], icone: x[1], nome: x[2] };
    }));
  }, []).concat([
    { id: 'atalho-copiados', aba: 'prateleira', fonte: 'copiados', icone: 'copiados', nome: 'Copiados' },
    { id: 'atalho-arquivos', aba: 'prateleira', fonte: 'arquivos', icone: 'arquivos', nome: 'Arquivos' }
  ]);
  function atalhoSub(id) { return ATALHOS_SUB.find(function (x) { return x.id === id; }); }
  var FIXAS = ['inicio', 'personalizar'];
  function subLigada(id) { return (config.subOff || []).indexOf(id) < 0; }
  function abaLigada(id) {
    if (FIXAS.indexOf(id) >= 0) return true;
    if (id === 'jogos' && !jgTem) return false; // sem o app de jogos instalado, nada de jogos aparece
    if ((config.abasOff || []).indexOf(id) >= 0) return false;
    var sb = SUBS[id];
    return !sb || sb.some(function (x) { return subLigada(x[0]); });
  }
  function atalhoDisponivel(a) { return !!a && abaLigada(a.aba) && subLigada(a.fonte); }
  function abrirAtalhoSub(id) {
    var a = atalhoSub(id);
    if (!atalhoDisponivel(a)) return false;
    if (a.aba === 'musica') config.fonteMusica = a.fonte;
    else if (a.aba === 'whatsapp') config.fonteConversa = a.fonte;
    else if (a.aba === 'prateleira') config.pratSub = a.fonte;
    abrir(a.aba);
    return true;
  }
  function criarAtalhosSub() {
    var p = $('#pilula');
    ATALHOS_SUB.forEach(function (a) {
      if (p.querySelector('[data-peca="' + a.id + '"]')) return;
      var b = document.createElement('button');
      b.className = 'pilula-sino atalho-sub peca-off';
      b.type = 'button'; b.dataset.peca = a.id; b.dataset.atalhoSub = a.id;
      b.dataset.dica = a.nome; b.setAttribute('aria-label', 'Abrir ' + a.nome);
      b.innerHTML = '<span>' + svg(a.icone, 17, true) + '</span>' +
        (a.aba === 'whatsapp' ? '<b class="atalho-num" hidden></b>' : '');
      p.appendChild(b);
    });
  }
  criarAtalhosSub();

  // a fonte escolhida desligada: vai para a primeira ligada
  function fonteLigada(aba, atual) {
    var sb = SUBS[aba]; if (subLigada(atual)) return atual;
    for (var i = 0; i < sb.length; i++) if (subLigada(sb[i][0])) return sb[i][0];
    return atual;
  }

  // ---------- cor de destaque
  var CORES = [['Branco', '#FFFFFF'], ['Roxo', '#9B7BFF'], ['Azul', '#4FA3FF'], ['Verde', '#3DDC84'], ['Âmbar', '#F5B13D'], ['Laranja', '#FF7A3D'], ['Rosa', '#FF6FA8']];
  // ---------- 0.19: visual da Ilhota inteira. 'musica' (padrão: cores da capa; sem música fica preta), 'vidro', 'clara' ou 'preta'
  var VISUAIS = [['musica', 'Cor da música'], ['vidro', 'Vidro'], ['clara', 'Clara'], ['preta', 'Preta'], ['ilha', 'Ilha viva']];
  function visual() { return VISUAIS.some(function (v) { return v[0] === config.visual; }) ? config.visual : 'musica'; }
  function corDestaque() { var v = visual(); return (v === 'clara' || v === 'ilha') && corClara(config.cor || '#FFFFFF') ? (v === 'clara' ? '#1F4FE0' : '#FFE3AE') : config.cor; } // branco no branco some
  function gradMusica() { return visual() === 'musica' ? config.midiaGrad || 'todo' : 'nao'; } // 0.20.1: a cor da capa é só do Cor da música
  function aplicarVisual() {
    // 0.20.1: até a 0.20.0 a transparência de um visual vazava para o outro; o que estava valendo era do Cor da música
    if (configCarregada && !config.fundoVisual) { guardarFundo('musica'); if (visual() !== 'musica') usarFundo(visual()); salvar(); }
    // 0.19.1: "Ao lado da capa" era o jeito antigo; no Cor da música a ilha passa a acompanhar o painel (uma vez; dá para voltar em Cores)
    if (configCarregada && !config.gradMigrou && visual() === 'musica') { config.gradMigrou = true; if (config.midiaGrad === 'lado') delete config.midiaGrad; salvar(); }
    var h = document.documentElement, v = visual();
    VISUAIS.forEach(function (x) { h.classList.toggle('v-' + x[0], x[0] === v); });
    if (v !== 'vidro') h.classList.remove('vidro-ok');
    pintarVisualMusica();
    aplicarCor(config.cor);
    if (v === 'ilha' && configCarregada) pedirTempo();
    pintarCena();
  }
  // 0.20.1: cada visual lembra a sua transparência e o seu blur da ilha parada. A primeira vez combina com o painel:
  // sólida em todos, menos no Vidro.
  function guardarFundo(v) { var g = config.fundoVisual = config.fundoVisual || {}, ms = modelos(); g[v] = {}; ['compacta', 'completa'].forEach(function (n) { g[v][n] = { fundo: ms[n].fundo, blur: ms[n].blur }; }); }
  function usarFundo(v) {
    var g = (config.fundoVisual || {})[v] || {}, ms = modelos();
    ['compacta', 'completa'].forEach(function (n) { var x = g[n] || (v === 'vidro' ? { fundo: 62, blur: 60 } : { fundo: 100, blur: 0 }); ms[n].fundo = x.fundo; ms[n].blur = x.blur; delete ms[n].vidroAuto; });
  }
  function escolherVisual(v) {
    var antes = visual(); if (v === antes) return;
    guardarFundo(antes); config.visual = v; usarFundo(v);
    salvar(); aplicarVisual(); aplicarModo();
  }
  // ---------- 0.20: Ilha viva. O fundo do painel é uma ilha de verdade, que muda com a hora e o tempo da cidade.
  // O desenho fica em camadas; só nuvens, ondas, chuva e raio mexem (transform/opacity) e só com o Início à vista.
  // paleta: céu de cima, céu de baixo, mar de cima, mar de baixo, onda, morro, areia, mato, mato claro, folha, tronco, nuvem, céu da pílula
  var CENAS = {
    manha: ['#f59a7d', '#ffe2a8', '#d98a86', '#4d5f8a', '#46557f', '#c9808a', '#f2c08a', '#5a9a63', '#86bd74', '#3f8453', '#80503a', '#ffe9dc', '#b85a47'],
    sol: ['#2f9be0', '#bfe9f5', '#14a7b8', '#0a6b8c', '#0a5f7f', '#63b7c9', '#f7d48d', '#3fa35a', '#74c96a', '#2a8a4c', '#8a5530', '#ffffff', '#1b74b1'],
    tarde: ['#d9604f', '#ffc98a', '#b86a72', '#3f4a78', '#3a446e', '#a8637c', '#e6ad7a', '#4f8a5a', '#78ad6b', '#38774a', '#74452f', '#ffd9c4', '#a94a3e'],
    nublado: ['#6f93a8', '#d3dcda', '#3f7f8e', '#1c4a5b', '#17404f', '#7f9fa9', '#dcbf8c', '#4a8a5c', '#6aa874', '#357a4f', '#75503a', '#eef2f3', '#4d7085'],
    garoa: ['#3f7f9c', '#f4c48d', '#1f7d8c', '#0a3a4d', '#0c4255', '#5f93a0', '#e8b873', '#3f8f5b', '#63b06f', '#2c7a4b', '#7a4a2c', '#e9f1f2', '#3b7891'],
    temporal: ['#2a3340', '#66727c', '#33505c', '#14252f', '#122029', '#3b4852', '#a08a68', '#2f5f48', '#437a58', '#234f3b', '#543a28', '#4b5661', '#333e4b'],
    noite: ['#0d1636', '#33447d', '#1b3566', '#0a1430', '#0b1838', '#22305f', '#8d8aa0', '#27566a', '#357080', '#1d4759', '#4a3a4c', '#4a5a92', '#131e47'],
    noiteFeia: ['#0b1120', '#2a3350', '#182a42', '#080f1c', '#0a1422', '#1c2740', '#6f6d80', '#1f4654', '#2b5a66', '#183b48', '#3a2f3c', '#2f3a58', '#151d33']
  };
  // 0.21: nada troca de uma vez. A cor segue o relógio (mistura entre duas paletas, minuto a minuto), o sol e a lua
  // atravessam o céu, e o clima entra e sai devagar (transições no CSS). A ilha fechada usa o mesmo estado.
  var cenaTeste = '', cenaFeita = false, cenaCeuAntes = '', diaTimer = null, diaMin = 0;
  function misturarCor(a, b, t) { var o = '#'; for (var i = 1; i < 7; i += 2) { var x = parseInt(a.substr(i, 2), 16), y = parseInt(b.substr(i, 2), 16); o += ('0' + Math.round(x + (y - x) * t).toString(16)).slice(-2); } return o; }
  function misturarPaleta(a, b, t) { return CENAS[a].map(function (c, i) { return misturarCor(c, CENAS[b][i], t); }); }
  // min = minuto do dia; t = tempo da cidade (sem internet, vai só pela hora)
  function cenaEstado(min, t) {
    var c = t ? t.c : 1, nasce = t && t.nasce ? t.nasce : 360, poe = t && t.poe ? t.poe : 1110;
    var ceu = c >= 95 || c === 82 ? 'temporal' : c >= 61 && c <= 67 || c === 80 || c === 81 ? 'chuva' : c >= 51 && c <= 57 ? 'garoa' : c === 3 || c === 45 || c === 48 || c >= 71 && c <= 86 ? 'nublado' : c === 2 ? 'nuvens' : 'limpo';
    function rampa(a, b) { return Math.max(0, Math.min(1, (min - a) / (b - a))); }
    var luz = Math.min(rampa(nasce - 60, nasce + 30), 1 - rampa(poe - 30, poe + 60)), cores;
    if (ceu === 'limpo' || ceu === 'nuvens') {
      var q = [[nasce - 60, 'noite'], [nasce - 5, 'manha'], [nasce + 25, 'manha'], [nasce + 130, 'sol'], [poe - 130, 'sol'], [poe - 25, 'tarde'], [poe + 5, 'tarde'], [poe + 60, 'noite']], k = 0;
      while (k < q.length && min >= q[k][0]) k++;
      cores = k === 0 || k === q.length ? CENAS.noite : misturarPaleta(q[k - 1][1], q[k][1], rampa(q[k - 1][0], q[k][0]));
    } else cores = misturarPaleta('noiteFeia', ceu === 'chuva' ? 'garoa' : ceu, luz);
    // sol e lua fazem o mesmo arco, da esquerda para a direita; passam por trás da palmeira
    function arco(v) { return { x: 330 + 470 * v, y: 338 - 226 * Math.sin(Math.PI * Math.max(0, Math.min(1, v))) }; }
    var ds = (min - nasce) / (poe - nasce), dl = ((min - poe + 1440) % 1440) / (1440 - poe + nasce), sol = arco(Math.max(-.04, Math.min(1.04, ds))), lua = arco(Math.max(0, Math.min(1, dl)));
    var claro = ceu === 'limpo' || ceu === 'nuvens' ? 1 : ceu === 'garoa' ? .9 : ceu === 'chuva' ? .35 : 0, h = Math.floor(min / 60);
    sol.op = claro * Math.min(1, luz * 2); sol.alto = Math.max(0, Math.min(1, (300 - sol.y) / 150)); sol.v = ds;
    lua.op = Math.max(0, 1 - luz * 2) * (claro === 1 ? 1 : ceu === 'garoa' ? .4 : 0); lua.v = dl;
    return { ceu: ceu, cores: cores, luz: luz, sol: sol, lua: lua, estrelas: Math.max(0, 1 - luz * 1.6) * (claro === 1 ? 1 : ceu === 'temporal' ? 0 : .25), dorme: luz === 0 && (h >= 22 || h < 6) };
  }
  var CENAS_VER = { manha: ['Amanhecer', 0, 365], sol: ['Sol', 0, 735], tarde: ['Pôr do sol', 1, 1095], nublado: ['Nublado', 3, 795], garoa: ['Garoa', 51, 900], temporal: ['Temporal', 95, 915], noite: ['Noite', 0, 1395] };
  function cenaDeVez() {
    // o dia inteiro em uns 20 segundos, com uma garoa no meio da tarde
    if (cenaTeste === 'dia') { var m = diaMin % 1440; return cenaEstado(m, { c: m > 760 && m < 850 ? 2 : m >= 850 && m < 990 ? 51 : m >= 990 && m < 1040 ? 2 : 0 }); }
    var v = CENAS_VER[cenaTeste], d = new Date(); return v ? cenaEstado(v[2], { c: v[1] }) : cenaEstado(d.getHours() * 60 + d.getMinutes(), tempo);
  }
  function pararDia() { clearInterval(diaTimer); diaTimer = null; document.documentElement.classList.remove('dia-corre'); if (cenaTeste === 'dia') cenaTeste = ''; }
  function verDiaPassar() {
    pararDia(); cenaTeste = 'dia'; diaMin = 270; document.documentElement.classList.add('dia-corre');
    config.aba = 'inicio'; desenharAbas(); desenharConteudo();
    diaTimer = setInterval(function () { diaMin += 7; if (diaMin >= 270 + 1440) pararDia(); pintarCena(); }, 100);
  }
  function pintarCena() {
    var h = document.documentElement, el = $('#cena'); if (!el) return;
    if (visual() !== 'ilha') { if (cenaFeita) { cenaFeita = false; pararDia(); el.innerHTML = ''; } el.hidden = true; ilha.classList.remove('olhos-na-ilha'); return; }
    var q = cenaDeVez(), molhado = q.ceu === 'garoa' || q.ceu === 'chuva' || q.ceu === 'temporal';
    el.hidden = false;
    if (!cenaFeita) { cenaFeita = true; el.innerHTML = cenaHtml(); }
    q.cores.forEach(function (c, i) { el.style.setProperty('--k' + i, c); });
    function por(sel, op, tr) { var g = el.querySelector(sel); g.style.opacity = op; if (tr) g.style.transform = tr; }
    por('.k-sol', q.sol.op, 'translate(' + q.sol.x.toFixed(1) + 'px,' + q.sol.y.toFixed(1) + 'px)'); por('.k-halo', molhado ? 0 : .25 * q.sol.alto); el.querySelector('.k-disco').style.fill = misturarCor('#fff0bd', molhado ? '#ffe3ae' : '#ffe36b', q.sol.alto);
    por('.k-lua', q.lua.op, 'translate(' + q.lua.x.toFixed(1) + 'px,' + q.lua.y.toFixed(1) + 'px)'); por('.k-estrelas', q.estrelas);
    por('.k-reflexo-sol', q.sol.op * (.8 - .4 * q.sol.alto), 'translateX(' + q.sol.x.toFixed(1) + 'px)'); por('.k-reflexo-lua', q.lua.op * .7, 'translateX(' + q.lua.x.toFixed(1) + 'px)');
    el.dataset.ceu = q.ceu; el.querySelector('.cn-olhos').classList.toggle('dorme', q.dorme);
    var noInicio = config.aba === 'inicio' && !tempoAberto && !escolhendoFixado;
    el.classList.toggle('longe', !noInicio); el.classList.toggle('vendo', config.aba === 'personalizar' && config.secaoAjustes === 'cores');
    ilha.classList.toggle('olhos-na-ilha', aberta && noInicio);
    // ilha fechada: mesmas cores, com o sol ou a lua, as estrelas e a chuva atrás das peças
    h.style.setProperty('--cena-ceu', q.cores[12]); h.style.setProperty('--cena-mar', q.cores[3]);
    var g = $('#ilha .ilha-grad'), dia = q.sol.op >= q.lua.op, a = dia ? q.sol : q.lua;
    g.style.setProperty('--ax', (6 + 88 * Math.max(0, Math.min(1, a.v))).toFixed(1) + '%'); g.style.setProperty('--ay', ((a.y - 112) / 226 * 60 + 14).toFixed(0) + '%');
    g.querySelector('.ig-sol').style.opacity = dia ? a.op : 0; g.querySelector('.ig-lua').style.opacity = dia ? 0 : a.op; g.querySelector('.ig-estrelas').style.opacity = q.estrelas * .5; g.querySelector('.ig-chuva').style.opacity = molhado ? (q.ceu === 'garoa' ? .55 : .9) : 0;
    // a chuva da ilha fechada só se mexe por alguns segundos, quando começa: depois fica parada, para não gastar o PC
    if (q.ceu !== cenaCeuAntes) { cenaCeuAntes = q.ceu; if (molhado) { g.classList.add('chovendo'); clearTimeout(g._chuva); g._chuva = setTimeout(function () { g.classList.remove('chovendo'); }, 9000); } }
  }
  function cenaHtml() {
    function camada(classe, x) { return '<svg class="' + classe + '" viewBox="0 0 960 580" preserveAspectRatio="xMidYMax slice" aria-hidden="true">' + x + '</svg>'; }
    function nuvem(x, y, k, o) { return '<path transform="translate(' + x + ' ' + y + ') scale(' + k + ')" d="M0 0q6-34 44-30q18-40 62-24q36-14 50 18q40-4 44 36z" opacity="' + o + '"/>'; }
    var e = ''; for (var i = 0, z = 7; i < 60; i++) { z = z * 16807 % 2147483647; var x = 90 + z % 860; z = z * 16807 % 2147483647; e += '<circle cx="' + x + '" cy="' + (40 + z % 250) + '" r="' + [1.4, 1.8, 2.6][z % 3] + '"/>'; }
    var ceu = '<defs><linearGradient id="cn-c" x1="0" y1="0" x2="0" y2="1"><stop offset="0" style="stop-color:var(--k0)"/><stop offset="1" style="stop-color:var(--k1)"/></linearGradient></defs><rect width="960" height="400" fill="url(#cn-c)"/>' +
      '<g class="k-estrelas" fill="#fff">' + e + '</g><g class="k-lua"><circle r="50" fill="#f4f0d8"/><circle cx="-17" cy="-11" r="10" fill="#dcd7bb"/><circle cx="15" cy="17" r="7" fill="#dcd7bb"/></g>' +
      '<g class="k-sol"><circle class="k-halo" r="92" fill="#fff"/><circle class="k-disco" r="62"/></g>';
    var risco = '<path d="M-66 340h132M-52 354h104M-36 368h72" stroke-width="5" stroke-linecap="round" stroke="';
    var terra = '<defs><linearGradient id="cn-m" x1="0" y1="0" x2="0" y2="1"><stop offset="0" style="stop-color:var(--k2)"/><stop offset="1" style="stop-color:var(--k3)"/></linearGradient></defs>' +
      '<path d="M0 330q110-52 220-14t190 14H0z" style="fill:var(--k5)"/><rect y="330" width="960" height="250" fill="url(#cn-m)"/><g class="k-reflexo-sol">' + risco + '#ffeec2"/></g><g class="k-reflexo-lua">' + risco + '#f4f0d8"/></g>' +
      '<ellipse cx="494" cy="398" rx="236" ry="20" fill="#fff" opacity=".28"/><path d="M286 396q50-86 150-98q60-46 128-4q92 20 140 102q-206 26-418 0z" style="fill:var(--k6)"/>' +
      '<path d="M330 372q46-66 122-74q58-44 116-2q60 12 96 60q-72-34-150-26q-104-6-184 42z" style="fill:var(--k7)"/><path d="M430 316q60-40 118-14q48 6 84 32q-60-16-112-10q-46-12-90-8z" style="fill:var(--k8)"/>' +
      '<g class="k-palmeira"><path d="M604 330q-4-78 22-132l11 5q-22 58-15 129z" style="fill:var(--k10)"/><g style="fill:var(--k9)"><path d="M632 200q-50-34-94 2q50-10 94 2z"/><path d="M632 200q-34-54-78-46q46 14 74 50z"/><path d="M632 200q10-54 62-58q-40 22-56 60z"/><path d="M632 200q48-26 88 14q-46-16-88-10z"/><path d="M632 200q36 10 44 54q-20-34-48-50z"/></g></g>';
    return camada('cn-ceu', ceu) + camada('cn-nuvens', '<g style="fill:var(--k11)"><g class="k-nv n-limpo">' + nuvem(430, 160, .8, .85) + nuvem(610, 236, .5, .7) + '</g><g class="k-nv n-nuvens">' + nuvem(640, 200, .7, .75) + nuvem(250, 250, .55, .6) + '</g><g class="k-nv n-molhado">' + nuvem(560, 148, 1, .9) + nuvem(330, 236, .8, .6) + '</g><g class="k-nv n-chuva">' + nuvem(150, 160, 1.1, .75) + nuvem(400, 120, 1.2, .8) + '</g>' +
      '<g class="k-nv n-nublado">' + nuvem(330, 150, 1.3, .9) + nuvem(610, 170, 1.15, .85) + nuvem(130, 232, .8, .7) + nuvem(500, 236, .7, .6) + '</g><g class="k-nv n-temporal">' + nuvem(60, 130, 1.9, 1) + nuvem(380, 106, 2.1, 1) + nuvem(690, 150, 1.7, 1) + nuvem(250, 180, 1.3, .8) + '</g></g>') +
      '<div class="cn-raio">' + camada('', '<path d="M400 160l-34 76h30l-26 72l70-92h-32l28-56z" fill="#ffe36b"/>') + '</div>' + camada('cn-terra', terra) +
      '<span class="olhos grandes cn-olhos"><i class="olho"></i><i class="olho"></i><b>z</b><b>z</b></span><div class="cn-chuva"><i></i></div><div class="cn-chuva forte"><i></i></div>' +
      '<div class="cn-onda">' + camada('', '<path d="M-80 440q40-13 80 0' + new Array(15).join('t80 0') + 'V580H-80z" style="fill:var(--k4)" opacity=".85"/>') + '</div>';
  }
  // Início da Ilha viva: a vista é a peça principal; embaixo ficam a música, o volume e os fixados
  function inicioIlha() {
    var comMus = pecaInicio('musica') && (destaqueInicio() === 'musica' || midia && midia.tem), comRap = pecaInicio('rapidos'), comApps = pecaInicio('apps');
    var i = tempo && infoTempo(tempo.c, tempo.dia), hs = tempo ? [3, 6, 9].map(function (n) { return (tempo.h24 || [])[n]; }).filter(Boolean) : [], m = midia && midia.tem ? midia : null, img = m && (m.capa || m.icone);
    return '<div class="ini-ilha"><div class="ii-topo">' +
      (tempo ? '<button class="ii-tempo" data-abrir-previsao aria-label="Ver a previsão"><span class="ii-graus">' + tempo.temp + '°</span><span class="ii-desc">' + svg(i[0], 22, true) + i[1] + ' em ' + esc(tempo.cidade) + '</span></button>' :
        '<div class="ii-tempo"><span class="ii-desc">' + (tempoErro ? esc(tempoErro) : 'Vendo o tempo…') + '</span></div>') +
      (hs.length ? '<button class="card ii-horas" data-abrir-previsao aria-label="Ver a previsão por hora">' + hs.map(function (x) { return '<span>' + x.h + 'h <b>' + x.t + '°</b></span>'; }).join('') + '</button>' : '') + '</div>' +
      '<div class="ii-base" style="grid-template-columns:' + [comMus && 'minmax(0, 1.35fr)', comRap && 'minmax(0, .8fr)', comApps && 'minmax(0, 1.1fr)'].filter(Boolean).join(' ') + '">' + (!comMus ? '' : m ? '<div class="card ii-mus"><span class="capa' + (m.capa ? '' : ' so-icone') + '"' + (img ? ' style="background-image:url(' + img + ')"' : '') + '>' + (img ? '' : svg('musica', 24)) + '</span><div class="ii-mt"><b class="reticencias">' + esc(m.titulo) + '</b><span class="reticencias fraco">' + esc(m.artista || m.fonte || '') + '</span>' + barraTempo(m, 'midia') + '</div>' + tocadorHtml(m, 'midia') + '</div>' :
        '<div class="card ii-mus vazia"><span class="capa">' + svg('musica', 24) + '</span><div class="ii-mt"><b>Nada tocando agora</b></div><button class="botao" data-ir="musica">Música</button></div>') +
      (comRap ? '<div class="card rapidos9" id="rapidos9">' + rapidos9() + '</div>' : '') + (comApps ? '<div class="card apps-inicio" id="inicio-apps">' + appsInicioHtml() + '</div>' : '') + '</div></div>';
  }
  function luzCor(c) { var f = c.map(function (x) { x /= 255; return x <= .03928 ? x / 12.92 : Math.pow((x + .055) / 1.055, 2.4); }); return .2126 * f[0] + .7152 * f[1] + .0722 * f[2]; }
  // escurece a cor até a letra branca ficar fácil de ler em cima dela
  function escurecer(c, limite) { var k = 1, d = c; while (k > .05 && luzCor(d) > limite) { k -= .04; d = c.map(function (x) { return Math.round(x * k); }); } return d; }
  // a média da capa sai acinzentada: devolve a força da cor (capa em preto e branco continua cinza)
  function avivar(c) { var x = Math.max.apply(null, c), n = Math.min.apply(null, c), s = x ? (x - n) / x : 0; if (s < .15 || s >= .78) return c; var k = Math.min(.78, s * 1.7) / s; return c.map(function (v) { return Math.round(x - (x - v) * k); }); }
  var visualSomeTimer = null;
  function pintarVisualMusica() {
    var h = document.documentElement, liga = visual() === 'musica' && corCapa && midia && midia.tem;
    clearTimeout(visualSomeTimer);
    if (liga) {
      // a cor principal enche o painel e a ilha; a segunda só ilumina o canto
      var a = escurecer(avivar(corCapa2 || corCapa), .108), b = escurecer(avivar(corCapa), corCapa2 ? .055 : .035), c = b.map(function (x) { return Math.round(x * .42); });
      h.style.setProperty('--mc1', 'rgb(' + a.join(',') + ')'); h.style.setProperty('--mc2', 'rgb(' + b.join(',') + ')'); h.style.setProperty('--mc3', 'rgb(' + c.join(',') + ')');
      h.classList.add('com-capa');
    } else {
      // ao trocar de música a capa some por um instante: espera antes de voltar ao preto (não pisca)
      visualSomeTimer = setTimeout(function () { ['--mc1', '--mc2', '--mc3'].forEach(function (k) { h.style.setProperty(k, 'rgb(0,0,0)'); }); h.classList.remove('com-capa'); }, visual() === 'musica' ? 1500 : 0);
    }
  }
  function aplicarCor(c) {
    if (visual() === 'clara' || visual() === 'ilha') c = corDestaque();
    if (!/^#[0-9a-fA-F]{6}$/.test(c)) c = '#FFFFFF';
    var r = parseInt(c.substr(1, 2), 16), g = parseInt(c.substr(3, 2), 16), b = parseInt(c.substr(5, 2), 16);
    document.documentElement.style.setProperty('--cor', c);
    document.documentElement.style.setProperty('--cor-txt', (0.299 * r + 0.587 * g + 0.114 * b) > 150 ? '#000000' : '#FFFFFF');
  }
  function salvar() { enviar({ tipo: 'salvar', config: config }); }

  // ---------- 0.14: modelos da ilha fechada (Compacta e Completa), cada um com as suas peças e tamanhos.
  // Os olhinhos não são peça: sempre ficam (é por eles que a ilha abre), sempre na frente.
  var PECAS = [['hora', 'relogio', 'Hora'], ['apps', 'app', 'Apps fixados e abertos'], ['midia', 'musica', 'Música tocando'], ['jogo', 'jogos', 'Jogo aberto ou baixando'], ['solta', 'pip', 'Janela solta'],
    ['bandeja', 'bandeja', 'Apps em segundo plano'], ['sino', 'sino', 'Sino'], ['data', 'agenda', 'Data'], ['desktop', 'desktop2', 'Mostrar área de trabalho']]
    .concat(ATALHOS_SUB.map(function (a) { return [a.id, a.icone, 'Atalho: ' + a.nome]; }));
  var MEDIDAS = { alt: [32, 60, 'px'], ico: [20, 40, 'px'], max: [1, 20, ''], raio: [0, 100, '%'], fundo: [0, 100, '%'], blur: [0, 100, '%'], conteudo: [0, 100, '%'] };
  function modeloPadrao(n) {
    var liga = n === 'compacta' ? ['hora', 'midia', 'jogo', 'data'] : PECAS.filter(function (p) { return !atalhoSub(p[0]); }).map(function (p) { return p[0]; });
    return { pecas: PECAS.map(function (p) { return { id: p[0], on: liga.indexOf(p[0]) >= 0 }; }), alt: 44, ico: 32, max: n === 'compacta' ? 6 : 12, raio: 100, fundo: 100, conteudo: 100, corConteudo: 'auto', blur: 0 };
  }
  // garante config.modelos completo (e converte os ajustes antigos: "compacta" e "translúcida")
  function modelos() {
    if (!config.modelos || typeof config.modelos !== 'object') {
      config.modelos = { compacta: modeloPadrao('compacta'), completa: modeloPadrao('completa') };
      if (config.translucida) ['compacta', 'completa'].forEach(function (n) { config.modelos[n].fundo = 32; config.modelos[n].conteudo = 32; });
      if (!config.modelo) config.modelo = config.compacta ? 'compacta' : 'completa';
    }
    ['compacta', 'completa'].forEach(function (n) {
      var m = config.modelos[n] || (config.modelos[n] = modeloPadrao(n)), d = modeloPadrao(n);
      if (typeof m.opac === 'number') { m.fundo = m.conteudo = m.opac; delete m.opac; } // 0.14.0 tinha uma só
      // 0.16.18: converte as opções antigas em intensidade, sem tocar nas opacidades.
      if (typeof m.blur !== 'number' || !Number.isFinite(m.blur)) m.blur = (m.blur === true || (typeof m.blur !== 'boolean' && m.efeitoFundo === 'blur')) ? 60 : 0;
      m.blur = Math.max(0, Math.min(100, Math.round(m.blur)));
      delete m.efeitoFundo;
      Object.keys(MEDIDAS).forEach(function (k) { if (typeof m[k] !== 'number') m[k] = d[k]; });
      if (['auto', 'branco', 'preto'].indexOf(m.corConteudo) < 0) m.corConteudo = 'auto'; // 'destaque' (0.14.3) virou automática
      if (!Array.isArray(m.pecas)) m.pecas = d.pecas;
      PECAS.forEach(function (p) { if (!m.pecas.some(function (x) { return x.id === p[0]; })) m.pecas.splice(p[0] === 'jogo' ? m.pecas.findIndex(function (x) { return x.id === 'midia'; }) + 1 || m.pecas.length : m.pecas.length, 0, { id: p[0], on: !atalhoSub(p[0]) }); }); // peça nova numa versão futura
      m.pecas = m.pecas.filter(function (x) { return PECAS.some(function (p) { return p[0] === x.id; }); });
    });
    // 0.14.6: o "Branco" que veio como padrão na 0.14.3 vira Automática uma vez (quem escolher Branco depois, fica)
    if (configCarregada && !config.tomMigrou) { config.tomMigrou = true; salvar(); ['compacta', 'completa'].forEach(function (n) { if (config.modelos[n].corConteudo === 'branco') config.modelos[n].corConteudo = 'auto'; }); }
    if (config.modelo !== 'compacta') config.modelo = 'completa';
    return config.modelos;
  }
  // ---------- 0.14.5: cor do conteúdo automática: mede o fundo visível (já com transparência e blur).
  var tomAuto = 'branco', tomVotos = 0, contrasteContexto = '', contrasteChave = '';
  var contrasteDesde = 0, contrasteUltimaLeitura = 0, contrastePedido = 0, contrasteRespondido = -1;
  function corClara(hex) { var h = String(hex || '').replace('#', ''); if (h.length !== 6) return false; var r = parseInt(h.slice(0, 2), 16), g = parseInt(h.slice(2, 4), 16), b = parseInt(h.slice(4, 6), 16); return (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255 > .7; }
  function assinaturaContraste(m) {
    return [modoIlha(), formato(), config.casaIlha, config.barraWin,
      visual(), config.modelo, mostrandoCompleta, m.corConteudo, m.fundo, m.blur, m.alt].join('|');
  }
  function aplicarTom() {
    var m = modeloVisivel(), auto = m.corConteudo === 'auto' && m.fundo < 100;
    // Ao mudar modo/formato/fundo, a amostra anterior já não descreve o que se vê.
    var contexto = assinaturaContraste(m);
    if (contexto !== contrasteContexto) {
      contrasteContexto = contexto; contrasteChave = ''; contrastePedido++;
      tomAuto = visual() === 'clara' && m.fundo >= 50 ? 'preto' : 'branco'; tomVotos = 0;
    }
    // com o fundo da ilha sólido (100%) preto some: fica branco
    var tom = m.fundo >= 100 ? (visual() === 'clara' ? 'preto' : 'branco') : m.corConteudo === 'preto' ? 'preto' : m.corConteudo === 'branco' || !auto ? 'branco' : tomAuto;
    ilha.dataset.conteudo = tom;
    // olhinhos ficam na cor de destaque; só acompanham o preto quando a cor de destaque é clara (senão somem)
    ilha.dataset.olhos = tom === 'preto' && corClara(corDestaque()) ? 'seguir' : '';
  }
  // Não usa a Region alargada de clique nem pixels ao lado (inexistentes na Barra completa).
  // Mede apenas a pílula real, recolhida e com mouse fora, nunca durante a animação.
  function geometriaContraste() {
    if (!configCarregada || autoEscondida || !fechadaParada()) return null;
    var m = modeloVisivel(), c = ilha.classList;
    if (m.corConteudo !== 'auto' || m.fundo >= 100 || !c.contains('fechada') ||
        ['sob-mouse','escondida','auto-escondida','voltando','voando','pousando','barra-recolhendo','blur-recolhendo'].some(function (a) { return c.contains(a); })) return null;
    var r = ilha.getBoundingClientRect(), k = window.devicePixelRatio || 1;
    var w = formato() === 'barra' ? window.innerWidth : parseFloat(ilha.style.getPropertyValue('--larg-pilula'));
    if (!Number.isFinite(w) || Math.abs(r.width - w) > 1 || Math.abs(r.height - m.alt) > 1 ||
        r.width < 1 || r.left < -.5 || r.left + r.width > window.innerWidth + .5 ||
        r.top < 0 || r.top + r.height > window.innerHeight + .5) return null;
    var x = Math.round(r.left * k), y = Math.round(r.top * k);
    return { x: x, y: y, w: Math.round((r.left + r.width) * k) - x, h: Math.round((r.top + r.height) * k) - y };
  }
  function checarContraste() {
    var r = geometriaContraste(), chave = r ? [assinaturaContraste(modeloVisivel()), r.x, r.y, r.w, r.h].join(',') : '';
    if (chave !== contrasteChave) {
      contrasteChave = chave; contrasteDesde = contrasteUltimaLeitura = Date.now();
      contrastePedido++; tomVotos = 0;
    }
    return r;
  }
  function medirContraste() {
    var r = checarContraste(), agora = Date.now();
    if (!r || agora - contrasteDesde < 350) return; // deixa a transparência e a geometria assentarem
    // Se a captura falhar, não conserva o preto indefinidamente. A próxima leitura volta a decidir.
    if (agora - contrasteUltimaLeitura > 3000) {
      tomVotos = 0;
      if (tomAuto !== 'branco') { tomAuto = 'branco'; aplicarTom(); }
    }
    enviar({ tipo: 'contraste', pedido: ++contrastePedido, x: r.x, y: r.y, w: r.w, h: r.h });
  }
  function receberFundo(v, pedido) {
    var r = checarContraste();
    if (!r || pedido !== contrastePedido || pedido === contrasteRespondido || !Number.isFinite(v) || v < 0 || v > 1) return;
    contrasteRespondido = pedido; contrasteUltimaLeitura = Date.now();
    // A luminosidade já é a da composição visível: não escurecer uma segunda vez pelo slider.
    var quer = v > .55 ? 'preto' : v < .42 ? 'branco' : tomAuto;
    if (quer === tomAuto) { tomVotos = 0; return; }
    if (++tomVotos < 2) return;
    tomVotos = 0; tomAuto = quer; aplicarTom();
  }
  var configCarregada = false; // só converte ajustes antigos depois que os de verdade chegarem do programa
  var mostrandoCompleta = false; // mouse em cima da compacta: mostra a completa por um tempo
  function modeloVisivel() { if (notch()) return mostrandoCompleta ? modeloValendo() : NOTCH; return modelos()[mostrandoCompleta ? 'completa' : config.modelo]; }
  function modeloValendo() { return modelos()[config.modelo]; }
  function alturaPilula() { return modeloVisivel().alt; }
  // 0.16.6: na Barra completa a barra fica parada; pesquisa, notificações, bandeja e aviso aparecem numa caixinha
  // logo abaixo (ou acima, se a barra mora embaixo) do elemento que chamou: olhinhos, sino, bandeja
  // 0.18: em todos os formatos a ilha fica no lugar e o painel desce dela (ou "Vira o painel", nos Ajustes).
  // true = o painel é uma peça separada da ilha. Solta sem espaço para o painel, ela vira o painel como antes.
  var VAO_PAINEL = 10;
  function barraSai() {
    if (formato() === 'barra') return modoIlha() === 'reservar' || config.barraAbrir !== 'ilha';
    return dockLigada() || (config.aoAbrir !== 'vira' && espacoPainel() >= 460);
  }
  // 0.18.2: na Ilha e na Integrada, sino, pesquisa e bandeja também descem numa caixinha, com a ilha parada
  function caixaSolta() { return formato() !== 'barra' && barraSai(); }
  function espacoPainel() { var b = baseLugar(); return window.innerHeight - (b.cima ? b.ib : b.iy) - alturaPilula() - VAO_PAINEL - 8 - (dockLigada() && !b.cima ? dockCfg().alt + dockVao() + barraWin.baixo : 0); }
  var CAIXAS = { aberta: ['#painel', null, 960], calendariando: ['#calendario-caixa', '[data-peca="data"]', 360], buscando: ['#busca', '[data-peca="olhos"]', 680], notificando: ['#notifs', '#sino', 480], bandejando: ['#bandeja', '#bandeja-btn', 360], avisando: ['#toast', '#sino', 460] };
  function caixaBarraAberta() {
    if (formato() !== 'barra') { // o aviso que chega e o lembrete continuam saindo da própria ilha
      if (!barraSai()) return null;
      return ['aberta', 'buscando', 'notificando', 'bandejando', 'calendariando'].filter(function (x) { return ilha.classList.contains(x); })[0] || null;
    }
    for (var k in CAIXAS) if (ilha.classList.contains(k) && (k !== 'aberta' || barraSai())) return k;
    return null;
  }
  function posicionarCaixaBarra() {
    var k = caixaBarraAberta(); if (!k) return;
    if (k === 'aberta') { posicionarPainelSolto(); return; }
    var nd = caixaNaDock(); document.body.classList.toggle('caixa-dock', !!nd);
    if (nd) {
      var cd = dockCaixa(k), por = function (v, x) { x += 'px'; if (ilha.style.getPropertyValue(v) !== x) ilha.style.setProperty(v, x); };
      por('--caixa-cx', cd.x - geometriaPainelSolto().cxIlha); por('--caixa-base', cd.base - baseLugarTopo()); por('--caixa-h', cd.h); return;
    }
    var c = CAIXAS[k], ref = c[1] ? document.querySelector('#pilula ' + c[1]) : null, W = window.innerWidth;
    var r = ref && !ref.classList.contains('peca-off') && ref.offsetWidth ? ref.getBoundingClientRect() : null;
    var solta = caixaSolta(), g = solta ? geometriaPainelSolto() : null;
    var cx = solta && (k === 'buscando' || !r) ? g.cxIlha : r ? r.left + r.width / 2 : W / 2; // a pesquisa fica no meio da ilha
    var w = Math.min(c[2], Math.max(1, W - 16));
    var x = Math.max(8, Math.min(W - w - 8, cx - w / 2));
    if (solta) x = Math.round(x - (g.cxIlha - g.lp / 2)); // dentro da ilha, a posição conta a partir da borda dela
    if (k === 'avisando') { ajustarPilhaToast(); if (ilha.style.getPropertyValue('--caixa-x') !== x + 'px') ilha.style.setProperty('--caixa-x', x + 'px'); return; }
    if (ilha.style.getPropertyValue('--caixa-x') !== x + 'px') ilha.style.setProperty('--caixa-x', x + 'px');
    var h = ilha.style.height || '';
    if (h) {
      var b = baseLugar();
      h = Math.min(parseFloat(h), Math.max(1, window.innerHeight - (b.cima ? b.ib : b.iy) - alturaPilula() - 16)) + 'px';
    }
    if (h && ilha.style.getPropertyValue('--caixa-h') !== h) ilha.style.setProperty('--caixa-h', h);
  }
  function baseLugarTopo() { var b = baseLugar(); return b.cima ? window.innerHeight - b.ib - alturaPilula() : b.iy; }
  // O painel fica centrado na ilha, sem sair da tela (na Barra completa, no meio do monitor)
  function posicionarPainelSolto() {
    var g = geometriaPainelSolto(), st = ilha.style, dx = Math.round(g.cxPainel - g.cxIlha) + 'px', h = g.h + 'px';
    if (st.getPropertyValue('--caixa-dx') !== dx) st.setProperty('--caixa-dx', dx);
    if (st.getPropertyValue('--caixa-h') !== h) st.setProperty('--caixa-h', h);
  }
  function geometriaPainelSolto() {
    var b = baseLugar(), W = window.innerWidth, lp = parseFloat(ilha.style.getPropertyValue('--larg-pilula')) || 300, w = Math.min(larguraAberta(), W - 16);
    var prende = function (cx, larg) { return Math.min(Math.max(cx, larg / 2 + 8), W - larg / 2 - 8); };
    return { b: b, lp: lp, w: w, h: alturaAberta(), cxIlha: formato() === 'barra' ? W / 2 : prende(b.cx, lp), cxPainel: prende(b.cx, w) };
  }
  function formaPainelSolto(k) {
    // conta feita (e não medida): vale durante a animação do painel e enquanto a pílula muda de largura
    var g = geometriaPainelSolto(), kk = window.devicePixelRatio || 1, ir = ilha.getBoundingClientRect();
    var fo = formato(), integ = fo === 'integrada', fil = integ ? Math.ceil(parseFloat(ilha.style.getPropertyValue('--fil')) || 12) + 2 : 0;
    // o tamanho final, e não o do meio da animação (a ilha pequena crescendo deixava uma faixa sem desenho no meio dela)
    var alt = alturaPilula(), alvo = fo === 'barra' ? ir.top : baseLugarTopo(), topo = Math.min(ir.top, alvo), fim = Math.max(ir.bottom, alvo + alt);
    var lp = (fo === 'barra' ? ir.width : Math.max(ir.width, g.lp)) + 2 * fil, y = g.b.cima ? topo - VAO_PAINEL - g.h : Math.min(ir.bottom, alvo + alt) + VAO_PAINEL, sobra = g.b.cima ? Math.max(ir.top, alvo) - topo : fim - (y - VAO_PAINEL);
    var parte = function (x, y, w, h, r) { var x0 = Math.floor(x * kk), y0 = Math.floor(y * kk); return { x: x0, y: y0, w: Math.ceil((x + w) * kk - .01) - x0, h: Math.ceil((y + h) * kk - .01) - y0, r: r * kk }; };
    var pilula = parte(g.cxIlha - lp / 2, topo, lp, fim - topo, fo !== 'ilha' ? 0 : parseFloat(ilha.style.getPropertyValue('--raio-pilula')) || 0);
    if (k !== 'aberta' && caixaNaDock()) { var cd = dockCaixa(k); return [pilula, parte(cd.x, cd.base - cd.h, cd.w, cd.h, 26)]; }
    if (k !== 'aberta') {
      var w = Math.min(CAIXAS[k][2], window.innerWidth - 16), h = parseFloat(ilha.style.getPropertyValue('--caixa-h')) || 300;
      return [pilula, parte(g.cxIlha - g.lp / 2 + (parseFloat(ilha.style.getPropertyValue('--caixa-x')) || 0), g.b.cima ? topo - 8 - h : y - VAO_PAINEL + 8, w, h + sobra, 26)];
    }
    return [pilula, parte(g.cxPainel - g.w / 2, y, g.w, g.h + sobra, 34)];
  }
  function formaCaixaBarra(k) {
    if (k === 'aberta' || caixaSolta()) return formaPainelSolto(k);
    var kk = window.devicePixelRatio || 1, ir = ilha.getBoundingClientRect(), el = document.querySelector(CAIXAS[k][0]).getBoundingClientRect();
    var partes = [{ x: Math.floor(ir.left * kk), y: Math.floor(ir.top * kk), w: Math.ceil(ir.width * kk), h: Math.ceil(ir.height * kk), r: 0 }];
    if (k === 'avisando') { // cada aviso da pilha é uma parte: o vão entre eles deixa o clique passar
      document.querySelectorAll('#toast .toast-item').forEach(function (it) {
        partes.push({ x: Math.floor(el.left * kk), y: Math.floor((el.top + it.offsetTop) * kk), w: Math.ceil(el.width * kk), h: Math.ceil(it.offsetHeight * kk), r: 22 * kk });
      });
      return partes;
    }
    if (el.width) partes.push({ x: Math.floor(el.left * kk), y: Math.floor(el.top * kk), w: Math.ceil(el.width * kk), h: Math.ceil(el.height * kk), r: 26 * kk });
    return partes;
  }
  new MutationObserver(function () {
    if (!caixaBarraAberta()) return;
    posicionarCaixaBarra();
    medirEnviar(true);
  }).observe(ilha, { attributes: true, attributeFilter: ['class', 'style'] });
  // 0.16.1: Barra completa — cada jeito diz em que grupo fica cada peça (esquerda, meio, direita)
  var ZONAS = { a: { olhos: 'e', hora: 'e', apps: 'm' }, b: { olhos: 'm', apps: 'm', midia: 'm' }, c: { olhos: 'e', apps: 'm' } };
  function layoutBarra() { var l = config.barraLayout; return l === 'b' || l === 'c' ? l : 'a'; }
  // 0.16.5: cada elemento escolhe o lugar (esquerda, meio, direita); os 3 jeitos da 0.16.1 viram o ponto de partida
  function zonaDe(id) { var z = config.barraZonas && config.barraZonas[id]; return z === 'e' || z === 'm' || z === 'd' ? z : ZONAS[layoutBarra()][id] || (atalhoSub(id) ? 'm' : 'd'); }
  function barraHdJunto() { return config.barraHd !== undefined ? !!config.barraHd : layoutBarra() !== 'a'; }
  function barraPesquisar() { return config.barraPesquisar !== undefined ? !!config.barraPesquisar : layoutBarra() === 'c'; }
  function aplicarPecas() {
    var m = modeloVisivel(), raiz = ilha.style, barra = formato() === 'barra';
    $('[data-peca="olhos"]').setAttribute('aria-label', barra ? 'Pesquisar' : 'Abrir a Ilhota');
    $('[data-peca="data"]').setAttribute('aria-label', barra ? 'Calendário' : 'Abrir a Ilhota');
    var base = function (id) { if (!barra) return 0; var zz = zonaDe(id); return zz === 'e' ? 0 : zz === 'm' ? 200 : 400; };
    $('[data-peca="olhos"]').style.setProperty('--o', base('olhos'));
    $('#esp-e').style.setProperty('--o', 100); $('#esp-d').style.setProperty('--o', 300);
    m.pecas.forEach(function (x, i) {
      var el = document.querySelector('#pilula [data-peca="' + x.id + '"]'); if (!el) return;
      el.style.setProperty('--o', base(x.id) + i + 1); el.classList.toggle('peca-off', !x.on || dockLeva(x.id));
      var a = atalhoSub(x.id); if (a) el.hidden = !atalhoDisponivel(a);
    });
    ilha.classList.toggle('olhos-pesquisa', barra && barraPesquisar());
    // B e C: hora e data juntas, uma em cima da outra (como o relógio do Windows), quando as duas estão ligadas
    var temData = m.pecas.some(function (x) { return x.id === 'data' && x.on; });
    ilha.classList.toggle('hd-junto', barra && barraHdJunto() && temData);
    raiz.setProperty('--alt-pilula', m.alt + 'px');
    raiz.setProperty('--raio-pilula', (m.alt / 2 * m.raio / 100) + 'px');
    raiz.setProperty('--ico', m.ico + 'px');
    ilha.dataset.mgrad = gradMusica(); ilha.dataset.eqcor = config.eqCor || 'branco'; ilha.dataset.icdesk = config.iconeDesktop || 'tela';
    raiz.setProperty('--fil', Math.max(8, Math.round(m.alt * .3)) + 'px'); // tamanho das curvas do formato Integrada
    raiz.setProperty('--max-apps', m.max);
    // parada (mouse longe): o fundo e o conteúdo (hora, ícones…) têm cada um a sua opacidade
    document.body.classList.toggle('translucida', m.fundo < 100 || m.conteudo < 100);
    document.body.style.setProperty('--fundo-parada', m.fundo / 100);
    document.body.style.setProperty('--conteudo-parada', m.conteudo / 100);
    aplicarTom();
  }

  // ---------- relógio (uma vez por minuto, alinhado ao minuto)
  var DIAS = ['domingo', 'segunda', 'terça', 'quarta', 'quinta', 'sexta', 'sábado'];
  var MESES = ['janeiro', 'fevereiro', 'março', 'abril', 'maio', 'junho', 'julho', 'agosto', 'setembro', 'outubro', 'novembro', 'dezembro'];
  function dois(n) { return (n < 10 ? '0' : '') + n; }
  function relogio() { atualizarHora(); if (configCarregada && visual() === 'ilha') { pedirTempo(); pintarCena(); } var d = new Date(); setTimeout(relogio, 60000 - (d.getSeconds() * 1000 + d.getMilliseconds()) + 50); }
  function atualizarHora() {
    var d = new Date(), h = dois(d.getHours()) + ':' + dois(d.getMinutes());
    document.querySelectorAll('[data-hora]').forEach(function (e) { e.textContent = h; });
    document.querySelectorAll('[data-data-num]').forEach(function (e) { e.textContent = dois(d.getDate()) + '/' + dois(d.getMonth() + 1) + '/' + d.getFullYear(); });
    document.querySelectorAll('[data-data-curta]').forEach(function (e) { e.textContent = DIAS[d.getDay()].slice(0, 3) + ', ' + d.getDate() + ' ' + MESES[d.getMonth()].slice(0, 3); });
    document.querySelectorAll('[data-data-longa]').forEach(function (e) { e.textContent = DIAS[d.getDay()].charAt(0).toUpperCase() + DIAS[d.getDay()].slice(1) + ', ' + d.getDate() + ' de ' + MESES[d.getMonth()]; });
  }

  // ---------- forma: diz ao programa onde a ilha está (só isso recebe clique)
  // ---------- 0.8: lugar da ilha. Casa em cima ou embaixo (guarda espaço como a barra do Windows) ou solta em
  // qualquer ponto (por cima dos apps). Cada monitor lembra o seu (config.lugares[chave do monitor]).
  function chaveTela() { return Math.round(window.screenX) + ':' + window.innerWidth; }
  // a casa (em cima ou embaixo) é uma só para todas as telas; só a posição solta é de cada monitor
  // 0.15: formato da ilha — 'ilha' (pílula solta no topo), 'integrada' (encostada na borda, com curvas) ou
  // 'barra' (largura toda). Solta pela tela ela sempre vira pílula.
  function formato() { var f = formatoReal(); return f === 'barra' ? 'barra' : notch() || (f === 'integrada' && !lugarAtualCru().solta) ? 'integrada' : 'ilha'; }
  // a janela da Ilhota é 1 ponto mais baixa que o monitor: o que mora embaixo desconta isso, para a folga ser igual em cima e embaixo
  function falta() { var d = window.screen ? window.screen.height - window.innerHeight : 0; return d > .2 && d < 2.5 ? 1 / (window.devicePixelRatio || 1) : 0; }
  function ilhaVao() { var v = config.vaoIlha; return typeof v === 'number' ? Math.max(0, Math.min(16, v)) : 3; } // folga entre a ilha, a borda e os apps
  function folgaBorda() { return formato() === 'ilha' ? ilhaVao() : 0; }
  // 0.15.1: barra do Windows mantida — quanto ela ocupa em cima/embaixo deste monitor (px da página); a ilha fica além dela
  var barraWin = { cima: 0, baixo: 0 };
  function lugarAtualCru() { return (config.lugares || {})[chaveTela()] || {}; }
  function lugarAtual() {
    var l = (config.lugares || {})[chaveTela()] || {};
    return { casa: config.casaIlha === 'baixo' && !dockLigada() ? 'baixo' : 'topo', solta: !presa() && !!l.solta, x: typeof l.x === 'number' ? l.x : .5, y: typeof l.y === 'number' ? l.y : .5 };
  }
  function guardarLugar(l) {
    config.lugares = config.lugares || {};
    config.casaIlha = l.casa;
    config.lugares[chaveTela()] = { solta: !presa() && !!l.solta, x: l.x, y: l.y };
    salvar();
  }
  // centro da pílula e para onde ela cresce
  function baseLugar() {
    var l = lugarAtual(), W = window.innerWidth, H = window.innerHeight;
    if (!l.solta) return { cx: W / 2, cima: l.casa === 'baixo', iy: folgaBorda() + barraWin.cima, ib: Math.max(0, folgaBorda() - falta()) + barraWin.baixo };
    var cy = Math.min(Math.max(l.y * H, 30), H - 30);
    var mh = alturaPilula() / 2;
    return { cx: Math.min(Math.max(l.x * W, 40), W - 40), cima: cy > H / 2, iy: cy - mh, ib: H - (cy + mh) };
  }
  function paraCima() { return baseLugar().cima; }
  function aplicarLugar() {
    var b = baseLugar(), l = lugarAtual(), H = window.innerHeight, st = ilha.style;
    document.body.classList.toggle('para-cima', b.cima);
    document.body.classList.toggle('solta', l.solta);
    var f = formato(); document.body.classList.toggle('f-integrada', f === 'integrada'); document.body.classList.toggle('f-barra', f === 'barra'); document.body.classList.toggle('barra-sai', barraSai()); document.body.classList.toggle('painel-solto', barraSai()); document.body.classList.toggle('caixa-solta', caixaSolta());
    st.setProperty('--ix', b.cx + 'px');
    if (b.cima) { st.setProperty('--ib', b.ib + 'px'); st.setProperty('--lim', (H - 8 - b.ib) + 'px'); }
    else { st.setProperty('--iy', b.iy + 'px'); st.setProperty('--lim', (H - 8 - b.iy) + 'px'); }
  }
  // onde a ilha vai ficar com largura w e altura h (a mesma conta do CSS): para liberar o clique antes de crescer
  function area(w, h) {
    var b = baseLugar(), W = window.innerWidth, H = window.innerHeight;
    var cx = Math.min(Math.max(b.cx, w / 2 + 8), W - w / 2 - 8), y;
    if (b.cima) { y = H - b.ib - h; if (y < 8) y = 8; }
    else { y = b.iy; if (y + h > H - 8) y = H - 8 - h; }
    return { x: cx - w / 2, y: y, w: w, h: h };
  }
  function parteDe(a, raio) { var k = window.devicePixelRatio || 1; return { x: Math.floor(a.x * k), y: Math.floor(a.y * k), w: Math.ceil(a.w * k), h: Math.ceil(a.h * k), r: raio * k }; }

  function medirEnviar(soSeMudou) {
    if (autoEscondida) return; // escondida sozinha: a área de clique é só a faixa do topo
    if (performance.now() < cresceAte && fechadaParada() && !popAberto && !miniAberta && $('#menu-ctx').hidden && $('#dica').hidden) return; // no meio da mola: a área de clique já cobre o antes e o depois
    var r = ilha.getBoundingClientRect(), k = window.devicePixelRatio || 1;
    var raio = parseFloat(getComputedStyle(ilha).borderTopLeftRadius) || 0;
    var o = { tipo: 'forma', partes: [{ x: Math.floor(r.left * k), y: Math.floor(r.top * k), w: Math.ceil(r.width * k), h: Math.ceil(r.height * k), r: raio * k }] };
    // Com a ilha fechada, as janelinhas abertas (menu do botão direito, miniaturas, música, dica) continuam
    // recebendo clique e aparecendo, não importa quem chamou esta função (antes uma delas "sumia" ao mexer o mouse)
    var pf = document.getElementById('pede-fixa');
    if (pf && !pf.hidden) { var dp = pf.getBoundingClientRect(); if (dp.width) o.partes.push({ x: Math.floor(dp.left * k), y: Math.floor(dp.top * k), w: Math.ceil(dp.width * k), h: Math.ceil(dp.height * k), r: (parseFloat(getComputedStyle(pf).borderTopLeftRadius) || 22) * k }); }
    // o menu do botão direito pode sair para fora do painel/da busca (lista curta): conta sempre
    var mc = document.getElementById('menu-ctx');
    if (mc && !mc.hidden) { var dm = mc.getBoundingClientRect(); if (dm.width) o.partes.push({ x: Math.floor(dm.left * k), y: Math.floor(dm.top * k), w: Math.ceil(dm.width * k), h: Math.ceil(dm.height * k), r: 14 * k }); }
    if (!aberta && !buscando && !notificando && !bandejando && !calendariando && (!ilha.classList.contains('barra-recolhendo') || miniAberta)) ['#mini-pop', '#midia-pop', '#dica'].forEach(function (sel) {
      var el = document.querySelector(sel); if (!el || el.hidden) return;
      var d = el.getBoundingClientRect(); if (!d.width) return;
      o.partes.push({ x: Math.floor(d.left * k), y: Math.floor(d.top * k), w: Math.ceil(d.width * k), h: Math.ceil(d.height * k), r: 14 * k });
    });
    if (aberta && miniAberta) { var dq = $('#mini-pop').getBoundingClientRect(); if (dq.width) o.partes.push({ x: Math.floor(dq.left * k), y: Math.floor(dq.top * k), w: Math.ceil(dq.width * k), h: Math.ceil(dq.height * k), r: 16 * k }); }
    // 0.17.1: o nome da aba aparece do lado de fora do painel (os sites ficam por cima de tudo que é desenhado dentro)
    var dk = document.getElementById('dica');
    if (dk && !dk.hidden && dk.classList.contains('fora')) { var dd = dk.getBoundingClientRect(); if (dd.width) o.partes.push({ x: Math.floor(dd.left * k), y: Math.floor(dd.top * k), w: Math.ceil(dd.width * k), h: Math.ceil(dd.height * k), r: 10 * k }); }
    var fx = faixaReservada(); if (fx) o.partes.push(fx);
    if (soSeMudou) {
      var cxb = caixaBarraAberta();
      if (cxb) {
        posicionarCaixaBarra();
        if (JSON.stringify({ tipo: 'forma', partes: formaCaixaBarra(cxb).concat(o.partes.slice(1)) }) === ultimaForma) return;
      } else if (JSON.stringify(o) === ultimaForma) return;
    }
    enviar(o);
  }
  // 0.14.9: com "Reservar o espaço", a faixa inteira é da ilha (como a barra de tarefas): a área de trabalho não deixa
  // selecionar nem soltar atalhos ali. Fora da pílula o clique não faz nada.
  function faixaReservada() {
    var lg = lugarAtual();
    if (modoIlha() !== 'reservar' || lg.solta || autoEscondida || ilha.classList.contains('escondida')) return null;
    var k = window.devicePixelRatio || 1, h = Math.round((modeloValendo().alt + 2 * folgaBorda()) * k), W = Math.ceil(window.innerWidth * k), H = Math.ceil(window.innerHeight * k);
    var bc = Math.round(barraWin.cima * k), bb = Math.round(barraWin.baixo * k);
    return { x: 3, y: lg.casa === 'baixo' ? H - bb - h + 3 : bc + 3, w: W - 6, h: h - 6, r: 0 }; // o programa soma 3 px de folga em volta
  }
  // Vigia: com a ilha fechada e parada, a área que recebe clique é só a pílula. Se algo deixou a área maior
  // (uma animação interrompida, por exemplo), corrige em até 1,5 s: nada da Ilhota pode tapar a tela à toa.
  setInterval(function () {
    if (!aberta && !buscando && !notificando && !avisando && !bandejando && !calendariando && !popAberto && !miniAberta && $('#pede-fixa').hidden && $('#menu-ctx').hidden && $('#dica').hidden && !ilha.classList.contains('escondida') && !ilha.classList.contains('fechando')) { ajustarPilulaSoSeMudou(); medirEnviar(true); }
  }, 1500);
  // WhatsApp e YouTube Music precisam de mais altura
  // 0.17.1: Música e Conversas (sites) abrem mais largos: o menu na esquerda tinha tirado espaço deles
  function larguraAberta() {
    var site = config.aba === 'whatsapp' || config.aba === 'musica';
    return site ? Math.max(960, Math.min(window.innerWidth - 24, 1160)) : 960;
  }
  function aplicarLargura() {
    var l = larguraAberta() + 'px';
    if (ilha.style.getPropertyValue('--larg-aberta') === l) return false;
    ilha.style.setProperty('--larg-aberta', l); return true;
  }
  function alturaAberta() {
    var alta = config.aba === 'whatsapp' || config.aba === 'musica' || config.aba === 'claude';
    var h = alta ? Math.max(580, Math.min(window.innerHeight - 24, 880)) : 580;
    if (barraSai()) return Math.min(alta ? h : 550, Math.max(1, espacoPainel())); // sem o cabeçalho, o painel comum é mais baixo
    return h;
  }
  function ajustarAltura() {
    var h = alturaAberta() + 'px', larg = aberta && aplicarLargura();
    if (aberta && (larg || ilha.style.height !== h)) {
      if (ilha.style.height) marcarAnimando();
      if (barraSai()) { ilha.style.height = h; formaAberta(); }
      else { formaAberta(); ilha.style.height = h; }
    }
  }
  function formaAberta() {
    aplicarLargura();
    // Antes de crescer, já libera o clique na área final (senão o começo da animação "come" cliques).
    if (barraSai() && ilha.classList.contains('aberta')) {
      posicionarCaixaBarra();
      medirEnviar();
    } else enviar({ tipo: 'forma', partes: [parteDe(area(larguraAberta(), alturaAberta()), 34)] });
  }
  ilha.addEventListener('transitionend', function (e) { if (e.target === ilha && (e.propertyName === 'height' || (e.propertyName === 'width' && aberta && !barraSai()))) { medirEnviar(); if (animando) { animando = false; areaSite(); } } });

  // o contorno de foco é para quem anda pelo teclado; depois de um clique ele só atrapalha
  document.addEventListener('keydown', function (e) { if (/^(Tab|Arrow|Home|End)/.test(e.key)) document.documentElement.classList.add('teclado'); }, true);
  document.addEventListener('pointerdown', function () { document.documentElement.classList.remove('teclado'); }, true);

  // ---------- abrir e fechar
  var aberta = false, calendarioDesenho = '', calendariando = false, fecharPainelTimer = null;
  // A classe aberta preserva a geometria/Region até o último quadro do recolhimento da barra.
  function cancelarFechoPainel() {
    clearTimeout(fecharPainelTimer); fecharPainelTimer = null;
    ilha.classList.remove('barra-recolhendo', 'fechando', 'blur-recolhendo');
  }
  function desmontarPainel() {
    cancelarFechoPainel();
    aberta = false; painel.hidden = true;
    ilha.classList.remove('aberta', 'mostrar-parada'); ilha.classList.add('fechada');
    ilha.style.height = '';
    clearTimeout(animTimer); animando = false;
  }
  function ocultarCaixasInativas() {
    // Se a nova caixa abriu durante os 520ms de saída da anterior, não deixa elementos invisíveis roubarem cliques.
    if (!buscando) $('#busca').hidden = true;
    if (!notificando) $('#notifs').hidden = true;
    if (!bandejando) $('#bandeja').hidden = true;
    if (!calendariando) $('#calendario-caixa').hidden = true;
  }
  function prepararCaixa(tipo) {
    clearTimeout(dicaTimer); if (!dica.hidden) esconderDica();
    if (!$('#pede-fixa').hidden) astTirarFixa();
    if (aberta || ilha.classList.contains('aberta') || fecharPainelTimer !== null) { desmontarPainel(); enviar({ tipo: 'site', site: null }); }
    if (buscando && tipo !== 'buscando') fecharBusca(true);
    if (notificando && tipo !== 'notificando') fecharNotifs(true);
    if (bandejando && tipo !== 'bandejando') fecharBandeja(true);
    if (calendariando && tipo !== 'calendariando') fecharCalendario(true);
    if (avisando) tirarToast(true);
    if (lembrando) tirarLembrete(true);
    esconderPop(); fecharMenu(); if (miniAberta) fecharMiniaturas(true);
    ocultarCaixasInativas(); ilha.classList.remove('fechando');
    aplicarLugar();
  }
  // 0.19.1: Compacta — com o painel aberto a ilha mostra a Completa (opção). Em Ajustes > Ilha e Cores
  // ela volta à Compacta, para dar para ver o que está sendo ajustado.
  function completaNoClique() {
    if (!aberta || (config.modelo !== 'compacta' && !notch())) return;
    var ajustando = config.aba === 'personalizar' && ['ilha', 'cores'].indexOf(grupoDaSecao(config.secaoAjustes)) >= 0;
    var quer = notch() ? config.notchClique !== false && notchTemMais() : ajustando ? false : config.cliqueCompleta !== false && barraSai() ? true : mostrandoCompleta;
    if (quer === mostrandoCompleta) return;
    mostrandoCompleta = quer; aplicarPecas(); ilha.style.setProperty('--larg-pilula', larguraPilula());
  }
  function abrir(aba) {
    if (autoEscondida) mostrarAuto();
    // 0.22.7: abre sempre no Início; só a música, os atalhos e os avisos dizem outra aba
    if (!aberta) { aba = aba || 'inicio'; if (aba === 'inicio') { escolhendoFixado = false; tempoAberto = false; } }
    if (aba && config.aba !== aba) { config.aba = aba; confirmando = null; seletorAberto = false; tempoAberto = false; }
    if (miniAberta) fecharMiniaturas(true);
    if (fecharPainelTimer !== null) {
      desmontarPainel(); // uma reabertura não deixa o timer antigo apagar o novo painel
    }
    if (buscando) fecharBusca(true);
    if (calendariando) fecharCalendario(true);
    if (popAberto) { popAberto = false; $('#midia-pop').hidden = true; }
    if (bandejando) fecharBandeja(true);
    if (notificando) fecharNotifs(true);
    if (avisando) tirarToast(true);
    if (lembrando) tirarLembrete(true);
    ocultarCaixasInativas();
    if (!aberta) {
      aplicarLugar(); // a decisão "painel separado ou não" (tela, altura, ajuste) vale para esta abertura
      aberta = true; marcarAnimando(); completaNoClique();
      if (barraSai()) {
        // define a altura final e a posição antes da primeira forma e do primeiro quadro da animação
        ilha.style.height = alturaAberta() + 'px'; painel.hidden = false;
        ilha.classList.add('aberta'); ilha.classList.remove('fechada');
        formaAberta();
      } else {
        formaAberta(); painel.hidden = false;
        requestAnimationFrame(function () {
          if (!aberta) return;
          ilha.style.height = alturaAberta() + 'px'; ilha.classList.add('aberta'); ilha.classList.remove('fechada');
        });
      }
      enviar({ tipo: 'painel', aberto: true });
    }
    desenharAbas(); desenharConteudo(); pedirDados();
    marcarConversaAtualVista(); astAtualizarFixa();
  }
  function fechar() {
    if (bandejando) { fecharBandeja(); return; }
    if (buscando) { fecharBusca(); return; }
    if (notificando) { fecharNotifs(); return; }
    if (calendariando) { fecharCalendario(); return; }
    if (!aberta) return;
    aberta = false; jgCor(); confirmando = null; seletorAberto = false; tempoAberto = false; soltarOlhos(); ilha.classList.remove('mostrar-parada', 'olhos-na-ilha');
    if (cenaTeste) { pararDia(); cenaTeste = ''; pintarCena(); }
    if (mostrandoCompleta && !seguraCompleta && (!ilha.classList.contains('sob-mouse') || !mouseExpande())) { mostrandoCompleta = false; aplicarPecas(); ilha.style.setProperty('--larg-pilula', larguraPilula()); }
    clearTimeout(animTimer); animando = false;
    enviar({ tipo: 'painel', aberto: false }); // esconde WebViews nativos antes da animação
    // Com blur ativo, não revelar um fundo ainda nítido enquanto o painel diminui.
    if (blurVisivel(modeloVisivel(), formato())) ilha.classList.add('blur-recolhendo');
    if (barraSai()) {
      ilha.classList.add('fechando', 'barra-recolhendo');
      medirEnviar(); // conserva painel e faixa durante a volta
      // A faixa da Barra completa já está no tamanho final; prepara o blur atrás do preto agora.
      atualizarBlurBarra(true);
      var reduz = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
      fecharPainelTimer = setTimeout(finalizarFechoPainel, reduz ? 0 : 470);
    } else {
      ilha.classList.add('fechando'); ilha.classList.remove('aberta'); ilha.classList.add('fechada'); ilha.style.height = '';
      fecharPainelTimer = setTimeout(finalizarFechoPainel, 520);
    }
  }
  function finalizarFechoPainel() {
    if (aberta) return;
    desmontarPainel();
    astAtualizarFixa(); medirEnviar();
    // A animação terminou: a geometria real ainda é validada, mas não há uma segunda espera.
    atualizarBlurBarra(true);
  }
  painel.addEventListener('animationend', function (e) {
    if (e.target === painel && ilha.classList.contains('barra-recolhendo') && /^barra-painel-volta/.test(e.animationName)) finalizarFechoPainel();
  });
  // ---------- 0.8: arrastar a ilha pelos olhinhos (eles viram espirais, "enjoados"); dois cliques nos olhos: volta para casa
  var ESPIRAL = (function () {
    // espiral curtinha: duas voltas e pouco
    var fim = 4.4 * Math.PI, d = ''; for (var t = 0; t <= fim; t += .2) { var r = 7.5 * t / fim; d += (d ? 'L' : 'M') + (r * Math.cos(t)).toFixed(2) + ' ' + (r * Math.sin(t)).toFixed(2); }
    return '<svg viewBox="-9 -9 18 18" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" aria-hidden="true"><path d="' + d + '"/></svg>';
  })();
  var olhosPilula = document.querySelector('#pilula .olhos');
  olhosPilula.querySelectorAll('.olho').forEach(function (o) { o.innerHTML = ESPIRAL; });
  var voo = null, acabouDeVoar = false, cliqueOlhos = null;
  function formaVoo() {
    var partes = [parteDe(ilha.getBoundingClientRect(), 26)];
    ['#ima-topo', '#ima-baixo'].forEach(function (sel) { var r = $(sel).getBoundingClientRect(); if (r.width) partes.push(parteDe({ x: r.left, y: r.top, w: r.width, h: r.height }, 24)); });
    enviar({ tipo: 'forma', partes: partes });
  }
  var pilulaEl = $('#pilula');
  // 0.13: segurar em QUALQUER parte da pílula arrasta a ilha (apps, música, bandeja e sino também);
  // clique rápido continua sendo clique. A ordem dos apps só muda no Início.
  pilulaEl.addEventListener('pointerdown', function (e) {
    if (e.button !== 0 || config.semArrastar || !fechadaParada() || autoEscondida || ilha.classList.contains('escondida')) return;
    if (e.target.closest('.rolo-seta, input')) return;
    if (presa()) return; // a barra (e a ilha pequena) fica presa na borda (em cima ou embaixo, nos Ajustes)
    var r = ilha.getBoundingClientRect();
    voo = { sx: e.clientX, sy: e.clientY, cx: r.left + r.width / 2, cy: r.top + r.height / 2, ultX: e.clientX, moveu: false, id: e.pointerId };
    // não segura o mouse ainda: se for só um clique, ele tem que chegar no botão (a 0.8.1 segurava e o clique se perdia)
  });
  document.addEventListener('pointermove', function (e) {
    if (!voo) return;
    if (formato() === 'barra') { soltarVoo(); return; }
    var dx = e.clientX - voo.sx, dy = e.clientY - voo.sy;
    if (!voo.moveu) {
      if (Math.hypot(dx, dy) < 6) return;
      voo.moveu = true; esconderDica(); esconderPop(); fecharMenu();
      try { pilulaEl.setPointerCapture(voo.id); } catch (x) { } // agora sim é arrasto: segura o mouse até soltar
      var r = ilha.getBoundingClientRect();
      document.body.classList.remove('para-cima'); document.body.classList.add('solta', 'arrastando');
      ilha.style.setProperty('--lim', '100000px'); ilha.style.setProperty('--iy', r.top + 'px');
      ilha.classList.add('voando'); olhosPilula.classList.remove('tonto');
      enviar({ tipo: 'topo' });
      // durante o voo a área visível é a tela toda (senão a ilha "some" quando anda mais rápido que a área)
      var k = window.devicePixelRatio || 1;
      enviar({ tipo: 'forma', voo: true, partes: [{ x: 0, y: 0, w: Math.ceil(window.innerWidth * k), h: Math.ceil(window.innerHeight * k), r: 0 }] });
    }
    var W = window.innerWidth, H = window.innerHeight, w2 = ilha.getBoundingClientRect().width / 2;
    var cx = Math.min(Math.max(voo.cx + dx, w2 + 4), W - w2 - 4), cy = Math.min(Math.max(voo.cy + dy, 26), H - 26);
    voo.x = cx; voo.y = cy;
    ilha.style.setProperty('--ix', cx + 'px'); ilha.style.setProperty('--iy', (cy - alturaPilula() / 2) + 'px');
    ilha.style.setProperty('--inclina', Math.max(-4, Math.min(4, (e.clientX - voo.ultX) * .4)) + 'deg'); voo.ultX = e.clientX;
    var meio = Math.abs(cx - W / 2) < 220;
    voo.ima = meio && cy < 90 ? 'topo' : meio && cy > H - 90 ? 'baixo' : null;
    $('#ima-topo').classList.toggle('perto', voo.ima === 'topo'); $('#ima-baixo').classList.toggle('perto', voo.ima === 'baixo');
  });
  function soltarVoo() {
    if (!voo) return;
    var v = voo; voo = null;
    if (!v.moveu) return;
    acabouDeVoar = true; setTimeout(function () { acabouDeVoar = false; }, 0);
    ilha.classList.remove('voando'); document.body.classList.remove('arrastando'); ilha.style.setProperty('--inclina', '0deg');
    $('#ima-topo').classList.remove('perto'); $('#ima-baixo').classList.remove('perto');
    // olhos voltam ao normal, meio tontos: chacoalham para os lados
    olhosPilula.classList.remove('tonto'); void olhosPilula.offsetWidth; olhosPilula.classList.add('tonto');
    setTimeout(function () { olhosPilula.classList.remove('tonto'); }, 900);
    if (formato() === 'barra') { aplicarLugar(); medirEnviar(); return; }
    var atual = lugarAtual();
    pousar(v.ima ? { casa: v.ima, solta: false } : { casa: atual.casa, solta: true, x: v.x / window.innerWidth, y: v.y / window.innerHeight });
  }
  document.addEventListener('pointerup', soltarVoo);
  document.addEventListener('pointercancel', soltarVoo);
  // depois de um arrasto, o "soltar" não pode virar clique em nada (app, música, sino…): este vem antes de todos
  document.addEventListener('click', function (e) { if (acabouDeVoar) { e.stopImmediatePropagation(); e.preventDefault(); } }, true);
  document.addEventListener('auxclick', function (e) { if (acabouDeVoar) { e.stopImmediatePropagation(); e.preventDefault(); } }, true);
  // desliza até o lugar novo com mola; se ela for crescer para cima, anima ancorada no topo e só depois troca a âncora
  function pousar(novo) {
    // Mesmo na barra, escolher a borda nos Ajustes funciona; somente a posição livre é proibida.
    if (presa()) {
      if (!novo.solta) { guardarLugar(novo); aplicarModo(); } else aplicarLugar();
      medirEnviar(); return;
    }
    guardarLugar(novo);
    if (aberta && barraSai()) { modoAplicado = ''; aplicarModo(); medirEnviar(); return; } // com o painel aberto troca de lado direto, sem voo
    var b = baseLugar(), H = window.innerHeight;
    ilha.classList.add('pousando');
    document.body.classList.toggle('solta', !!novo.solta);
    if (b.cima) {
      document.body.classList.remove('para-cima');
      ilha.style.setProperty('--lim', '100000px'); ilha.style.setProperty('--ix', b.cx + 'px'); ilha.style.setProperty('--iy', (H - b.ib - alturaPilula()) + 'px');
    } else aplicarLugar();
    setTimeout(function () { ilha.classList.remove('pousando'); modoAplicado = ''; aplicarModo(); medirEnviar(); }, 470);
  }
  function voltarParaCasa() { var l = lugarAtual(); if (l.solta) pousar({ casa: l.casa, solta: false }); }
  // clique nos olhos: com a ilha solta, espera um instante para ver se é o segundo clique (volta para casa)
  $('#pilula').addEventListener('click', function (e) {
    if (acabouDeVoar) { e.stopImmediatePropagation(); e.preventDefault(); return; }
    if (!e.target.closest('.olhos') || !lugarAtual().solta) return;
    e.stopImmediatePropagation();
    if (cliqueOlhos) { clearTimeout(cliqueOlhos); cliqueOlhos = null; voltarParaCasa(); return; }
    cliqueOlhos = setTimeout(function () { cliqueOlhos = null; abrir(); }, 280);
  }, true);
  window.addEventListener('resize', function () { aplicarLugar(); });

  // ---------- 0.14: mouse em cima da Compacta mostra a Completa; tirando o mouse, volta
  var completaTimer = null;
  var cresceTimer = null, cresceAte = 0, cresceuEm = null, mouseAqui = null; // cresceuEm: onde e quando a ilha pequena cresceu debaixo do mouse
  document.addEventListener('mousemove', function (e) {
    mouseAqui = { x: e.clientX, y: e.clientY }; if (!cresceuEm) return;
    var d = Math.hypot(e.clientX - cresceuEm.x, e.clientY - cresceuEm.y);
    if (d > 60 || d > 12 && Date.now() - cresceuEm.t > 900) cresceuEm = null; // foi escolher um ícone
  }, true);
  document.addEventListener('click', function (e) {
    if (cresceuEm && Date.now() - cresceuEm.t > 2000) cresceuEm = null;
    if (!cresceuEm || !notch() || e.button || !e.target.closest('#pilula')) return;
    cresceuEm = null; e.preventDefault(); e.stopImmediatePropagation(); if (aberta) fechar(); else abrir(); // a pessoa clicou na ilha pequena, não no app que apareceu no lugar
  }, true);
  function trocarVisivel(completa) {
    if (mostrandoCompleta === completa) return;
    var k = window.devicePixelRatio || 1, r0 = ilha.getBoundingClientRect();
    // a ilha pequena cresce primeiro e as peças chegam depois (antes elas nasciam cortadas na borda)
    clearTimeout(cresceTimer); ilha.classList.toggle('crescendo', completa && notch());
    cresceAte = performance.now() + 500; cresceTimer = setTimeout(function () { ilha.classList.remove('crescendo'); }, 480);
    var ondeMouse = mouseAqui || ultimoPonteiro; cresceuEm = completa && notch() && ondeMouse ? { x: ondeMouse.x, y: ondeMouse.y, t: Date.now() } : null;
    mostrandoCompleta = completa; aplicarPecas();
    var w = parseFloat(larguraPilula()), a = area(w, alturaPilula());
    ilha.style.setProperty('--larg-pilula', w + 'px');
    // durante a mola a área de clique cobre o tamanho de antes e o de depois (nada some no meio)
    var x1 = Math.min(r0.left, a.x) - 8, y1 = Math.min(r0.top, a.y) - 4, x2 = Math.max(r0.right, a.x + a.w) + 8, y2 = Math.max(r0.bottom, a.y + a.h) + 4;
    enviar({ tipo: 'forma', partes: [{ x: Math.floor(x1 * k), y: Math.floor(y1 * k), w: Math.ceil((x2 - x1) * k), h: Math.ceil((y2 - y1) * k), r: 22 * k }] });
    setTimeout(function () { if (fechadaParada()) medirEnviar(); }, 520);
  }
  // 0.14.3: "mouse em cima" também vem da posição real do mouse (o programa manda): saindo da pílula para a área
  // reservada a página às vezes não recebia o "saiu" e a ilha ficava como se o mouse continuasse em cima
  function entrouNaIlha() {
    ilha.classList.add('sob-mouse');
    clearTimeout(completaTimer);
    if (!mouseExpande()) return;
    // a ilha pequena espera um instante: passar o mouse no topo (abas do navegador) não faz ela pular na frente
    completaTimer = setTimeout(function () { if (ilha.classList.contains('sob-mouse') && fechadaParada() && !voo && !autoEscondida) trocarVisivel(true); }, notch() ? 180 : 0);
  }
  function mouseSobreIlha(p) {
    if (!p) return false;
    var r = ilha.getBoundingClientRect();
    return p.x >= r.left - 2 && p.x <= r.right + 2 && p.y >= r.top - 2 && p.y <= r.bottom + 2;
  }
  function conferirMouseNaIlha() {
    var dentro = mouseSobreIlha(ultimoPonteiro);
    if (dentro === ilha.classList.contains('sob-mouse')) return;
    if (dentro) entrouNaIlha(); else saiuDaIlha();
  }
  ilha.addEventListener('mouseenter', entrouNaIlha);
  ilha.addEventListener('mouseleave', saiuDaIlha);
  function saiuDaIlha() {
    ilha.classList.remove('sob-mouse');
    clearTimeout(completaTimer);
    if (!mostrandoCompleta) return;
    completaTimer = setTimeout(function voltar() {
      // com menu, miniaturas ou a janelinha da música abertos, espera (são parte da ilha)
      if (!fechadaParada() || voo || !$('#menu-ctx').hidden || miniAberta || popAberto) { completaTimer = setTimeout(voltar, 400); return; }
      if (mouseSobreIlha(ultimoPonteiro)) { ilha.classList.add('sob-mouse'); return; } // voltou para cima
      trocarVisivel(false);
    }, 350);
  }

  document.addEventListener('click', function (e) {
    if (aberta && barraSai() && e.target.closest('#pilula') &&
        !e.target.closest('button, a, input, [data-item], [data-atalho-sub], #pilula-midia, #apps, #bandeja-btn, #sino, #flut-btn, #desktop-btn')) {
      e.preventDefault(); e.stopImmediatePropagation(); fechar();
    }
  }, true);
  // ---------- pílula: olhinhos/hora/data abrem a ilha; ícones do meio são as janelas abertas
  var janelasAbertas = [];
  $('#pilula').addEventListener('click', function (e) {
    if (e.target.closest('[data-item]')) return; // apps: tratados juntos com os do Início (mais abaixo)
    var at = e.target.closest('[data-atalho-sub]');
    if (at) { e.stopPropagation(); abrirAtalhoSub(at.dataset.atalhoSub); return; }
    if (e.target.closest('#pilula-midia') && !e.target.closest('[data-pm]')) { abrirMusicaPelaPilula(); return; }
    if ((formato() === 'barra' || buscando) && e.target.closest('[data-peca="olhos"]')) { if (buscando) fecharBusca(); else abrirBusca(); return; } // na barra os olhinhos são a pesquisa, como o botão do Windows
    if (formato() === 'barra' && e.target.closest('[data-peca="data"]')) { if (calendariando) fecharCalendario(); else abrirCalendario(); return; }
    if (e.target.closest('[data-abrir]')) { if (aberta && barraSai()) fechar(); else abrir(); return; }
    // qualquer outro ponto da pílula que não seja app, música, bandeja ou sino também abre
    if (!e.target.closest('[data-item], .rolo-seta, input, #pilula-midia, #bandeja-btn, #flut-btn, #sino, button, a')) abrir();
  });
  function desenharApps() {
    $('#apps-lista').innerHTML = itensBarra('pilula').map(function (it) { return itemHtml(it, 'app-aberto'); }).join('');
    ajustarPilula();
    atualizarRolo($('#apps')); setTimeout(function () { atualizarRolo($('#apps')); }, 500); // depois que a pílula termina de crescer
  }

  // ---------- Barra de apps (pílula e Início): fixados primeiro, depois os abertos que não estão fixados
  // config.fixados = [{ id, nome, inicio, pilula }] — dá para fixar no Início, na ilha fechada, ou nos dois
  function fixados() {
    var f = config.fixados || [];
    f = f.filter(function (x, i) { if (/\\ilhota\.exe$/i.test(x.id) || /^(surdin\.)?ilhota$/i.test(x.id)) { x.id = 'Ilhota.Arquivos'; x.nome = 'Arquivos'; } return f.findIndex(function (y) { return y.id === x.id; }) === i; }); // 0.28.2: o nosso explorador era fixado como se fosse a própria Ilhota
    f.forEach(function (x) { if (x.inicio === undefined && x.pilula === undefined) x.inicio = true; }); // fixados antigos (0.7.4): no Início
    return f;
  }
  // janela → app da lista do Iniciar: pelo id do app da Store, depois pelo .exe, por último pelo nome
  function idDaJanela(j) {
    if (j._id !== undefined) return j._id;
    var ap = null;
    if (j.aumid) { var am = j.aumid.toLowerCase(); ap = indiceApps.filter(function (a) { return a.id.toLowerCase() === am; })[0]; }
    // Explorador de Arquivos: a janela é do explorer.exe, que não tem o id da lista do Iniciar
    if (!ap && j.exe && /\\explorer\.exe$/i.test(j.exe)) ap = indiceApps.filter(function (a) { return /^microsoft\.windows\.explorer$/i.test(a.id); })[0];
    if (!ap && j.exe) { var ex = j.exe.toLowerCase().split('\\').pop(); ap = indiceApps.filter(function (a) { return a.id.toLowerCase().split('\\').pop() === ex; })[0]; }
    if (!ap) ap = appDoIndice(j.app);
    if (indiceApps.length) j._id = ap ? ap.id : null;
    return ap ? ap.id : null;
  }
  function itensBarra(onde) {
    var lista = [], usadas = {};
    fixados().filter(function (f) { return f[onde]; }).forEach(function (f) {
      var js = janelasAbertas.filter(function (j) { return idDaJanela(j) === f.id; });
      js.forEach(function (j) { usadas[j.id] = 1; });
      var ap = indiceApps.filter(function (a) { return a.id === f.id; })[0];
      lista.push({ fixo: true, id: f.id, nome: f.nome, icone: (js[0] && js[0].icone) || (ap && ap.icone) || '', janelas: js });
    });
    // abertos que não estão fixados: as janelas do mesmo programa viram um ícone só (como no Windows)
    var grupos = {};
    janelasAbertas.forEach(function (j) {
      if (usadas[j.id]) return;
      var chave = (j.exe || j.app || j.id).toLowerCase();
      if (grupos[chave]) { grupos[chave].janelas.push(j); return; }
      grupos[chave] = { fixo: false, id: idDaJanela(j), nome: j.app || j.titulo, icone: j.icone, janelas: [j] };
      lista.push(grupos[chave]);
    });
    lista.forEach(function (it) { if (!it.fixo && it.janelas.length === 1) { var j = it.janelas[0]; it.nome = j.titulo + (j.app && j.titulo.indexOf(j.app) < 0 ? ' · ' + j.app : ''); } });
    return lista;
  }
  function itemHtml(it, classe) {
    var j = it.janelas[0], frente = it.janelas.some(function (x) { return x.frente && !x.min; }), min = j && it.janelas.every(function (x) { return x.min; });
    var estado = frente ? 'em primeiro plano' : min ? 'minimizado' : j ? 'aberto' : 'não aberto';
    return '<button class="' + classe + (j ? ' aberto' : ' fechado') + (it.janelas.length > 1 ? ' varias' : '') + (frente ? ' frente' : '') + (min ? ' min' : '') + '" data-item' + (it.fixo ? ' data-fixo' : '') + ' data-qtd="' + it.janelas.length + '" data-janelas="' + esc(it.janelas.map(function (x) { return x.id; }).join(',')) + '" data-janela="' + (j ? esc(j.id) : '') + '" data-app="' + esc(it.id || '') + '" data-exe="' + esc(j && j.exe ? j.exe : /\.exe$/i.test(it.id || '') ? it.id : '') + '" data-nome="' + esc(it.nome) + '"' +
      ' aria-label="' + esc(it.nome + ' · ' + estado) + '" data-dica="' + esc(it.nome) + '"' + (it.icone ? ' style="background-image:url(' + it.icone + ');--ic:url(' + it.icone + ')"' : '') + '>' +
      (it.icone ? '' : '<span class="sem-icone">' + svg('app', 18) + '</span>') + (it.janelas.length > 1 ? '<b class="qtd-janelas">' + it.janelas.length + '</b>' : '') + '</button>';
  }
  document.addEventListener('click', function (e) {
    var b = e.target.closest('[data-item]'); if (!b) return;
    e.stopPropagation();
    if (ignorarClique) return; // acabou de arrastar
    var ids = (b.dataset.janelas || '').split(',').filter(Boolean);
    if (ids.length > 1) {
      if (miniAberta && (miniAberta === b || (miniAberta.dataset.janelas === b.dataset.janelas && !miniAberta.isConnected))) { fecharMiniaturas(); return; }
      // 0.19.2: o painel continua aberto e a lista aparece por cima dele. Só Música e Conversas fecham:
      // os sites são janelas próprias e tapariam a lista.
      if (aberta && barraSai() && b.closest('#pilula') && (config.aba === 'musica' || config.aba === 'whatsapp')) { seguraCompleta = true; fechar(); seguraCompleta = false; }
      else if (!aberta && (buscando || notificando || bandejando || calendariando)) fechar();
      mostrarMiniaturas(b, ids); return;
    }
    if (b.dataset.janela || b.dataset.app) {
      if (miniAberta) fecharMiniaturas(true);
      if (aberta || ((formato() === 'barra' || barraSai()) && (buscando || notificando || bandejando || calendariando))) fechar();
      if (b.dataset.janela) enviar({ tipo: 'janela', acao: 'alternar', id: b.dataset.janela });
      else enviar({ tipo: 'abrirApp', id: b.dataset.app });
    }
  }, true);
  document.addEventListener('auxclick', function (e) {
    var b = e.target.closest('[data-item]');
    if (b && e.button === 1 && b.dataset.janela) { e.preventDefault(); enviar({ tipo: 'janela', acao: 'fechar', id: b.dataset.janela }); }
  });

  // Arrastar um fixado para mudar a ordem (como na barra do Windows): o app segue o mouse e os outros deslizam
  var arrasto = null, ignorarClique = false;
  function posicoes(lista) { var m = new Map(); lista.querySelectorAll('[data-item]').forEach(function (x) { m.set(x, x.getBoundingClientRect().left); }); return m; }
  function deslizar(lista, antes, exceto) {
    lista.querySelectorAll('[data-item]').forEach(function (x) {
      if (x === exceto || !antes.has(x)) return;
      var d = antes.get(x) - x.getBoundingClientRect().left; if (!d) return;
      x.style.transition = 'none'; x.style.transform = 'translateX(' + d + 'px)';
      requestAnimationFrame(function () { x.style.transition = 'transform .22s cubic-bezier(.3,1.1,.4,1)'; x.style.transform = ''; });
    });
  }
  document.addEventListener('pointerdown', function (e) {
    var b = e.target.closest('[data-item][data-fixo]'); if (!b || e.button !== 0) return;
    if (b.closest('#pilula')) return; // 0.13: na ilha fechada, segurar arrasta a ilha; a ordem muda só no Início
    arrasto = { el: b, lista: b.parentElement, x0: e.clientX, ativo: false };
  });
  document.addEventListener('pointermove', function (e) {
    if (!arrasto) return;
    var a = arrasto;
    if (!a.ativo) {
      if (Math.abs(e.clientX - a.x0) < 6) return;
      a.ativo = true; a.el.classList.add('arrastando'); $('#dica').hidden = true;
      a.base = a.el.getBoundingClientRect().left; // onde o app estava; o resto é o deslocamento do mouse
    }
    var irmaos = Array.prototype.filter.call(a.lista.querySelectorAll('[data-item][data-fixo]'), function (x) { return x !== a.el; });
    var meio = a.base + (e.clientX - a.x0) + a.el.offsetWidth / 2, alvo = null;
    for (var i = 0; i < irmaos.length; i++) { var r = irmaos[i].getBoundingClientRect(); if (meio < r.left + r.width / 2) { alvo = irmaos[i]; break; } }
    var depoisUltimo = !alvo && irmaos.length ? irmaos[irmaos.length - 1].nextSibling : null;
    var muda = alvo ? a.el.nextSibling !== alvo && a.el !== alvo : (irmaos.length && a.el.previousSibling !== irmaos[irmaos.length - 1]);
    if (muda) {
      var antes = posicoes(a.lista), velho = a.el.getBoundingClientRect().left;
      a.el.style.transform = '';
      if (alvo) a.lista.insertBefore(a.el, alvo); else a.lista.insertBefore(a.el, depoisUltimo);
      var novo = a.el.getBoundingClientRect().left;
      a.base += 0; a.x0 += 0; a.desvio = (a.desvio || 0) + (novo - velho); // o lugar do app mudou: compensa
      deslizar(a.lista, antes, a.el);
    }
    var slot = a.el.getBoundingClientRect().left - (parseFloat((a.el.style.transform.match(/-?[\d.]+/) || [0])[0]) || 0);
    // o app só anda entre o primeiro e o último fixado e dentro da fileira (fora disso ele sumia atrás da borda)
    var fixosTodos = a.lista.querySelectorAll('[data-item][data-fixo]'), lr = a.lista.getBoundingClientRect();
    function esq(x) { return x === a.el ? slot : x.getBoundingClientRect().left; }
    var minX = Math.max(esq(fixosTodos[0]), lr.left), maxX = Math.min(esq(fixosTodos[fixosTodos.length - 1]), lr.right - a.el.offsetWidth);
    var alvoX = Math.min(Math.max(a.base + (e.clientX - a.x0), minX), Math.max(maxX, minX));
    a.el.style.transition = 'none';
    a.el.style.transform = 'translateX(' + (alvoX - slot) + 'px) scale(1.08)';
  });
  document.addEventListener('pointerup', function () {
    if (!arrasto) return;
    var a = arrasto; arrasto = null;
    if (!a.ativo) return;
    a.el.classList.remove('arrastando');
    a.el.style.transition = 'transform .22s cubic-bezier(.3,1.1,.4,1)'; a.el.style.transform = ''; // encaixa no lugar
    ignorarClique = true; setTimeout(function () { ignorarClique = false; }, 50);
    var onde = a.lista.id === 'apps-lista' ? 'pilula' : 'inicio';
    var ordem = Array.prototype.map.call(a.lista.querySelectorAll('[data-item][data-fixo]'), function (x) { return x.dataset.app; });
    var f = fixados(), vagas = [], deste = [];
    f.forEach(function (x, i) { if (x[onde]) { vagas.push(i); deste.push(x); } });
    deste.sort(function (p, q) { return ordem.indexOf(p.id) - ordem.indexOf(q.id); });
    vagas.forEach(function (v, i) { f[v] = deste[i]; });
    config.fixados = f; salvar();
    setTimeout(function () { desenharApps(); desenharAppsInicio(); }, 240);
  });

  // Botão direito: menu nosso (fixar no Início / na ilha fechada, fechar)
  var menuAlvo = null;
  document.addEventListener('contextmenu', function (e) {
    var b = e.target.closest('[data-item]');
    e.preventDefault();
    if (e.target.closest('#dock-lixeira')) { menuLixeira(); return; }
    var rb = e.target.closest('[data-res]');
    if (!b && rb && buscando) {
      var x = resultados[+rb.dataset.res];
      if (x && (x.tipo === 'app' || x.tipo === 'janela')) {
        var ap = x.tipo === 'app' ? { id: x.id } : (appDoIndice(x.sub) || {});
        abrirMenu({ app: ap.id || '', nome: x.nome, janela: x.tipo === 'janela' ? x.id : '' }, e.clientX, e.clientY);
        return;
      }
    }
    if (!b) { fecharMenu(); return; }
    abrirMenu(b, e.clientX, e.clientY);
  });
  function abrirMenu(b, x, y) {
    if (!menuRepetindo) { esconderPop(); if (miniAberta) fecharMiniaturas(true); esconderDica(); }
    menuAlvo = b.dataset ? { app: b.dataset.app, nome: b.dataset.nome, janela: b.dataset.janela, janelas: b.dataset.janelas, exe: b.dataset.exe } : b;
    menuOnde = { b: b, x: x, y: y };
    var f = fixados().filter(function (z) { return z.id === menuAlvo.app; })[0] || {};
    var m = $('#menu-ctx'), linhas = '';
    if (menuAlvo.app) linhas +=
      '<button class="mc-item" data-menu="inicio" role="menuitemcheckbox" aria-checked="' + !!f.inicio + '"><i class="mc-marca">' + (f.inicio ? svg('ok', 13) : '') + '</i>Fixar no Início</button>' +
      '<button class="mc-item" data-menu="pilula" role="menuitemcheckbox" aria-checked="' + !!f.pilula + '"><i class="mc-marca">' + (f.pilula ? svg('ok', 13) : '') + '</i>Fixar na ilha fechada</button>';
    else linhas += '<span class="mc-nota">Este app não está na lista do Iniciar, então não dá para fixar.</span>';
    if (menuAlvo.app) linhas = '<button class="mc-item" data-menu="nova" role="menuitem"><i class="mc-marca">' + svg('mais', 12) + '</i>' + (menuAlvo.janela ? 'Abrir outra janela' : 'Abrir') + '</button><i class="mc-sep"></i>' + linhas;
    var qtd = (menuAlvo.janelas || '').split(',').filter(Boolean).length;
    if (menuAlvo.janela) linhas += '<i class="mc-sep"></i>' + (qtd > 1 ? '<button class="mc-item" data-menu="fecharTodas" role="menuitem"><i class="mc-marca">' + svg('x', 12) + '</i>Fechar as ' + qtd + ' janelas</button>' :
      '<button class="mc-item" data-menu="fechar" role="menuitem"><i class="mc-marca">' + svg('x', 12) + '</i>Fechar a janela</button>');
    // tarefas e listas do próprio app (jump list do Windows), em cima
    // app fixado sem janela aberta: a ilha descobre o programa pelo id da lista do Iniciar
    var chaveS = menuAlvo.exe ? menuAlvo.exe : menuAlvo.app ? 'app:' + menuAlvo.app : '', ex = chaveS.split('\\').pop().toLowerCase(), sl = ex && saltosCache[ex];
    if (ex && !menuRepetindo) enviar({ tipo: 'saltos', exe: menuAlvo.exe || '', app: menuAlvo.app || '', janela: menuAlvo.janela || '' });
    if (sl && sl.length) linhas = sl.map(function (c) { return '<span class="mc-cat">' + esc(c.categoria) + '</span>' + c.itens.map(function (x) { return '<button class="mc-item" data-salto="' + esc(x.id) + '" role="menuitem">' + (x.icone && /^data:image\//.test(x.icone) ? '<i class="mc-ic" style="background-image:url(' + x.icone + ')"></i>' : '<i class="mc-marca">' + svg('dir', 12) + '</i>') + esc(x.titulo) + '</button>'; }).join(''); }).join('') + '<i class="mc-sep"></i>' + linhas;
    m.innerHTML = '<b class="mc-titulo">' + esc(menuAlvo.nome.split(' · ')[0]) + '</b>' + linhas;
    m.hidden = false;
    if (naDock(b)) { menuNaDock(b); return; }
    var dentro = aberta || buscando, r = m.getBoundingClientRect(), lim = dentro ? (caixaBarraAberta() ? document.querySelector(CAIXAS[caixaBarraAberta()][0]).getBoundingClientRect() : ilha.getBoundingClientRect()) : { left: 0, right: window.innerWidth, bottom: window.innerHeight };
    // 0.22.6: ícone da ilha com o painel separado aberto: o menu desce do lado de fora da ilha, como com ela fechada
    var daIlha = dentro && barraSai() && !!(b.closest && b.closest('#pilula'));
    if (daIlha) lim = { left: 0, right: window.innerWidth, bottom: window.innerHeight };
    var px = Math.min(Math.max(x, lim.left + 8), lim.right - r.width - 8), py = dentro && !daIlha ? y + 6 : paraCima() ? ilha.getBoundingClientRect().top - r.height - 8 : ilha.getBoundingClientRect().bottom + 8; // fechada: do lado de fora da pílula (abaixo, ou acima se ela mora embaixo)
    if (dentro && py + r.height > lim.bottom - 8) py = y - r.height - 6; // dentro do painel aberto / da busca
    // não sai da tela; se passar do painel (busca com poucos resultados), a área de clique cresce junto (medirEnviar)
    if (dentro) { if (py < 8) py = Math.min(y + 6, window.innerHeight - r.height - 8); if (py < 8) py = 8; }
    m.style.left = px + 'px'; m.style.top = py + 'px';
    if (dentro) medirEnviar();
    if (!dentro) {
      var k = window.devicePixelRatio || 1, i = ilha.getBoundingClientRect(), d = m.getBoundingClientRect(), raio = parseFloat(getComputedStyle(ilha).borderTopLeftRadius) || 0;
      enviar({ tipo: 'forma', partes: [
        { x: Math.floor(i.left * k), y: Math.floor(i.top * k), w: Math.ceil(i.width * k), h: Math.ceil(i.height * k), r: raio * k },
        { x: Math.floor(d.left * k), y: Math.floor(d.top * k), w: Math.ceil(d.width * k), h: Math.ceil(d.height * k), r: 14 * k }] });
      enviar({ tipo: 'painel', aberto: true }); // para clicar fora fechar o menu
      menuSegurando = true;
    }
  }
  var menuSegurando = false, menuOnde = null, menuRepetindo = false, saltosCache = {};
  function receberSaltos(d) {
    var ex = (d.chave || d.exe || '').split('\\').pop().toLowerCase(), antes = JSON.stringify(saltosCache[ex] || []);
    saltosCache[ex] = d.listas || [];
    var meu = menuAlvo ? (menuAlvo.exe ? menuAlvo.exe : menuAlvo.app ? 'app:' + menuAlvo.app : '') : '';
    if (!$('#menu-ctx').hidden && menuAlvo && meu.split('\\').pop().toLowerCase() === ex && antes !== JSON.stringify(saltosCache[ex]) && menuOnde) {
      menuRepetindo = true; try { abrirMenu(menuOnde.b, menuOnde.x, menuOnde.y); } finally { menuRepetindo = false; }
    }
  }
  function fecharMenu() {
    if ($('#menu-ctx').hidden) return;
    $('#menu-ctx').hidden = true; menuAlvo = null;
    if (menuSegurando) { menuSegurando = false; enviar({ tipo: 'painel', aberto: false }); if (fechadaParada()) medirEnviar(); }
    else if (aberta || buscando) medirEnviar(); // devolve o clique onde o menu saía para fora do painel
  }
  $('#menu-ctx').addEventListener('click', function (e) {
    var b = e.target.closest('[data-menu], [data-salto]'); if (!b || !menuAlvo) return;
    if (b.dataset.salto) { enviar({ tipo: 'saltoAbrir', id: b.dataset.salto }); if (aberta) fechar(); fecharMenu(); return; }
    var acao = b.dataset.menu;
    if (menuAlvo.lixo) { dockCliqueMenu(acao); return; }
    if (acao === 'fechar') enviar({ tipo: 'janela', acao: 'fechar', id: menuAlvo.janela });
    else if (acao === 'fecharTodas') (menuAlvo.janelas || '').split(',').filter(Boolean).forEach(function (id) { enviar({ tipo: 'janela', acao: 'fechar', id: id }); });
    else if (acao === 'nova') { enviar({ tipo: 'abrirApp', id: menuAlvo.app }); if (aberta) fechar(); if (buscando) fecharBusca(); }
    else {
      var f = fixados(), item = f.filter(function (z) { return z.id === menuAlvo.app; })[0];
      if (!item) { item = { id: menuAlvo.app, nome: (indiceApps.filter(function (a) { return a.id === menuAlvo.app; })[0] || {}).nome || menuAlvo.nome, inicio: false, pilula: false }; f.push(item); config.fixados = f; }
      item[acao] = !item[acao];
      if (!item.inicio && !item.pilula) config.fixados = f.filter(function (z) { return z !== item; });
      salvar(); desenharApps(); desenharAppsInicio();
    }
    fecharMenu();
  });
  document.addEventListener('mousedown', function (e) { if (!e.target.closest('#menu-ctx')) fecharMenu(); }, true);
  window.addEventListener('blur', function () { setTimeout(function () { if (!document.hasFocus()) fecharMenu(); }, 120); });
  // Esc com o menu aberto fecha só o menu (não a ilha)
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && !$('#menu-ctx').hidden) { fecharMenu(); e.stopImmediatePropagation(); e.preventDefault(); } }, true);

  // Rolagem com setas (muitos apps): as setas aparecem nas pontas com o mouse em cima; a rodinha também rola
  function atualizarRolo(rolo) {
    if (!rolo) return;
    var l = rolo.querySelector('.rolo-lista'); if (!l) return;
    rolo.classList.toggle('tem-esq', l.scrollLeft > 2);
    rolo.classList.toggle('tem-dir', l.scrollLeft + l.clientWidth < l.scrollWidth - 2);
    if (!rolo.querySelector('.rolo-seta')) rolo.insertAdjacentHTML('beforeend',
      '<button class="rolo-seta esq" data-rolo="-1" aria-label="Ver os anteriores">' + svg('anterior2', 14) + '</button><button class="rolo-seta dir" data-rolo="1" aria-label="Ver mais">' + svg('proxima2', 14) + '</button>');
  }
  document.addEventListener('click', function (e) {
    var s2 = e.target.closest('[data-rolo]'); if (!s2) return;
    e.stopPropagation();
    var rolo = s2.closest('.rolo'), l = rolo.querySelector('.rolo-lista');
    l.scrollBy({ left: +s2.dataset.rolo * l.clientWidth * 0.8, behavior: 'smooth' });
    setTimeout(function () { atualizarRolo(rolo); }, 350);
  }, true);
  document.addEventListener('wheel', function (e) {
    var rolo = e.target.closest('.rolo'); if (!rolo) return;
    var l = rolo.querySelector('.rolo-lista'); if (l.scrollWidth <= l.clientWidth) return;
    e.preventDefault(); l.scrollLeft += e.deltaY || e.deltaX; atualizarRolo(rolo);
  }, { passive: false });

  // Confere a largura da pílula (se algo apareceu ou sumiu com a ilha aberta, ela ficava com a largura errada)
  function ajustarPilulaSoSeMudou() {
    var antes = ilha.style.getPropertyValue('--larg-pilula');
    var w = larguraPilula();
    if (antes !== w) { ilha.style.setProperty('--larg-pilula', w); setTimeout(medirEnviar, 480); }
  }
  function larguraPilula() {
    // 0.14: soma exata das peças à vista + o espaço entre elas + as bordas (sem largura mínima: a pessoa monta como quiser)
    var m = modeloVisivel(), w = 0, n = 0, temApps = false;
    Array.prototype.forEach.call($('#pilula').children, function (x) {
      if (x.hidden || x.classList.contains('peca-off')) return;
      var cs = getComputedStyle(x); if (cs.display === 'none' || x.classList.contains('esp-barra')) return;
      if (x.dataset.peca === 'apps') { temApps = true; return; }
      w += x.offsetWidth; n++;
    });
    // 0.16.3: os apps cabem no que sobra da tela (nunca passam da borda); na Barra completa usam a largura toda
    medirDock();
    if (temApps) {
      var passo = m.ico + 4, livre = window.innerWidth - (formato() === 'barra' ? 40 : 60) - w - 6 * n - 20;
      var cab = Math.max(passo, formato() === 'barra' ? livre : Math.min(m.max * passo, livre));
      $('#apps-lista').style.maxWidth = Math.floor(cab / passo) * passo + 3 + 'px';
      var lw = Math.min($('#apps-lista').scrollWidth, Math.floor(cab / passo) * passo);
      if (lw) { w += lw; n++; }
    }
    if (formato() === 'barra') { ilha.classList.remove('so-olhos'); requestAnimationFrame(centralizarBarra); return window.innerWidth + 'px'; } // a barra ocupa a largura toda
    var soOlhos = n <= 1; // só os olhinhos: a ilha vira uma bolinha
    ilha.classList.toggle('so-olhos', soOlhos);
    if (soOlhos) return (notch() && !mostrandoCompleta ? 58 : m.alt) + 'px';
    return Math.ceil(w + 6 * (n - 1) + 20) + 'px';
  }
  // o grupo do meio fica exatamente no centro da tela: o espaço da esquerda cresce ou encolhe o quanto precisar
  function centralizarBarra() {
    if (formato() !== 'barra') return;
    var esp = $('#esp-e'), pecas = Array.prototype.filter.call($('#pilula').children, function (x) {
      var o = parseFloat(x.style.getPropertyValue('--o')); return o > 100 && o < 300 && !x.hidden && !x.classList.contains('peca-off') && getComputedStyle(x).display !== 'none';
    });
    if (!pecas.length) return;
    var ini = Math.min.apply(null, pecas.map(function (x) { return x.offsetLeft; })), fim = Math.max.apply(null, pecas.map(function (x) { return x.offsetLeft + x.offsetWidth; }));
    var atual = parseFloat(esp.style.width) || 0, falta = window.innerWidth / 2 - (ini + fim) / 2;
    var novo = Math.max(0, atual + falta);
    if (Math.abs(novo - atual) > .5) esp.style.width = novo + 'px';
  }
  window.addEventListener('resize', function () { requestAnimationFrame(centralizarBarra); });
  function ajustarPilula() {
    // largura exata (sem sobra: a sobra ia parar entre os apps e a mídia e o espaço ficava desigual)
    ilha.style.setProperty('--larg-pilula', larguraPilula()); posicaoGradMidia();
    if (fechadaParada()) setTimeout(medirEnviar, 480);
  }
  // Recolher: a seta ou qualquer ponto do cabeçalho (sem indicador, de propósito)
  document.querySelector('#painel .topo').addEventListener('click', function () { fechar(); });
  document.addEventListener('keydown', function (e) {
    if (e.key !== 'Escape') return;
    fechar();
    // 0.16.3: o elemento clicado (ex.: a hora) não fica marcado com o retângulo de foco depois do Esc
    var a = document.activeElement; if (a && a !== document.body && ilha.contains(a) && !aberta) a.blur();
  });

  // ---------- abas
  function desenharAbas() {
    if (!abaLigada(config.aba)) config.aba = 'inicio';
    var porId = {}; ABAS.forEach(function (a) { porId[a[0]] = a; });
    $('#abas').innerHTML = abasOrdenadas().map(function (id) { return porId[id]; }).filter(function (a) { return a && abaLigada(a[0]); }).map(function (a) {
      return '<button class="aba' + (a[0] === config.aba ? ' ativa' : '') + '" data-aba="' + a[0] + '" aria-label="' + a[2] + '" data-dica="' + a[2] + '"' + (a[0] === config.aba ? ' aria-current="page"' : '') + '>' + svg(a[1], 19, a[0] === config.aba) + (a[0] === 'personalizar' && estadoAtualizacao.estado === 'pronta' ? '<i class="ponto" aria-hidden="true"></i>' : '') + '</button>';
    }).join('');
  }
  $('#abas').addEventListener('click', function (e) {
    var b = e.target.closest('[data-aba]'); if (!b) return;
    if (diaTimer) pararDia();
    config.aba = b.dataset.aba; confirmando = null; seletorAberto = false; salvar(); desenharAbas(); desenharConteudo(); pedirDados(); marcarConversaAtualVista();
  });

  // ---------- telas
  var confirmando = null, relogioLigado = false;
  // 0.14.2: a rolagem fica onde estava ao clicar em algo, e volta ao mesmo ponto quando você sai de uma página e volta
  var rolagens = {}, rolagemChave = '';
  function chaveRolagem() { return config.aba + '|' + (config.aba === 'personalizar' ? config.secaoAjustes || '' : config.aba === 'prateleira' ? config.pratSub || '' : config.aba === 'pc' ? config.pcSub || '' : ''); }
  function guardarRolagem() {
    if (!rolagemChave) return;
    var l = []; conteudo.querySelectorAll('*').forEach(function (el) { if (el.scrollHeight > el.clientHeight + 2 && /auto|scroll/.test(getComputedStyle(el).overflowY)) l.push(el.scrollTop); });
    rolagens[rolagemChave] = l;
  }
  function devolverRolagem() {
    var l = rolagens[rolagemChave]; if (!l) return;
    var i = 0; conteudo.querySelectorAll('*').forEach(function (el) { if (i < l.length && el.scrollHeight > el.clientHeight + 2 && /auto|scroll/.test(getComputedStyle(el).overflowY)) { if (l[i]) el.scrollTop = l[i]; i++; } });
  }
  function desenharConteudo() {
    guardarRolagem(); rolagemChave = chaveRolagem();
    desenharConteudoJa();
    ilha.classList.toggle('mostrar-parada', aberta && barraSai() && config.aba === 'personalizar' && config.secaoAjustes === 'cores');
    devolverRolagem();
  }
  function desenharConteudoJa() {
    completaNoClique();
    var a = config.aba;
    ajustarAltura();
    pintarCena();
    if (a === 'inicio') { conteudo.innerHTML = telaInicio(); ligarDeslizantes(); atualizarRolo(document.getElementById('rolo-inicio')); }
    else if (a === 'personalizar') { conteudo.innerHTML = telaPersonalizar(); if (seletorAberto) ligarSeletor(); ligarDeslizantes(); atualizarPrevia(); astLigarAjustes(); }
    else if (a === 'energia') conteudo.innerHTML = telaEnergia();
    else if (a === 'jogos') conteudo.innerHTML = telaJogos();
    else if (a === 'controles') { conteudo.innerHTML = telaControles(); ligarDeslizantes(); }
    else if (a === 'pc') conteudo.innerHTML = telaPcTudo();
    else if (a === 'musica') { conteudo.innerHTML = telaMusica(); ligarDeslizantes(); }
    else if (a === 'whatsapp') conteudo.innerHTML = telaConversas();
    else if (a === 'prateleira') conteudo.innerHTML = telaPrateleira();
    else if (a === 'claude') { conteudo.innerHTML = '<div class="as-tela">' + telaAssistente() + '</div>'; ligarAssistente(); astAtualizarFixa(); }
    else {
      var aba = ABAS.filter(function (x) { return x[0] === a; })[0] || ABAS[0];
      var quando = CHEGA[a] === 'parte 2' ? 'Chega na parte 2 do projeto.' : 'Chega na versão ' + CHEGA[a] + '.';
      conteudo.innerHTML = '<div class="em-breve"><span class="icone">' + svg(aba[1], 28) + '</span><b style="font-size:18px">' + esc(aba[2]) + '</b><span class="fraco" style="font-size:14px">' + quando + '</span></div>';
    }
    atualizarHora();
    areaSite();
    jgCor();
  }

  // ---------- Início: calendário + o que está tocando
  var calDesloc = 0, calSel = null, midia = null;
  function chaveDia(d) { return d.getFullYear() + '-' + (d.getMonth() + 1) + '-' + d.getDate(); }
  var DIAS_C = ['D', 'S', 'T', 'Q', 'Q', 'S', 'S'];
  function calendarioHtml() {
    var hoje = new Date(), base = new Date(hoje.getFullYear(), hoje.getMonth() + calDesloc, 1);
    var ano = base.getFullYear(), mes = base.getMonth(), primeiro = base.getDay();
    var cel = DIAS_C.map(function (d) { return '<span class="sem">' + d + '</span>'; }).join('');
    for (var k = 0; k < 42; k++) {
      var dt = new Date(ano, mes, k - primeiro + 1), fora = dt.getMonth() !== mes;
      var eh = dt.toDateString() === hoje.toDateString(), fim = dt.getDay() === 0 || dt.getDay() === 6;
      var sel = calSel === chaveDia(dt);
      cel += '<button class="dia' + (fora ? ' fora' : '') + (eh ? ' hoje' : '') + (sel ? ' sel' : '') + (fim && !fora && !eh ? ' fim' : '') + '" data-dia="' + chaveDia(dt) + '"' + (eh ? ' aria-current="date"' : '') + ' aria-pressed="' + sel + '" aria-label="' + dt.getDate() + ' de ' + MESES[dt.getMonth()] + '">' + dt.getDate() + '</button>';
    }
    return '<div class="card" style="display:flex;flex-direction:column;gap:12px;min-height:0">' +
      '<div class="cal-topo"><span class="cal-mes">' + MESES[mes] + (ano !== hoje.getFullYear() ? ' ' + ano : '') + '</span>' +
      (calDesloc ? '<button class="cal-btn texto" data-cal="0">Hoje</button>' : '') +
      '<button class="cal-btn" data-cal="-1" aria-label="Mês anterior">' + svg('esq', 16) + '</button><button class="cal-btn" data-cal="1" aria-label="Próximo mês">' + svg('dir', 16) + '</button></div>' +
      '<div class="cal">' + cel + '</div><span class="cal-info">' + infoSel() + '</span></div>';
  }
  function infoSel() {
    if (!calSel) return '';
    var p = calSel.split('-'), d = new Date(+p[0], +p[1] - 1, +p[2]), h = new Date(); h.setHours(0, 0, 0, 0);
    var dif = Math.round((d - h) / 86400000);
    var quando = dif === 0 ? 'hoje' : dif === 1 ? 'amanhã' : dif === -1 ? 'ontem' : dif > 0 ? 'daqui a ' + dif + ' dias' : 'há ' + (-dif) + ' dias';
    return DIAS[d.getDay()].charAt(0).toUpperCase() + DIAS[d.getDay()].slice(1) + ', ' + d.getDate() + ' de ' + MESES[d.getMonth()] + (d.getFullYear() !== h.getFullYear() ? ' de ' + d.getFullYear() : '') + ' · ' + quando;
  }
  function tocadorHtml(m, prefixo) {
    return '<div class="tocador"><button class="btn" data-' + prefixo + '="anterior" aria-label="Anterior">' + svg('anterior', 20, true) + '</button>' +
      '<button class="btn grande" data-' + prefixo + '="tocar" aria-label="' + (m.tocando ? 'Pausar' : 'Tocar') + '">' + svg(m.tocando ? 'pausar' : 'tocar', 22, true) + '</button>' +
      '<button class="btn" data-' + prefixo + '="proxima" aria-label="Próxima">' + svg('proxima', 20, true) + '</button></div>';
  }
  // A posição avança sozinha entre uma consulta e outra (segundos em tempo real)
  function posAgora(m) { var p = (+m.pos || 0) + (m.tocando && m.recebido ? Math.max(0, (Date.now() - m.recebido) / 1000) : 0); return m.dur ? Math.min(m.dur, p) : p; }
  function mmss(x) { x = Math.max(0, x | 0); return Math.floor(x / 60) + ':' + dois(x % 60); }
  function barraTempo(m, qual) {
    if (!m.dur) return '';
    var pos = posAgora(m), p = Math.min(100, pos / m.dur * 100);
    return '<div style="display:flex;flex-direction:column;gap:6px"><div class="barrinha' + (qual === 'midia' ? ' ajustavel" data-ajustar="midia" role="slider" aria-label="Posição da música" aria-valuemin="0" aria-valuemax="' + m.dur + '" aria-valuenow="' + (pos | 0) + '"' : '"') + '><i data-tempo-barra="' + qual + '" style="width:' + p + '%"></i></div>' +
      '<div style="display:flex;justify-content:space-between;font-size:12px;color:var(--fraco)"><span data-tempo-atual="' + qual + '">' + mmss(pos) + '</span><span>' + mmss(m.dur) + '</span></div></div>';
  }
  function tiqueTempo() {
    [['midia', midia], ['pop', midia], ['sp', sp && sp.tem ? sp : null]].forEach(function (x) {
      var m = x[1]; if (!m || !m.dur) return;
      var pos = posAgora(m);
      var b = document.querySelector('[data-tempo-barra="' + x[0] + '"]'); if (b) b.style.width = Math.min(100, pos / m.dur * 100) + '%';
      var t = document.querySelector('[data-tempo-atual="' + x[0] + '"]'); if (t) t.textContent = mmss(pos);
    });
    if (sp && sp.tem) marcarLetra(posAgora(sp));
  }
  setInterval(function () { if (!arrastandoTempo && aberta && (config.aba === 'inicio' || config.aba === 'musica')) tiqueTempo(); }, 500);
  function cartaoMusica() {
    var m = midia;
    if (!m || !m.tem) return '<div class="card" style="display:flex;flex-direction:column;align-items:center;justify-content:center;gap:12px;text-align:center"><span class="capa" style="width:96px;height:96px">' + svg('musica', 36) + '</span>' +
      '<b style="font-size:16px">Nada tocando agora</b><button class="botao principal" data-ir="musica">' + svg('musica', 16) + 'Ir para a Música</button></div>';
    return '<div class="card" style="display:flex;flex-direction:column;gap:14px;min-width:0">' +
      '<span class="rotulo">TOCANDO AGORA' + (m.fonte ? ' · ' + esc(m.fonte).toUpperCase() : '') + '</span>' +
      '<span class="capa" style="width:100%;flex:1;min-height:120px;' + (m.capa ? 'background-image:url(' + m.capa + ')' : m.icone ? 'background-image:url(' + m.icone + ');background-size:64px' : '') + '">' + (m.capa || m.icone ? '' : svg('musica', 40)) + '</span>' +
      '<div style="display:flex;flex-direction:column;gap:2px;min-width:0"><b class="reticencias" style="font-size:17px">' + esc(m.titulo) + '</b><span class="reticencias fraco" style="font-size:13px">' + esc(m.artista) + '</span></div>' +
      barraTempo(m, 'midia') + '<div style="display:flex;justify-content:center">' + tocadorHtml(m, 'midia') + '</div></div>';
  }
  // ---------- 0.9: Início = agenda (calendário + compromissos do dia), tempo, música e Fixados
  function telaInicio() {
    if (escolhendoFixado) return telaEscolherFixado();
    if (tempoAberto && tempo) return tempoDetalhe();
    pedirTempo(); pedirAgenda();
    if (visual() === 'ilha') return inicioIlha();
    // 0.19: uma peça grande à esquerda e as outras à direita. 0.23: a pessoa escolhe a grande e o que aparece
    var d = destaqueInicio(), tem = pecaInicio, m = midia && midia.tem;
    var cal = '<div class="card cal-card9">' + calendario9(!config.agendaInicio) + (calSel && !config.agendaInicio ? '<span class="cal-info">' + infoSel() + '</span>' : '') + '</div>';
    var meio = (tem('calendario') && d !== 'calendario' ? cal : '') +
      (config.agendaInicio ? '<div class="card dia-card9">' + diaHtml() + '</div>' : tem('rapidos') ? '<div class="card rapidos9" id="rapidos9">' + rapidos9() + '</div>' : '');
    var lado = (tem('tempo') && d !== 'tempo' ? tempoHtml() : '') + (tem('musica') && d !== 'musica' && m ? musicaMini9() : '') +
      (meio ? '<div class="meio9">' + meio + '</div>' : '') +
      (tem('apps') ? '<div class="card apps-inicio" id="inicio-apps">' + appsInicioHtml() + '</div>' : '');
    return '<div class="inicio9 d-' + d + (lado ? '' : ' so-um') + '">' + (d === 'tempo' ? tempoGrande9() : d === 'calendario' ? cal.replace('cal-card9', 'cal-card9 grande') : musica9()) +
      (lado ? '<div class="lado9">' + lado + '</div>' : '') + '</div>';
  }
  // 0.23: o que aparece no Início. config.inicioDestaque = peça grande; config.inicioOff = peças desligadas
  var PECAS_INICIO = [['musica', 'musica', 'Música'], ['tempo', 'nuvem-sol', 'Tempo'], ['calendario', 'agenda', 'Calendário'], ['rapidos', 'som', 'Volume, brilho e botões rápidos'], ['apps', 'app', 'Apps fixados e abertos']];
  function destaqueInicio() { return config.inicioDestaque === 'tempo' || config.inicioDestaque === 'calendario' ? config.inicioDestaque : 'musica'; }
  function pecaInicio(id) {
    if (id === 'rapidos' && config.agendaInicio && visual() !== 'ilha') return false; // os compromissos ocupam o lugar dele
    return (visual() !== 'ilha' && id === destaqueInicio()) || (config.inicioOff || []).indexOf(id) < 0;
  }
  // a música pequena só aparece quando tem algo tocando
  function musicaMini9() {
    var m = midia, img = m.capa || m.icone;
    return '<div class="card mini9"><span class="capa' + (m.capa ? '' : ' so-icone') + '"' + (img ? ' style="background-image:url(' + img + ')"' : '') + '>' + (img ? '' : svg('musica', 20)) + '</span>' +
      '<div class="mini9-t"><b class="reticencias">' + esc(m.titulo) + '</b><span class="reticencias fraco">' + esc(m.artista || m.fonte || '') + '</span></div>' + tocadorHtml(m, 'midia') + '</div>';
  }
  function tempoGrande9() {
    if (!tempo) return tempoHtml();
    var i = infoTempo(tempo.c, tempo.dia), DS = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb'];
    return '<div class="card tempo9 grande" role="button" tabindex="0" data-tempo-abrir aria-label="Ver a previsão dos próximos dias"><div class="tg9-t"><span class="tempo9-t">' + tempo.temp + '°</span><span class="tempo9-ic">' + svg(i[0], 58, true) + '</span></div>' +
      '<div><b class="tg9-d">' + i[1] + '</b><span class="tempo9-c">' + esc(tempo.cidade) + ' · ' + tempo.min + '° a ' + tempo.max + '°' + (tempo.chuva ? ' · chuva ' + tempo.chuva.p + '% às ' + tempo.chuva.h + 'h' : '') + '</span></div>' + linhaHoras((tempo.h24 || []).slice(1, 8)) +
      '<div class="tg9-dias">' + (tempo.dias || []).slice(1, 6).map(function (x) { var k = infoTempo(x.c, true); return '<span aria-label="' + DS[x.d.getDay()] + ', ' + k[1] + ', ' + x.min + ' a ' + x.max + ' graus"><small>' + DS[x.d.getDay()] + '</small>' + svg(k[0], 22, true) + '<b>' + x.max + '°</b><small>' + x.min + '°</small></span>'; }).join('') + '</div></div>';
  }
  function telaAjustesInicio() {
    var d = destaqueInicio(), viva = visual() === 'ilha', off = config.inicioOff || [];
    return (viva ? cartao('EM DESTAQUE', '<span class="fraco aj-ajuda">No visual Ilha viva, o destaque é a própria vista. Nos outros visuais dá para escolher.</span>') :
      cartao('EM DESTAQUE', '<div class="visuais dest9">' + PECAS_INICIO.slice(0, 3).map(function (p) {
        return '<button class="visual" data-destaque="' + p[0] + '" aria-pressed="' + (d === p[0]) + '"><span class="dest-mini"><i>' + svg(p[1], 24, true) + '</i><i></i><i></i><i></i></span>' + p[2] + '</button>';
      }).join('') + '</div>')) +
      cartao('O QUE MAIS APARECE', PECAS_INICIO.filter(function (p) { return viva ? ['musica', 'rapidos', 'apps'].indexOf(p[0]) >= 0 : p[0] !== d; }).map(function (p) {
        var nota = p[0] === 'musica' && !viva ? '<span class="fraco">Pequena, e só quando tem algo tocando.</span>' : '';
        return linhaChave(svg(p[1], 18) + '<span><b>' + (viva && p[0] === 'rapidos' ? 'Volume' : p[2]) + '</b>' + nota + '</span>', 'inicio', p[0], pecaInicio(p[0]));
      }).join('') + (viva ? '' : linhaChave(svg('agenda', 18) + '<span><b>Compromissos do dia</b><span class="fraco">Ficam no lugar do volume e do brilho.</span></span>', 'agendaInicio', '', !!config.agendaInicio))) +
      botaoPadrao('telainicio');
  }
  // volume, brilho e três botões: o mesmo que a aba Controles usa, só que à mão
  function rapidos9() {
    if (!ctrl) return '<span class="fraco" style="font-size:13px">Carregando…</span>';
    var som = ctrl.som || { v: 0, mudo: false }, r = ctrl.rede || {}, soVolume = visual() === 'ilha', bs = soVolume ? [] : (ctrl.brilho || []).filter(function (b) { return b.v >= 0; }).slice(0, 2);
    function linha(ic, nome, chave, v, mudo) {
      return '<div class="rp9"><span class="rp9-t">' + ic + '<b class="reticencias">' + esc(nome) + '</b><span class="num-peq" data-num="' + chave + '">' + v + '</span></span>' + deslizanteHtml(chave, v, true, mudo, nome) + '</div>';
    }
    function botao(id, ic, nome, on) { return '<button class="rp9-b' + (on ? ' ligado' : '') + '" data-rapido="' + id + '" aria-pressed="' + !!on + '" aria-label="' + nome + '" data-dica="' + nome + '">' + svg(ic, 19) + '</button>'; }
    return linha('<button class="rp9-m" id="mudo" aria-label="' + (som.mudo ? 'Tirar o mudo' : 'Deixar mudo') + '" data-dica="' + (som.mudo ? 'Tirar o mudo' : 'Deixar mudo') + '">' + svg(som.mudo ? 'mudo' : 'som', 17) + '</button>', 'Volume', 'volume', som.v, som.mudo) +
      bs.map(function (b) { return linha('<span class="rp9-m">' + svg('sol', 17) + '</span>', bs.length > 1 ? b.nome : 'Brilho', 'brilho:' + b.i, b.v); }).join('') +
      (soVolume ? '' : '<div class="rp9-bs">' + botao('rede', r.tipo === 'wifi' ? 'wifi' : r.tipo === 'cabo' ? 'cabo' : 'semrede', r.tipo === 'cabo' ? 'Internet' : 'Wi-Fi', r.tipo && r.tipo !== 'nada') + botao('bt', 'bt', 'Bluetooth', ctrl.bt === 1) + botao('noturno', 'lua', 'Modo noturno', ctrl.noturno === 1) + '</div>');
  }
  var rapidosDesenho = '';
  function desenharRapidos9() {
    var c = $('#rapidos9'); if (!c || arrastando) return;
    var h = rapidos9(); if (h === rapidosDesenho && c.querySelector('.rp9')) return;
    rapidosDesenho = h; c.innerHTML = h; ligarDeslizantes();
  }
  function calendario9(semPontos) {
    var hoje = new Date(), base = new Date(hoje.getFullYear(), hoje.getMonth() + calDesloc, 1);
    var ano = base.getFullYear(), mes = base.getMonth(), primeiro = base.getDay(), selK = calSel || chaveDia(hoje);
    var cel = DIAS_C.map(function (d) { return '<span class="sem">' + d + '</span>'; }).join('');
    for (var k = 0; k < 42; k++) {
      var dt = new Date(ano, mes, k - primeiro + 1), fora = dt.getMonth() !== mes, ch = chaveDia(dt);
      if (k >= 35 && fora && dt > base) break; // sem a última linha vazia
      var eh = dt.toDateString() === hoje.toDateString(), fim = dt.getDay() === 0 || dt.getDay() === 6, sel = selK === ch && !eh;
      var cores = []; (semPontos ? [] : agendaPorDia[ch] || []).forEach(function (e) { if (cores.indexOf(e.cor) < 0 && cores.length < 3) cores.push(e.cor); });
      cel += '<button class="dia' + (fora ? ' fora' : '') + (eh ? ' hoje' : '') + (sel ? ' sel' : '') + (fim && !fora && !eh ? ' fim' : '') + '" data-dia="' + ch + '"' + (eh ? ' aria-current="date"' : '') + ' aria-pressed="' + (selK === ch) + '" aria-label="' + dt.getDate() + ' de ' + MESES[dt.getMonth()] + (cores.length ? ', com compromisso' : '') + '">' + dt.getDate() +
        (cores.length ? '<span class="pontos">' + cores.map(function (c) { return '<i style="background:' + c + '"></i>'; }).join('') + '</span>' : '') + '</button>';
    }
    return '<div class="cal9"><div class="cal-topo"><span class="cal-mes">' + MESES[mes] + (ano !== hoje.getFullYear() ? ' ' + ano : '') + '</span>' +
      (calDesloc ? '<button class="cal-btn texto" data-cal="0">Hoje</button>' : '') +
      '<button class="cal-btn" data-cal="-1" aria-label="Mês anterior">' + svg('esq', 16) + '</button><button class="cal-btn" data-cal="1" aria-label="Próximo mês">' + svg('dir', 16) + '</button></div>' +
      '<div class="cal">' + cel + '</div></div>';
  }
  function desenharCalendarioCaixa() {
    if (!calendariando) return;
    var html = calendario9() + '<span class="cal-info">' + infoSel() + '</span>';
    if (html !== calendarioDesenho) { calendarioDesenho = html; $('#calendario-conteudo').innerHTML = html; }
  }
  function abrirCalendario() {
    if (formato() !== 'barra' && !dockTem('relogio')) return;
    if (autoEscondida) mostrarAuto();
    prepararCaixa('calendariando');
    calendariando = true; calendarioDesenho = '';
    $('#calendario-caixa').hidden = false;
    ilha.classList.remove('fechada'); ilha.classList.add('calendariando');
    ilha.style.height = '390px';
    $('[data-peca="data"]').setAttribute('aria-expanded', 'true');
    desenharCalendarioCaixa(); posicionarCaixaBarra(); medirEnviar();
    enviar({ tipo: 'painel', aberto: true }); pedirAgenda();
  }
  function fecharCalendario(rapido) {
    if (!calendariando) return;
    calendariando = false; calendarioDesenho = '';
    $('#calendario-caixa').hidden = true;
    ilha.classList.remove('calendariando'); ilha.style.height = '';
    $('[data-peca="data"]').setAttribute('aria-expanded', 'false');
    if (!rapido) { ilha.classList.add('fechada'); enviar({ tipo: 'painel', aberto: false }); medirEnviar(); }
  }
  $('#calendario-caixa').addEventListener('click', function (e) {
    if (e.target.closest('#calendario-fechar')) { fecharCalendario(); return; }
    var dia = e.target.closest('[data-dia]'), cal = e.target.closest('[data-cal]');
    if (dia) calSel = calSel === dia.dataset.dia ? null : dia.dataset.dia;
    if (cal) { var dl = parseInt(cal.dataset.cal, 10); calDesloc = dl === 0 ? 0 : calDesloc + dl; }
    if (dia || cal) desenharCalendarioCaixa();
  });
  function diaHtml() {
    var hoje = new Date(), k = calSel || chaveDia(hoje), p = k.split('-'), d = new Date(+p[0], +p[1] - 1, +p[2]);
    var h0 = new Date(); h0.setHours(0, 0, 0, 0);
    var dif = Math.round((d - h0) / 86400000);
    var titulo = dif === 0 ? 'Hoje' : dif === 1 ? 'Amanhã' : dif === -1 ? 'Ontem' : DIAS[d.getDay()].charAt(0).toUpperCase() + DIAS[d.getDay()].slice(1) + ', ' + d.getDate() + ' de ' + MESES[d.getMonth()];
    var evs = agendaPorDia[k] || [], agora = Date.now();
    var corpo;
    if (!(config.agendas || []).length) corpo = '<div class="dia-vazio">Conecte sua agenda (Google ou Outlook) para ver seus compromissos aqui.<button class="botao" data-ir-ajustes="agenda">' + svg('agenda', 15) + 'Conectar agenda</button></div>';
    else if (agendaErro && !agendaEventos.length) corpo = '<div class="dia-vazio">' + esc(agendaErro) + '<button class="botao" data-ir-ajustes="agenda">Ver o link</button></div>';
    else if (agendaBuscando && !agendaEventos.length) corpo = '<div class="dia-vazio">Lendo a agenda…</div>';
    else if (!evs.length) corpo = '<div class="dia-vazio">Nada marcado neste dia.</div>';
    else corpo = evs.map(function (e, i) {
      var agoraSim = !e.dia && e.ini <= agora && e.fim > agora;
      var quando = e.dia ? 'Dia todo' : hhmm(e.ini) + ' – ' + hhmm(e.fim);
      return '<div class="ev9' + (agoraSim ? ' agora' : '') + (e.fim < agora ? ' passou' : '') + '" style="animation-delay:' + (i * .04) + 's"><i class="barra" style="background:' + e.cor + '"></i><div><b>' + esc(e.titulo) + '</b><span>' + quando + (e.local ? ' · ' + esc(e.local) : '') + (agoraSim ? ' · agora' : '') + '</span></div></div>';
    }).join('');
    return '<div class="dia9"><b class="dia9-t">' + titulo + '</b><span class="dia9-s">' + (evs.length ? evs.length + ' compromisso' + (evs.length > 1 ? 's' : '') : (config.agendas || []).length ? 'Livre' : '') + '</span><div class="dia9-l rolagem">' + corpo + '</div></div>';
  }
  function hhmm(d) { return dois(d.getHours()) + ':' + dois(d.getMinutes()); }
  function musica9() {
    var m = midia;
    if (!m || !m.tem) return '<div class="card musica9 vazio9"><span class="capa">' + svg('musica', 44) + '</span><b>Nada tocando agora</b><button class="botao" data-ir="musica">' + svg('musica', 15) + 'Ir para a Música</button></div>';
    var img = m.capa || m.icone;
    return '<div class="card musica9"><span class="capa' + (m.capa ? '' : ' so-icone') + '"' + (img ? ' style="background-image:url(' + img + ')"' : '') + '>' + (img ? '' : svg('musica', 44)) + '</span>' +
      '<div class="mus9-t"><b class="reticencias">' + esc(m.titulo) + '</b><span class="reticencias fraco">' + esc(m.artista) + (m.fonte ? (m.artista ? ' · ' : '') + esc(m.fonte) : '') + '</span></div>' +
      barraTempo(m, 'midia') + tocadorHtml(m, 'midia') + '</div>';
  }

  // ---------- 0.9: tempo (Open-Meteo: grátis, sem conta). Cidade em Ajustes > Agenda e tempo (sem cidade escolhida, a ilha pede uma)
  var tempo = null, tempoEm = 0, tempoErro = '', tempoBuscando = false;
  function infoTempo(c, dia) {
    if (c === 0) return [dia ? 'sol' : 'lua', 'Céu limpo'];
    if (c === 1) return [dia ? 'sol' : 'lua', 'Quase limpo'];
    if (c === 2) return [dia ? 'nuvem-sol' : 'nuvem-lua', 'Parcialmente nublado'];
    if (c === 3) return ['nuvem', 'Nublado'];
    if (c === 45 || c === 48) return ['neblina', 'Neblina'];
    if (c >= 51 && c <= 57) return ['chuva', 'Garoa'];
    if (c >= 61 && c <= 67) return ['chuva', 'Chuva'];
    if (c >= 71 && c <= 77) return ['neve', 'Neve'];
    if (c >= 80 && c <= 82) return ['chuva', 'Pancadas de chuva'];
    if (c >= 85 && c <= 86) return ['neve', 'Neve'];
    if (c >= 95) return ['raio', 'Trovoada'];
    return ['nuvem', '—'];
  }
  // a cidade escolhida; quem usava sem escolher continua com a que já estava guardada
  function cidadeAtual() { return (config.cidade || (config.cidadeGeo && config.cidadeGeo.busca) || '').trim(); }
  function pedirTempo(forcar) {
    if (!cidadeAtual()) {
      var convite = 'Escolha sua cidade em Ajustes para ver o tempo.';
      if (tempoErro !== convite) { tempoErro = convite; if (aberta && config.aba === 'inicio' && !escolhendoFixado) desenharConteudo(); }
      return;
    }
    if (tempoBuscando || (!forcar && tempo && Date.now() - tempoEm < 15 * 60000) || (!forcar && tempoErro && Date.now() - tempoEm < 60000)) return;
    tempoBuscando = true; tempoEm = Date.now();
    var cid = cidadeAtual();
    var geo = config.cidadeGeo && config.cidadeGeo.busca === cid ? Promise.resolve(config.cidadeGeo) :
      fetch('https://geocoding-api.open-meteo.com/v1/search?count=1&language=pt&name=' + encodeURIComponent(cid)).then(function (r) { return r.json(); }).then(function (j) {
        var x = j.results && j.results[0]; if (!x) throw new Error('cidade');
        config.cidadeGeo = { busca: cid, nome: x.name, uf: x.admin1 || '', lat: x.latitude, lon: x.longitude }; salvar(); return config.cidadeGeo;
      });
    geo.then(function (g) {
      return fetch('https://api.open-meteo.com/v1/forecast?latitude=' + g.lat + '&longitude=' + g.lon + '&current=temperature_2m,weather_code,is_day&hourly=temperature_2m,weather_code,is_day,precipitation_probability&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,sunrise,sunset&timezone=auto&forecast_days=7')
        .then(function (r) { return r.json(); }).then(function (d) {
          var agoraH = new Date(); agoraH.setMinutes(0, 0, 0);
          var i0 = 0; for (var i = 0; i < d.hourly.time.length; i++) { if (new Date(d.hourly.time[i]) >= agoraH) { i0 = i; break; } }
          var horas = [], chuva = null;
          for (var j = 1; j <= 9; j += 2) { var k = i0 + j; if (k >= d.hourly.time.length) break; horas.push({ h: new Date(d.hourly.time[k]).getHours(), c: d.hourly.weather_code[k], t: Math.round(d.hourly.temperature_2m[k]), dia: !!d.hourly.is_day[k] }); }
          for (var z = i0; z < Math.min(i0 + 12, d.hourly.time.length); z++) { var pr = d.hourly.precipitation_probability[z]; if (pr >= 30 && (!chuva || pr > chuva.p)) chuva = { p: pr, h: new Date(d.hourly.time[z]).getHours() }; }
          // 24 horas seguidas e os próximos dias (tela de previsão)
          var h24 = [];
          for (var q = i0; q < Math.min(i0 + 24, d.hourly.time.length); q++) h24.push({ h: new Date(d.hourly.time[q]).getHours(), c: d.hourly.weather_code[q], t: Math.round(d.hourly.temperature_2m[q]), dia: !!d.hourly.is_day[q], p: d.hourly.precipitation_probability[q] || 0 });
          var dias = (d.daily.time || []).map(function (t, n) { var p = t.split('-'); return { d: new Date(+p[0], +p[1] - 1, +p[2]), c: (d.daily.weather_code || [])[n], max: Math.round(d.daily.temperature_2m_max[n]), min: Math.round(d.daily.temperature_2m_min[n]), p: (d.daily.precipitation_probability_max || [])[n] || 0 }; });
          function minutos(t) { var x = t && /T(\d+):(\d+)/.exec(t[0]); return x ? +x[1] * 60 + +x[2] : 0; }
          tempo = { nasce: minutos(d.daily.sunrise), poe: minutos(d.daily.sunset), cidade: g.nome, temp: Math.round(d.current.temperature_2m), c: d.current.weather_code, dia: !!d.current.is_day, min: Math.round(d.daily.temperature_2m_min[0]), max: Math.round(d.daily.temperature_2m_max[0]), horas: horas, chuva: chuva, h24: h24, dias: dias };
          tempoErro = '';
        });
    }).catch(function (e) { tempoErro = e && e.message === 'cidade' ? 'Não achei “' + cid + '”. Confira como o nome da cidade se escreve.' : 'Sem conexão para ver o tempo.'; })
      .then(function () { tempoBuscando = false; pintarCena(); if (aberta && config.aba === 'inicio' && !escolhendoFixado) desenharConteudo(); });
  }
  // previsão detalhada: clicar no quadro do tempo. Por dia (máx/mín/chuva) ou por hora (24 h)
  var tempoAberto = false, tempoAnimar = false;
  function tempoDetalhe() {
    var modo = config.tempoModo === 'hora' ? 'hora' : 'dia', i = infoTempo(tempo.c, tempo.dia);
    var DS = ['Dom', 'Seg', 'Ter', 'Qua', 'Qui', 'Sex', 'Sáb'], hj = new Date(); hj.setHours(0, 0, 0, 0);
    var corpo;
    if (modo === 'dia') {
      var dias = (tempo.dias || []).slice(0, 7), lo = Math.min.apply(null, dias.map(function (x) { return x.min; })), hi = Math.max.apply(null, dias.map(function (x) { return x.max; }));
      corpo = '<div class="prev-dias">' + dias.map(function (x, n) {
        var dif = Math.round((x.d - hj) / 86400000), nome = dif === 0 ? 'Hoje' : dif === 1 ? 'Amanhã' : DS[x.d.getDay()];
        var f = infoTempo(x.c, true), esq = hi > lo ? (x.min - lo) / (hi - lo) * 100 : 0, larg = hi > lo ? (x.max - x.min) / (hi - lo) * 100 : 100;
        return '<div class="prev-dia" style="animation-delay:' + (n * .04) + 's"><b>' + nome + '</b><span class="fraco">' + x.d.getDate() + '/' + (x.d.getMonth() + 1) + '</span>' + svg(f[0], 30, true) +
          '<span class="prev-desc">' + f[1] + '</span><span class="prev-temp"><b>' + x.max + '°</b><span class="fraco">' + x.min + '°</span></span>' +
          '<span class="prev-barra"><i style="left:' + esq + '%;width:' + Math.max(8, larg) + '%"></i></span>' +
          '<span class="prev-chuva' + (x.p >= 50 ? ' forte' : '') + '">' + svg('gota', 12, true) + x.p + '%</span></div>';
      }).join('') + '</div>';
    } else {
      corpo = graficoHoras(tempo.h24 || []);
    }
    var anima = tempoAnimar; tempoAnimar = false; // só anima ao abrir/trocar (não a cada atualização da música)
    return '<div class="card tempo-det' + (anima ? ' painel-entra animar' : '') + '">' +
      '<div class="tempo-det-topo"><button class="cal-btn" data-tempo-fechar aria-label="Voltar">' + svg('voltar', 16) + '</button>' +
      '<span class="tempo9-ic">' + svg(i[0], 34, true) + '</span><div style="flex:1;min-width:0"><b style="font-size:20px">' + tempo.temp + '° · ' + i[1] + '</b><span class="fraco" style="display:block;font-size:13px">' + esc(tempo.cidade) + ' · mín ' + tempo.min + '° máx ' + tempo.max + '°</span></div>' +
      '<div class="segs" style="width:230px"><button data-tempo-modo="dia" class="' + (modo === 'dia' ? 'ativa' : '') + '">Por dia</button><button data-tempo-modo="hora" class="' + (modo === 'hora' ? 'ativa' : '') + '">Por hora</button></div></div>' +
      corpo + '<span class="fraco" style="font-size:11px">Previsão: Open-Meteo</span></div>';
  }
  // gráfico de linha das próximas 24 h: temperatura (linha), ícone, e chance de chuva (barrinhas embaixo)
  function graficoHoras(hs) {
    if (!hs.length) return '<span class="fraco">Sem previsão por hora.</span>';
    var W = 900, H = 270, esq = 22, dir = 22, topo = 70, base = 190, n = hs.length;
    var passo = (W - esq - dir) / Math.max(1, n - 1);
    var tl = Math.min.apply(null, hs.map(function (x) { return x.t; })), th = Math.max.apply(null, hs.map(function (x) { return x.t; }));
    if (th - tl < 4) { th += 2; tl -= 2; }
    var pts = hs.map(function (x, i) { return [esq + i * passo, base - (x.t - tl) / (th - tl) * (base - topo)]; });
    // curva suave (Catmull-Rom → Bézier)
    var d = 'M' + pts[0][0].toFixed(1) + ' ' + pts[0][1].toFixed(1);
    for (var i = 0; i < pts.length - 1; i++) {
      var p0 = pts[Math.max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Math.min(pts.length - 1, i + 2)];
      d += ' C' + (p1[0] + (p2[0] - p0[0]) / 6).toFixed(1) + ' ' + (p1[1] + (p2[1] - p0[1]) / 6).toFixed(1) + ',' + (p2[0] - (p3[0] - p1[0]) / 6).toFixed(1) + ' ' + (p2[1] - (p3[1] - p1[1]) / 6).toFixed(1) + ',' + p2[0].toFixed(1) + ' ' + p2[1].toFixed(1);
    }
    var area = d + ' L' + pts[n - 1][0].toFixed(1) + ' ' + base + ' L' + pts[0][0].toFixed(1) + ' ' + base + ' Z';
    var g = '<svg class="graf-h" viewBox="0 0 ' + W + ' ' + H + '" role="img" aria-label="Temperatura nas próximas 24 horas">' +
      '<defs><linearGradient id="gh-area" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#ffd36b" stop-opacity=".28"/><stop offset="1" stop-color="#ffd36b" stop-opacity="0"/></linearGradient>' +
      '<linearGradient id="gh-linha" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#ffd36b"/><stop offset="1" stop-color="#7ec8ff"/></linearGradient></defs>' +
      '<path d="' + area + '" fill="url(#gh-area)"/><path class="gh-linha" d="' + d + '" fill="none" stroke="url(#gh-linha)" stroke-width="3" stroke-linecap="round"/>';
    hs.forEach(function (x, i) {
      var p = pts[i], f = infoTempo(x.c, x.dia), par = i % 2 === 0;
      g += '<circle cx="' + p[0] + '" cy="' + p[1] + '" r="' + (i === 0 ? 5 : 3) + '" fill="' + (i === 0 ? '#fff' : '#ffd36b') + '"/>';
      if (par) {
        g += '<text x="' + p[0] + '" y="' + (p[1] - 12) + '" class="gh-t">' + x.t + '°</text>';
        g += '<g transform="translate(' + (p[0] - 9) + ',' + (p[1] - 48) + ')" class="gh-ic">' + svg(f[0], 18, true) + '</g>';
        g += '<text x="' + p[0] + '" y="' + (H - 8) + '" class="gh-h">' + (i === 0 ? 'Agora' : x.h + 'h') + '</text>';
      }
      var bh = Math.round((x.p || 0) / 100 * 34);
      if (bh > 0) g += '<rect x="' + (p[0] - 6) + '" y="' + (base + 44 - bh) + '" width="12" height="' + bh + '" rx="3" class="gh-chuva' + (x.p >= 50 ? ' forte' : '') + '"/>';
      if (par && x.p >= 20) g += '<text x="' + p[0] + '" y="' + (base + 56) + '" class="gh-p">' + x.p + '%</text>';
    });
    return '<div class="graf-caixa">' + g + '</svg><div class="graf-leg"><span><i class="lt"></i>Temperatura</span><span><i class="lc"></i>Chance de chuva</span></div></div>';
  }
  function tempoHtml() {
    if (!tempo) return '<div class="card tempo9 vazio9">' + svg('nuvem-sol', 30) + '<span class="fraco" style="font-size:13px">' + (tempoErro ? esc(tempoErro) + ' <button class="cal-btn texto" data-ir-ajustes="agenda">' + (cidadeAtual() ? 'Trocar' : 'Escolher') + ' cidade</button>' : 'Vendo o tempo…') + '</span></div>';
    var i = infoTempo(tempo.c, tempo.dia);
    return '<div class="card tempo9" role="button" tabindex="0" data-tempo-abrir aria-label="Ver a previsão dos próximos dias"><div class="tempo9-e"><span class="tempo9-d"><span class="tempo9-ic">' + svg(i[0], 24, true) + '</span><b class="reticencias">' + i[1] + '</b></span>' +
      '<span class="tempo9-t">' + tempo.temp + '°</span><span class="tempo9-c">' + esc(tempo.cidade) + '<br>' + (tempo.chuva ? 'Chuva ' + tempo.chuva.p + '% às ' + tempo.chuva.h + 'h' : tempo.min + '° a ' + tempo.max + '°') + '</span></div>' + linhaHoras((tempo.h24 || []).slice(1, 8)) + '</div>';
  }
  // as próximas 7 horas numa linha só (o gráfico completo abre ao clicar no cartão)
  function linhaHoras(hs) {
    if (hs.length < 2) return '';
    var W = 300, y0 = 34, y1 = 72, n = hs.length, passo = (W - 40) / (n - 1), t = hs.map(function (x) { return x.t; }), lo = Math.min.apply(null, t), hi = Math.max.apply(null, t);
    if (hi - lo < 4) { var m = (hi + lo) / 2; lo = m - 2; hi = m + 2; }
    var p = hs.map(function (x, k) { return [20 + k * passo, y1 - (x.t - lo) / (hi - lo) * (y1 - y0)]; }), d = 'M' + p[0][0] + ' ' + p[0][1].toFixed(1);
    for (var k = 1; k < n; k++) { var mx = ((p[k - 1][0] + p[k][0]) / 2).toFixed(1); d += ' C' + mx + ' ' + p[k - 1][1].toFixed(1) + ',' + mx + ' ' + p[k][1].toFixed(1) + ',' + p[k][0].toFixed(1) + ' ' + p[k][1].toFixed(1); }
    return '<svg class="lh9" viewBox="0 0 ' + W + ' 124" role="img" aria-label="Temperatura nas próximas horas"><path class="lh9-a" d="' + d + ' L' + p[n - 1][0] + ' 98 L20 98 Z"/><path class="lh9-l" d="' + d + '"/>' +
      hs.map(function (x, k) { return '<text class="lh9-t" x="' + p[k][0].toFixed(1) + '" y="' + (p[k][1] - 10).toFixed(1) + '">' + x.t + '°</text><text class="lh9-h" x="' + p[k][0].toFixed(1) + '" y="116">' + x.h + 'h</text>'; }).join('') + '</svg>';
  }

  // ---------- 0.9: agenda pelo link iCal (Google Agenda e Outlook têm). O programa baixa; aqui lê e repete os recorrentes.
  var CORES_AGENDA = ['#4f8cff', '#ff7ab6', '#7ee2a0', '#ffb347', '#b18cff'];
  var agendaEventos = [], agendaPorDia = {}, agendaEm = 0, agendaErro = '', agendaBuscando = false;
  function pedirAgenda(forcar) {
    var urls = config.agendas || [];
    if (!urls.length) { agendaEventos = []; agendaPorDia = {}; return; }
    if (agendaBuscando || (!forcar && Date.now() - agendaEm < 15 * 60000)) return;
    agendaBuscando = true; agendaEm = Date.now();
    enviar({ tipo: 'agenda', urls: urls });
    if (!dentroDoApp) agendaBuscando = false;
  }
  function indexarAgenda() {
    agendaPorDia = {};
    agendaEventos.forEach(function (e) {
      var d = new Date(e.ini); d.setHours(0, 0, 0, 0);
      for (var n = 0; n < 62 && d < e.fim; n++) { var k = chaveDia(d); (agendaPorDia[k] = agendaPorDia[k] || []).push(e); d.setDate(d.getDate() + 1); }
    });
    Object.keys(agendaPorDia).forEach(function (k) { agendaPorDia[k].sort(function (a, b) { return (b.dia - a.dia) || (a.ini - b.ini); }); });
  }
  function emFuso(y, mo, d, h, mi, s, tz) {
    // hora "de parede" num fuso (TZID) → instante. Fuso que o navegador não conhece: trata como hora local
    try {
      var palpite = Date.UTC(y, mo, d, h, mi, s);
      var f = new Intl.DateTimeFormat('en-US', { timeZone: tz, hourCycle: 'h23', year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit', second: '2-digit' });
      var p = {}; f.formatToParts(new Date(palpite)).forEach(function (x) { p[x.type] = +x.value; });
      var comoUtc = Date.UTC(p.year, p.month - 1, p.day, p.hour, p.minute, p.second);
      return new Date(palpite - (comoUtc - palpite));
    } catch (e) { return new Date(y, mo, d, h, mi, s); }
  }
  function dataIcs(v, p) {
    var m = /^(\d{4})(\d{2})(\d{2})(?:T(\d{2})(\d{2})(\d{2})(Z)?)?$/.exec((v || '').trim()); if (!m) return null;
    if (!m[4]) { var d = new Date(+m[1], +m[2] - 1, +m[3]); d.diaTodo = true; return d; }
    if (m[7]) return new Date(Date.UTC(+m[1], +m[2] - 1, +m[3], +m[4], +m[5], +m[6]));
    if (p && p.TZID) return emFuso(+m[1], +m[2] - 1, +m[3], +m[4], +m[5], +m[6], p.TZID.replace(/^"|"$/g, ''));
    return new Date(+m[1], +m[2] - 1, +m[3], +m[4], +m[5], +m[6]);
  }
  function durIcs(v) {
    var m = /^P(?:(\d+)W)?(?:(\d+)D)?(?:T(?:(\d+)H)?(?:(\d+)M)?(?:(\d+)S)?)?$/.exec(v || ''); if (!m) return 0;
    return (((+m[1] || 0) * 7 + (+m[2] || 0)) * 86400 + (+m[3] || 0) * 3600 + (+m[4] || 0) * 60 + (+m[5] || 0)) * 1000;
  }
  function textoIcs(v) { return (v || '').replace(/\\n/gi, ' ').replace(/\\([,;\\])/g, '$1').trim(); }
  function expandir(ini, rrule, ate, cb) {
    var r = {}; rrule.split(';').forEach(function (x) { var i = x.indexOf('='); if (i > 0) r[x.slice(0, i).toUpperCase()] = x.slice(i + 1); });
    var intv = Math.max(1, +(r.INTERVAL || 1)), count = r.COUNT ? +r.COUNT : Infinity, fim = ate;
    if (r.UNTIL) { var u = dataIcs(r.UNTIL, {}); if (u) { if (u.diaTodo) u.setHours(23, 59, 59); if (u < fim) fim = u; } }
    var DS = { SU: 0, MO: 1, TU: 2, WE: 3, TH: 4, FR: 5, SA: 6 }, n = 0, guarda = 0;
    function poe(d) { if (d < ini) return true; if (d > fim || n >= count) return false; n++; cb(new Date(d)); return true; }
    function hora(d) { d.setHours(ini.getHours(), ini.getMinutes(), ini.getSeconds(), 0); return d; }
    if (r.FREQ === 'DAILY') { var d = new Date(ini); while (guarda++ < 3000 && poe(d)) { d = new Date(d); d.setDate(d.getDate() + intv); } }
    else if (r.FREQ === 'WEEKLY') {
      var dias = r.BYDAY ? r.BYDAY.split(',').map(function (x) { return DS[x.slice(-2)]; }).filter(function (x) { return x !== undefined; }) : [ini.getDay()];
      dias.sort(); var sem = new Date(ini); sem.setDate(ini.getDate() - ini.getDay());
      while (guarda++ < 1500) { for (var i = 0; i < dias.length; i++) { var w = new Date(sem); w.setDate(sem.getDate() + dias[i]); if (!poe(hora(w))) return; } sem.setDate(sem.getDate() + 7 * intv); }
    } else if (r.FREQ === 'MONTHLY') {
      for (var k = 0; guarda++ < 600; k += intv) {
        var base = new Date(ini.getFullYear(), ini.getMonth() + k, 1), cand = [];
        if (r.BYDAY) r.BYDAY.split(',').forEach(function (x) {
          var mm = /^([+-]?\d)?([A-Z]{2})$/.exec(x); if (!mm) return;
          var lista = []; for (var dd = new Date(base); dd.getMonth() === base.getMonth(); dd.setDate(dd.getDate() + 1)) if (dd.getDay() === DS[mm[2]]) lista.push(hora(new Date(dd)));
          var nth = mm[1] ? +mm[1] : 0;
          if (nth > 0) { if (lista[nth - 1]) cand.push(lista[nth - 1]); } else if (nth < 0) { if (lista[lista.length + nth]) cand.push(lista[lista.length + nth]); } else cand = cand.concat(lista);
        });
        else { var md = new Date(base); md.setDate(r.BYMONTHDAY ? +r.BYMONTHDAY.split(',')[0] : ini.getDate()); if (md.getMonth() === base.getMonth()) cand.push(hora(md)); }
        cand.sort(function (a, b) { return a - b; });
        for (var c = 0; c < cand.length; c++) if (!poe(cand[c])) return;
        if (base > fim) return;
      }
    } else if (r.FREQ === 'YEARLY') {
      for (var a = 0; guarda++ < 120; a += intv) { var y = new Date(ini); y.setFullYear(ini.getFullYear() + a); if (y.getDate() !== ini.getDate()) continue; if (!poe(y)) return; }
    } else poe(new Date(ini));
  }
  function lerIcs(txt, cor) {
    var linhas = txt.replace(/\r\n[ \t]/g, '').replace(/\n[ \t]/g, '').split(/\r?\n/), evs = [], cur = null, trocados = {};
    linhas.forEach(function (l) {
      if (l === 'BEGIN:VEVENT') { cur = { ex: [] }; return; }
      if (l === 'END:VEVENT') { if (cur) evs.push(cur); cur = null; return; }
      if (!cur) return;
      var i = l.indexOf(':'); if (i < 0) return;
      var partes = l.slice(0, i).split(';'), k = partes[0].toUpperCase(), val = l.slice(i + 1), p = {};
      partes.slice(1).forEach(function (x) { var j = x.indexOf('='); if (j > 0) p[x.slice(0, j).toUpperCase()] = x.slice(j + 1); });
      if (k === 'SUMMARY') cur.titulo = textoIcs(val);
      else if (k === 'LOCATION') cur.local = textoIcs(val);
      else if (k === 'DTSTART') { cur.ini = dataIcs(val, p); cur.dia = !!(cur.ini && cur.ini.diaTodo); }
      else if (k === 'DTEND') cur.fim = dataIcs(val, p);
      else if (k === 'DURATION') cur.dur = durIcs(val);
      else if (k === 'RRULE') cur.rrule = val;
      else if (k === 'EXDATE') val.split(',').forEach(function (v) { var d = dataIcs(v, p); if (d) cur.ex.push(+d); });
      else if (k === 'RECURRENCE-ID') cur.rec = dataIcs(val, p);
      else if (k === 'UID') cur.uid = val;
      else if (k === 'STATUS') cur.status = val.toUpperCase();
    });
    evs.forEach(function (e) { if (e.rec && e.uid) (trocados[e.uid] = trocados[e.uid] || []).push(+e.rec); });
    var de = new Date(); de.setMonth(de.getMonth() - 3); var ate = new Date(); ate.setMonth(ate.getMonth() + 13);
    var saida = [];
    evs.forEach(function (e) {
      if (!e.ini || e.status === 'CANCELLED') return;
      var dur = e.fim ? e.fim - e.ini : (e.dur || (e.dia ? 86400000 : 3600000)); if (dur <= 0) dur = e.dia ? 86400000 : 1800000;
      function poe(ini) { var fim = new Date(+ini + dur); if (fim < de || ini > ate) return; saida.push({ ini: ini, fim: fim, dia: e.dia, titulo: e.titulo || '(sem título)', local: e.local || '', cor: cor }); }
      if (!e.rrule || e.rec) { poe(e.ini); return; }
      var fora = e.ex.concat(trocados[e.uid] || []);
      expandir(e.ini, e.rrule, ate, function (d) { if (fora.indexOf(+d) < 0) poe(d); });
    });
    return saida;
  }

  // ---------- 0.9: Prateleira = Copiados (o que você copia) + Arquivos (arraste para a ilha para guardar)
  var copiadosLista = [], recebendo = false;
  function quandoFoi(ms) {
    var s = (Date.now() - ms) / 1000;
    return s < 60 ? 'agora' : s < 3600 ? Math.floor(s / 60) + ' min' : s < 86400 ? Math.floor(s / 3600) + ' h' : Math.floor(s / 86400) === 1 ? 'ontem' : Math.floor(s / 86400) + ' dias';
  }
  function telaPrateleira() {
    var sub = config.pratSub === 'arquivos' ? 'arquivos' : 'copiados';
    var topo = '<div class="prat-topo"><div class="segs prat-segs">' +
      '<button data-prat="copiados" class="' + (sub === 'copiados' ? 'ativa' : '') + '">' + svg('copiados', 15) + 'Copiados</button>' +
      '<button data-prat="arquivos" class="' + (sub === 'arquivos' ? 'ativa' : '') + '">' + svg('arquivos', 15) + 'Arquivos</button></div>' +
      (sub === 'copiados' && copiadosLista.some(function (c) { return !c.fixo; }) ? '<button class="cal-btn texto" data-copiados-limpar>Limpar</button>' : '') + '</div>';
    if (sub === 'copiados') {
      var l = copiadosLista;
      if (!l.length) return topo + '<div class="prat-vazio">' + svg('copiados', 30) + '<b>O que você copiar aparece aqui</b><span class="fraco">Texto, links e imagens. Clique para copiar de novo; fixe o que quiser guardar.</span></div>';
      return topo + '<div class="copiados9 rolagem">' + l.map(function (c) {
        var ic = c.tipo === 'link' ? 'link' : c.tipo === 'imagem' ? 'imagem' : 'texto';
        return '<div class="cp9' + (c.fixo ? ' fixo' : '') + '" role="button" tabindex="0" data-copiar="' + esc(c.id) + '" aria-label="Copiar de novo">' +
          '<span class="cp9-tipo">' + svg(ic, 12) + (c.tipo === 'link' ? 'Link' : c.tipo === 'imagem' ? 'Imagem' : 'Texto') + ' · ' + quandoFoi(c.quando) + (c.fixo ? svg('alfinete', 12, true) : '') + '</span>' +
          (c.tipo === 'imagem' ? '<span class="cp9-img" style="background-image:url(' + c.mini + ')"></span>' : '<p>' + esc(c.texto) + '</p>') +
          '<span class="cp9-acoes"><button data-copiado-fixar="' + esc(c.id) + '" aria-label="' + (c.fixo ? 'Desafixar' : 'Fixar') + '" data-dica="' + (c.fixo ? 'Desafixar' : 'Fixar') + '">' + svg('alfinete', 13, c.fixo) + '</button><button data-copiado-tirar="' + esc(c.id) + '" aria-label="Tirar" data-dica="Tirar">' + svg('x', 13) + '</button></span></div>';
      }).join('') + '</div><div class="prat-aviso" id="prat-aviso" hidden>Copiado de novo</div>';
    }
    var arqs = arqsAtuais(), nuvem = noDrive();
    return topo + '<div class="arquivos9"><div class="solta9' + (recebendo ? ' recebendo' : '') + '">' + svg(nuvem ? 'nuvem' : 'soltar', 30) + '<b>' + (copiandoDrive ? 'Copiando para o Google Drive…' : 'Arraste arquivos para cá') + '</b><span class="fraco">' +
      (nuvem ? 'Ficam salvos no seu Google Drive, na pasta Ilhota (o original continua onde estava). Também vale soltar em cima da ilha fechada.' : 'Também vale soltar em cima da ilha fechada. Eles ficam aqui até você tirar; clique para abrir, arraste para fora para usar.') + '</span>' +
      (nuvem ? '<button class="cal-btn texto" data-prat-pasta>' + svg('pasta', 14) + 'Abrir a pasta no Drive</button>' : '') + '</div>' +
      '<div class="arqs9 rolagem">' + (arqs.length ? arqs.map(function (a, i) {
        var some = !nuvem && arquivosSumiram[a.caminho];
        if (nuvem && tirandoArq === a.caminho) return '<div class="arq9 tirar9"><span class="arq9-t"><b>Tirar “' + esc(a.nome) + '”?</b><span>Sai da pasta Ilhota do Drive (fica 30 dias na lixeira do Drive)</span></span><button class="botao" data-arq-tirar-sim="' + i + '">Tirar</button><button class="botao" data-arq-tirar-nao>Cancelar</button></div>';
        return '<div class="arq9' + (some ? ' sumiu' : '') + '" data-arq="' + i + '" role="button" tabindex="0"><span class="arq9-ic" style="' + corArquivo(a) + '">' + svg(iconeArquivo(a), 18, true) + '</span>' +
          '<span class="arq9-t"><b>' + esc(a.nome) + '</b><span>' + (some ? 'Não encontrei mais este arquivo' : (a.pasta ? 'Pasta' : tamanho(a.tam)) + (a.onde ? ' · ' + esc(a.onde) : nuvem && a.em ? ' · ' + diaCurto(a.em) : '')) + '</span></span>' +
          '<span class="cp9-acoes"><button data-arq-pasta="' + i + '" aria-label="Mostrar na pasta" data-dica="Mostrar na pasta">' + svg('pasta', 14) + '</button><button data-arq-tirar="' + i + '" aria-label="Tirar da Prateleira" data-dica="Tirar da Prateleira">' + svg('x', 13) + '</button></span></div>';
      }).join('') : '<span class="fraco" style="font-size:13px;padding:6px">Nada guardado ainda.</span>') + '</div></div>';
  }
  // O Windows costuma devolver a mesma lista duas vezes após copiar. Mantém os cartões
  // existentes, a rolagem e o aviso de cópia; só insere/atualiza o que realmente mudou.
  function receberCopiados(l) {
    l = Array.isArray(l) ? l : [];
    if (JSON.stringify(l) === JSON.stringify(copiadosLista)) return;
    copiadosLista = l;
    if (!aberta || config.aba !== 'prateleira' || config.pratSub === 'arquivos') return;
    var atual = conteudo.querySelector('.copiados9');
    if (!atual || !l.length) { desenharConteudo(); return; }
    var t = document.createElement('template'); t.innerHTML = telaPrateleira();
    var nova = t.content.querySelector('.copiados9');
    if (!nova) { desenharConteudo(); return; }
    var topo = conteudo.querySelector('.prat-topo'), topoNovo = t.content.querySelector('.prat-topo');
    var limpar = topo.querySelector('[data-copiados-limpar]'), limparNovo = topoNovo.querySelector('[data-copiados-limpar]');
    if (limpar && !limparNovo) limpar.remove();
    else if (!limpar && limparNovo) topo.appendChild(limparNovo);
    var anteriores = new Map(Array.from(atual.children).map(function (c) { return [c.dataset.copiar, c]; }));
    var foco = document.activeElement, scroll = atual.scrollTop;
    Array.from(nova.children).forEach(function (n, i) {
      var id = n.dataset.copiar, velho = anteriores.get(id), el = velho || n;
      if (velho) {
        anteriores.delete(id);
        velho.style.animation = 'none'; // também não anima um cartão existente ao mudar de ordem
        if (velho.className !== n.className) velho.className = n.className;
        if (velho.innerHTML !== n.innerHTML) velho.innerHTML = n.innerHTML;
      }
      if (atual.children[i] !== el) atual.insertBefore(el, atual.children[i] || null);
    });
    anteriores.forEach(function (n) { n.remove(); });
    atual.scrollTop = scroll;
    if (foco && atual.contains(foco) && document.activeElement !== foco) foco.focus({ preventScroll: true });
  }
  var arquivosSumiram = {}, prat = null, copiandoDrive = false, tirandoArq = null;
  // 0.11: com o Google Drive, a lista é a pasta Meu Drive\Ilhota (vem do C#); sem ele, a lista antiga (só caminhos)
  function noDrive() { return !!(prat && prat.modo === 'drive'); }
  function arqsAtuais() { return noDrive() ? (prat.itens || []) : (config.prateleira || []); }
  function diaCurto(ms) { var d = new Date(ms), h = new Date(); return d.toDateString() === h.toDateString() ? 'hoje' : d.toLocaleDateString('pt-BR', { day: 'numeric', month: 'short' }); }
  function tamanho(b) { return b >= 1048576 ? (b / 1048576).toFixed(1).replace('.', ',') + ' MB' : b >= 1024 ? Math.round(b / 1024) + ' KB' : (b || 0) + ' B'; }
  function extDe(a) { var m = /\.([a-z0-9]+)$/i.exec(a.nome || ''); return m ? m[1].toLowerCase() : ''; }
  function iconeArquivo(a) {
    if (a.pasta) return 'pasta'; var e = extDe(a);
    if (e === 'pdf') return 'pdf';
    if (/^(png|jpe?g|gif|webp|bmp|svg|heic)$/.test(e)) return 'arq-imagem';
    if (/^(xlsx?|csv|ods)$/.test(e)) return 'planilha';
    if (/^(docx?|odt|rtf|txt|md)$/.test(e)) return 'doc';
    if (/^(zip|rar|7z|tar|gz)$/.test(e)) return 'zip';
    if (/^(mp4|mkv|mov|avi|webm)$/.test(e)) return 'video';
    if (/^(mp3|wav|flac|ogg|m4a)$/.test(e)) return 'audio';
    return 'arquivo';
  }
  function corArquivo(a) {
    var i = iconeArquivo(a), c = { pdf: ['#3a1f1f', '#ff8a8a'], 'arq-imagem': ['#1f2a3a', '#8ab4ff'], planilha: ['#1f3a26', '#7ee2a0'], doc: ['#1f2740', '#8fb0ff'], zip: ['#3a321f', '#ffd36b'], video: ['#341f3a', '#d99bff'], audio: ['#3a1f33', '#ff9bd6'], pasta: ['#3a321f', '#ffd36b'] }[i] || ['#26262a', '#cfcfd4'];
    return 'background:' + c[0] + ';color:' + c[1];
  }
  function guardarArquivos(l) {
    var p = config.prateleira = config.prateleira || [];
    l.forEach(function (a) { if (!p.some(function (x) { return x.caminho === a.caminho; })) p.unshift({ caminho: a.caminho, nome: a.nome, tam: a.tam, pasta: a.pasta, onde: a.onde, em: Date.now() }); });
    config.prateleira = p.slice(0, 60); salvar();
  }
  // arrastar um arquivo da Prateleira para fora (o Windows faz o arrasto de verdade)
  var arrastoArq = null;
  conteudo.addEventListener('pointerdown', function (e) {
    var it = e.target.closest('[data-arq]'); if (!it || e.button !== 0 || e.target.closest('button')) return;
    arrastoArq = { i: +it.dataset.arq, x: e.clientX, y: e.clientY };
  });
  document.addEventListener('pointermove', function (e) {
    if (!arrastoArq || Math.hypot(e.clientX - arrastoArq.x, e.clientY - arrastoArq.y) < 8) return;
    var a = arqsAtuais()[arrastoArq.i]; arrastoArq = null; arrastouArq = true;
    if (a) enviar({ tipo: 'arrastarArquivo', caminho: a.caminho });
  });
  document.addEventListener('pointerup', function () { arrastoArq = null; setTimeout(function () { arrastouArq = false; }, 0); });
  var arrastouArq = false;

  // ---------- 0.9: Lembrete (Ajustes > Lembrete): de tempos em tempos desce da ilha com o seu texto e imagem
  var lembreteUltimo = Date.now(), lembrando = false, lembreteTimer = null;
  var lembreteEl = document.createElement('div');
  lembreteEl.className = 'lembrete9'; lembreteEl.id = 'lembrete'; lembreteEl.hidden = true;
  ilha.appendChild(lembreteEl);
  function lembreteCfg() { return config.lembrete || { ligado: false, min: 30, texto: '', imagem: '' }; }
  function mostrarLembrete() {
    var l = lembreteCfg();
    if (aberta || buscando || notificando || bandejando || ilha.classList.contains('escondida')) return false;
    if (avisando) tirarToast(true);
    if (autoEscondida) mostrarAuto();
    lembrando = true;
    lembreteEl.innerHTML = '<span class="lb-foto"' + (l.imagem ? ' style="background-image:url(' + l.imagem + ')"' : '') + '>' + (l.imagem ? '' : svg('coracao', 30, true)) + '</span>' +
      '<div class="lb-t"><span>LEMBRETE · a cada ' + (l.min || 30) + ' min</span><b>' + esc(l.texto || 'Hora da pausa') + '</b><div class="lb-b"><button data-lembrete="feito">Feito</button><button data-lembrete="adiar">Mais 10 min</button></div></div>';
    lembreteEl.hidden = false;
    enviar({ tipo: 'forma', partes: [parteDe(area(460, 104), 28)] });
    enviar({ tipo: 'topo' });
    ilha.classList.remove('fechada'); ilha.classList.add('lembrando');
    clearTimeout(lembreteTimer); lembreteTimer = setTimeout(function () { tirarLembrete(); }, 120000);
    return true;
  }
  function tirarLembrete(rapido) {
    if (!lembrando) return;
    lembrando = false; clearTimeout(lembreteTimer);
    ilha.classList.remove('lembrando'); ilha.classList.add('fechando', 'fechada');
    setTimeout(function () { ilha.classList.remove('fechando'); if (!lembrando) { lembreteEl.hidden = true; if (fechadaParada()) medirEnviar(); } }, rapido ? 0 : 520);
  }
  lembreteEl.addEventListener('click', function (e) {
    var b = e.target.closest('[data-lembrete]'); if (!b) return;
    var l = lembreteCfg();
    if (b.dataset.lembrete === 'adiar') lembreteUltimo = Date.now() - Math.max(0, (l.min || 30) - 10) * 60000; else lembreteUltimo = Date.now();
    tirarLembrete();
  });
  setInterval(function () {
    var l = lembreteCfg(); if (!l.ligado || lembrando) return;
    if (Date.now() - lembreteUltimo >= Math.max(1, l.min || 30) * 60000 && mostrarLembrete()) lembreteUltimo = Date.now();
  }, 20000);
  var salvarTimer = null;
  function salvarDepois() { clearTimeout(salvarTimer); salvarTimer = setTimeout(salvar, 500); }

  // ---------- Início: apps abertos e Fixados (atalhos que só aparecem com a ilha aberta)
  var escolhendoFixado = false, buscaFixado = '';
  function appDoIndice(nome) {
    var n = norm(nome); if (!n) return null;
    return indiceApps.filter(function (a) { return norm(a.nome) === n; })[0] || indiceApps.filter(function (a) { var x = norm(a.nome); return x.indexOf(n) === 0 || n.indexOf(x) === 0; })[0] || null;
  }
  function appsInicioHtml() {
    var itens = itensBarra('inicio').map(function (it) { return itemHtml(it, 'ai-ic'); }).join('');
    return '<button class="ai-mais" data-novo-fixado aria-label="Fixar um app" data-dica="Fixar um app">' + svg('mais', 13) + '</button>' +
      '<div class="rolo rolo-inicio" id="rolo-inicio"><div class="rolo-lista">' + (itens || '<span class="fraco" style="font-size:13px">Clique com o botão direito num app para fixar, ou no + aqui no canto.</span>') + '</div></div>';
  }
  function telaEscolherFixado() {
    var b = norm(buscaFixado.trim()), fix = config.fixados || [];
    var lista = indiceApps.filter(function (a) { return !fix.some(function (f) { return f.id === a.id; }) && (!b || pontos(a.nome, b) > 0); })
      .sort(function (x, y) { return (b ? pontos(y.nome, b) - pontos(x.nome, b) : 0) || x.nome.localeCompare(y.nome); }).slice(0, 60);
    return '<div class="card" style="display:flex;flex-direction:column;gap:12px;flex:1;min-height:0">' +
      '<div style="display:flex;align-items:center;gap:10px"><button class="cal-btn" data-voltar-fixado aria-label="Voltar">' + svg('voltar', 16) + '</button><b style="font-size:16px;flex:1">Fixar um app</b></div>' +
      '<label class="busca-campo" style="height:44px;background:var(--card2)"><span>' + svg('busca', 18) + '</span><input id="busca-fixado" autocomplete="off" spellcheck="false" placeholder="Procurar app" value="' + esc(buscaFixado) + '"></label>' +
      '<div class="fixar-grade rolagem">' + (lista.length ? lista.map(function (a) {
        return '<button class="fixar-item" data-escolher-fixado="' + esc(a.id) + '" data-nome="' + esc(a.nome) + '"><span class="ic"' + (a.icone ? ' style="background-image:url(' + a.icone + ')"' : '') + '></span><span>' + esc(a.nome) + '</span></button>';
      }).join('') : '<span class="fraco" style="font-size:13px">' + (indiceApps.length ? 'Nada encontrado.' : 'Montando a lista de apps…') + '</span>') + '</div></div>';
  }
  function desenharAppsInicio() { var el = document.getElementById('inicio-apps'); if (el) { el.innerHTML = appsInicioHtml(); atualizarRolo(document.getElementById('rolo-inicio')); } }
  function fixar(id, nome) { var f = fixados(), x = f.filter(function (z) { return z.id === id; })[0]; if (x) x.inicio = true; else f.push({ id: id, nome: nome, inicio: true, pilula: false }); config.fixados = f; salvar(); }

  // ---------- letra (LRCLIB): linhas com tempo; a linha de agora fica clara e vai rolando
  function letraHtml() {
    if (!sp || !sp.tem) return '<span class="fraco" style="font-size:13px;padding:8px">Nada tocando.</span>';
    if (!spLetra || spLetra.chave !== sp.titulo + '|' + sp.artista) return '<span class="fraco" style="font-size:13px;padding:8px">Procurando a letra…</span>';
    var tr = config.traduzir !== false && spLetra.traducao ? spLetra.traducao : null;
    function sub(i) { return tr && tr[i] ? '<small>' + esc(tr[i]) + '</small>' : ''; }
    if (spLetra.linhas && spLetra.linhas.length) return '<div class="letra" id="letra">' + spLetra.linhas.map(function (l, i) { return '<p data-t="' + l.t + '">' + (esc(l.texto) || '♪') + sub(i) + '</p>'; }).join('') + '</div>';
    if (spLetra.texto) return '<div class="letra">' + spLetra.texto.split('\n').map(function (l, i) { return '<p style="color:var(--texto)">' + (esc(l) || '&nbsp;') + sub(i) + '</p>'; }).join('') + '</div>';
    return '<span class="fraco" style="font-size:13px;padding:8px">Não achei a letra desta música.</span>';
  }
  var linhaAntes = -1;
  function marcarLetra(pos) {
    var ps = document.querySelectorAll('#letra p'); if (!ps.length) return;
    var atual = -1;
    for (var i = 0; i < ps.length; i++) { if (parseFloat(ps[i].dataset.t) <= pos + 0.3) atual = i; else break; }
    if (atual === linhaAntes && (atual < 0 || ps[atual].className === 'agora')) return;
    linhaAntes = atual;
    ps.forEach(function (p, i) { p.className = i < atual ? 'passou' : i === atual ? 'agora' : ''; });
    var caixa = document.getElementById('sp-direita');
    if (caixa && atual >= 0) {
      // deixa a linha de agora no meio da caixa (no começo da música ela fica onde está até chegar no meio)
      var rc = caixa.getBoundingClientRect(), rl = ps[atual].getBoundingClientRect();
      var alvo = caixa.scrollTop + (rl.top - rc.top) - (caixa.clientHeight / 2 - rl.height / 2);
      caixa.scrollTo({ top: Math.max(0, alvo), behavior: 'smooth' });
    }
  }
  function pedirLetra() { if (sp && sp.tem) enviar({ tipo: 'spotifyLetra', titulo: sp.titulo, artista: sp.artista, album: sp.album || '', dur: sp.dur || 0 }); }

  // ---------- Conversas: WhatsApp, Discord, Teams e Slack (os sites oficiais, aqui dentro; cada um fica logado)
  var CONVERSAS = [['whatsapp', 'zap', 'WhatsApp'], ['discord', 'discord', 'Discord'], ['teams', 'teams', 'Teams'], ['slack', 'slack', 'Slack']];
  function telaConversas() {
    var f = config.fonteConversa = fonteLigada('whatsapp', config.fonteConversa || 'whatsapp'), nome = 'WhatsApp';
    var botoes = CONVERSAS.filter(function (c) { return subLigada(c[0]); }).map(function (c) { if (c[0] === f) nome = c[2]; return '<button class="fonte' + (c[0] === f ? ' ativa' : '') + '" data-conversa="' + c[0] + '">' + svg(c[1], 16, true) + c[2] + '</button>'; }).join('');
    var umaSo = SUBS.whatsapp.filter(function (x) { return subLigada(x[0]); }).length <= 1;
    var soltar = '<button class="fonte soltar" data-flutuar="' + f + '">' + svg('pip', 16) + 'Soltar</button>';
    return '<div style="display:flex;flex-direction:column;gap:12px;flex:1;min-height:0"><div style="display:flex;align-items:center;gap:8px">' + (umaSo ? '' : '<div class="fontes">' + botoes + '</div>') + '<span style="flex:1"></span>' + soltar + '</div>' +
      '<div class="web-area" id="web-area">Abrindo o ' + nome + '…</div></div>';
  }

  // ---------- Música: Spotify (pela API, com a nossa cara) ou YouTube Music (o site, aqui dentro)
  var sp = null, spListas = null, spBusca = null, spConectando = false, buscaTimer = null, spTexto = '', spAbaDir = 'listas', spFila = null, spLetra = null;
  function telaMusica() {
    var fonte = config.fonteMusica = fonteLigada('musica', config.fonteMusica || 'spotify');
    var topo = '<div style="display:flex;align-items:center;gap:12px"><div class="fontes">' +
      (subLigada('spotify') ? '<button class="fonte' + (fonte === 'spotify' ? ' ativa' : '') + '" data-fonte="spotify">' + svg('spotify', 16, true) + 'Spotify</button>' : '') +
      (subLigada('ytmusic') ? '<button class="fonte' + (fonte === 'ytmusic' ? ' ativa' : '') + '" data-fonte="ytmusic">' + svg('yt', 16, true) + 'YouTube Music</button>' : '') + '</div><span style="flex:1"></span>' +
      '</div>';
    // Spotify e YouTube Music: os sites oficiais, aqui dentro (o som sai da própria Ilhota)
    var extras = '<button class="fonte soltar" data-letra-flutuante>' + svg('letra-mic', 16) + 'Letra</button>' +
      '<button class="fonte soltar" data-flutuar="' + fonte + '">' + svg('pip', 16) + 'Soltar</button>';
    if (SUBS.musica.filter(function (x) { return subLigada(x[0]); }).length <= 1) topo = '<div style="display:flex;align-items:center;gap:8px"><span style="flex:1"></span>' + extras + '</div>';
    else topo = topo.replace('<span style="flex:1"></span>', '<span style="flex:1"></span>' + extras);
    return '<div style="display:flex;flex-direction:column;gap:12px;flex:1;min-height:0">' + topo + '<div class="web-area" id="web-area">Abrindo o ' + (fonte === 'ytmusic' ? 'YouTube Music' : 'Spotify') + '…</div></div>';
    var corpo;
    if (!sp) corpo = '<div class="em-breve"><span class="fraco">Carregando…</span></div>';
    else if (!sp.conectado) corpo = '<div class="em-breve"><span class="icone">' + svg('spotify', 30, true) + '</span><b style="font-size:18px">Ligar o Spotify à Ilhota</b>' +
      '<span class="fraco" style="font-size:14px;max-width:420px;line-height:1.5">Abre o site do Spotify no navegador para você autorizar. É uma vez só. O som continua saindo pelo app do Spotify.</span>' +
      '<button class="botao principal" id="sp-conectar">' + (spConectando ? 'Esperando você autorizar no navegador…' : 'Conectar o Spotify') + '</button></div>';
    else {
      var m = sp.tem ? sp : null;
      var agora = '<div class="card" style="display:flex;gap:18px;min-width:0">' +
        '<span class="capa" style="width:200px;height:200px;align-self:center;' + (m && m.capa ? 'background-image:url(' + esc(m.capa) + ')' : '') + '">' + (m && m.capa ? '' : svg('musica', 48)) + '</span>' +
        '<div style="display:flex;flex-direction:column;gap:6px;flex:1;min-width:0"><span class="rotulo">' + (m ? 'TOCANDO AGORA' + (m.aparelho ? ' · ' + esc(m.aparelho).toUpperCase() : '') : 'NADA TOCANDO') + '</span>' +
        '<b class="reticencias" style="font-size:22px">' + (m ? esc(m.titulo) : 'Escolha uma playlist') + '</b><span class="reticencias fraco" style="font-size:14px">' + (m ? esc(m.artista) + (m.album ? ' · ' + esc(m.album) : '') : 'ou busque uma música') + '</span>' +
        '<span style="flex:1"></span>' + (m ? barraTempo(m, 'sp') + tocadorHtml(m, 'sp') : '') + '</div></div>';
      var buscando = !!(spBusca && spBusca.q && spTexto);
      var lista = buscando ? (spBusca.itens || []) : spAbaDir === 'fila' ? (spFila || []) : (spListas || []);
      var itens = lista.map(function (x) {
        var capa = x.curtidas ? '<span class="capa" style="background:var(--cor);color:var(--cor-txt)">' + svg('coracao', 20, true) + '</span>' : '<span class="capa"' + (x.capa ? ' style="background-image:url(' + esc(x.capa) + ')"' : '') + '>' + (x.capa ? '' : svg('lista', 18)) + '</span>';
        var sub = x.sub || (x.total != null ? x.total + ' músicas' : '');
        var acao = !buscando && spAbaDir === 'fila' ? 'data-pular="' + (lista.indexOf(x) + 1) + '" data-uri="' + esc(x.uri) + '"' : 'data-tocar="' + esc(x.uri) + '"';
        return '<button class="item-lista" ' + acao + '>' + capa + '<span style="display:flex;flex-direction:column;gap:2px;min-width:0"><b class="reticencias" style="font-size:14px">' + esc(x.nome) + '</b><span class="reticencias fraco" style="font-size:12px">' + esc(sub) + '</span></span></button>';
      }).join('') || '<span class="fraco" style="font-size:13px;padding:8px">' + ((spAbaDir === 'fila' ? spFila : spListas) === null && !buscando ? 'Carregando…' : buscando ? 'Nada encontrado.' : spAbaDir === 'fila' ? 'A fila está vazia.' : 'Nenhuma playlist.') + '</span>';
      if (!buscando && spAbaDir === 'letra') itens = letraHtml();
      var abasDir = buscando ? '<span class="rotulo" style="flex:1;padding-left:4px">RESULTADOS</span>' :
        '<div class="abas-mini" style="flex:1">' + [['listas', 'PLAYLISTS'], ['fila', 'PRÓXIMAS'], ['letra', 'LETRA']].map(function (a) {
          return '<button class="aba-mini' + (spAbaDir === a[0] ? ' ativa' : '') + '" data-sp-aba="' + a[0] + '">' + a[1] + '</button>'; }).join('') + '</div>';
      corpo = '<div class="grade" style="grid-template-columns:minmax(0,1.2fr) minmax(0,1fr);flex:1;min-height:0">' + agora +
        '<div class="card rola" id="sp-direita" style="display:flex;flex-direction:column;gap:2px;padding:14px"><div class="cabeca-fixa" style="display:flex;align-items:center;gap:6px;padding-bottom:8px">' + abasDir +
        (spAbaDir === 'letra' && !buscando && spLetra && spLetra.traducao ? '<button class="aba-mini' + (config.traduzir !== false ? ' ativa' : '') + '" id="sp-traduzir" data-dica="Mostrar a tradução">PT</button>' : '') +
        '<button class="cal-btn texto" id="sp-desconectar" data-dica="Desligar o Spotify da Ilhota">' + svg('sair', 14) + '</button></div>' + itens + '</div></div>';
    }
    return '<div style="display:flex;flex-direction:column;gap:12px;flex:1;min-height:0">' + topo + corpo + '</div>';
  }

  // ---------- sites (WhatsApp, YouTube Music): a página diz onde fica a janelinha do site
  var animando = false, animTimer = null;
  // 0.16.8: o site (música/conversas) só aparece quando a ilha termina de crescer; se a animação não acontecer
  // (Barra completa, altura travada) ele aparecia nunca — agora, no máximo 0,7 s depois, aparece de qualquer jeito
  function marcarAnimando() { animando = true; clearTimeout(animTimer); animTimer = setTimeout(function () { if (animando) { animando = false; areaSite(); medirEnviar(); } }, 700); }
  function areaSite() {
    var el = document.getElementById('web-area');
    var site = !aberta || animando || !el ? null : config.aba === 'whatsapp' ? (config.fonteConversa || 'whatsapp') : config.aba === 'musica' ? (config.fonteMusica || 'spotify') : null;
    if (site && flutuantes.indexOf(site) >= 0) {
      // está numa janela solta: aqui só mostra o aviso com o botão de trazer de volta
      if (!el.querySelector('.solta-aviso')) el.innerHTML = '<div class="solta-aviso">' + svg('pip', 22) + '<b>Está numa janela solta</b><button class="fonte soltar" data-voltar-site="' + site + '">' + svg('pra-ilha', 16) + 'Trazer para a ilha</button></div>';
      site = null;
    }
    if (!site) { enviar({ tipo: 'site', site: null }); return; }
    var r = el.getBoundingClientRect(), k = window.devicePixelRatio || 1;
    enviar({ tipo: 'site', site: site, x: Math.round(r.left * k), y: Math.round(r.top * k), w: Math.round(r.width * k), h: Math.round(r.height * k) });
  }

  // ---------- aviso rápido dentro do painel
  function aviso(t) {
    var a = document.createElement('div'); a.className = 'aviso'; a.setAttribute('role', 'status'); a.textContent = t;
    painel.appendChild(a); setTimeout(function () { a.remove(); }, 4500);
  }

  function quandoConferiu(iso) {
    if (!iso) return '';
    var d = new Date(iso), h = new Date(), ontem = new Date(); ontem.setDate(h.getDate() - 1);
    var hora = dois(d.getHours()) + ':' + dois(d.getMinutes());
    if (d.toDateString() === h.toDateString()) return 'Última verificação: hoje às ' + hora;
    if (d.toDateString() === ontem.toDateString()) return 'Última verificação: ontem às ' + hora;
    return 'Última verificação: ' + d.getDate() + '/' + (d.getMonth() + 1) + ' às ' + hora;
  }
  // Ajustes (0.17): menu de seções à esquerda; Ilha e Painel têm partes no topo. config.secaoAjustes guarda a página final.
  var SECOES = [
    ['ilha', 'ilha-f', 'Ilha'], ['dock', 'dock', 'Dock'], ['painel', 'ilha-a', 'Painel'], ['cores', 'pincel', 'Cores'],
    ['notificacoes', 'sino', 'Notificações'], ['assistente', 'claude', 'Assistente'], ['lugar', 'janelas', 'Windows'], ['sistema', 'engrenagem', 'Sistema']
  ];
  var PARTES = {
    ilha: [['formato', 'Formato'], ['pecas', 'Peças'], ['tamanho', 'Tamanho'], ['posicao', 'Posição']],
    painel: [['telainicio', 'Início'], ['abas', 'Abas'], ['agenda', 'Agenda e tempo'], ['prateleira', 'Prateleira'], ['lembrete', 'Lembrete']]
  };
  // nomes usados até a 0.16 → onde ficaram
  var SECAO_NOVA = { fechada: 'formato', aberta: 'abas', aparencia: 'cores', tela: 'posicao', inicio: 'sistema', bandeja: 'sistema', atualizacoes: 'sistema' };
  function grupoDaSecao(sec) {
    for (var g in PARTES) if (g === sec || PARTES[g].some(function (x) { return x[0] === sec; })) return g;
    return SECOES.some(function (x) { return x[0] === sec; }) ? sec : 'ilha';
  }
  // página final de um nome qualquer (antigo, seção ou parte); clicar numa seção volta à última parte vista nela
  function paginaAjustes(nome) {
    var sec = SECAO_NOVA[nome] || nome || 'formato', g = grupoDaSecao(sec), l = PARTES[g];
    if (!l) return g;
    if (l.some(function (x) { return x[0] === sec; })) return sec;
    var ult = (config.ajustesParte || {})[g];
    return l.some(function (x) { return x[0] === ult; }) ? ult : l[0][0];
  }
  function emBreve08(itens) {
    return '<div class="card" style="display:flex;flex-direction:column;gap:10px"><span class="rotulo">EM BREVE (0.8)</span>' +
      itens.map(function (t) { return '<span style="font-size:14px;line-height:1.5">' + t + '</span>'; }).join('') + '</div>';
  }
  // Cartão com duas opções (segmentos) para uma chave de config verdadeiro/falso
  function cartaoEscolha(rotulo, chave, opcoes, ajuda) {
    var v = !!config[chave];
    return '<div class="card" style="display:flex;flex-direction:column;gap:10px"><span class="rotulo">' + rotulo + '</span><div class="segs">' +
      opcoes.map(function (o) { return '<button data-escolha="' + chave + '" data-valor="' + o[0] + '" class="' + (o[0] === v ? 'ativa' : '') + '">' + o[1] + '</button>'; }).join('') +
      '</div><span class="fraco" style="font-size:13px;line-height:1.5">' + ajuda + '</span></div>';
  }
  // Linha com chave liga/desliga (nossa, nada do Windows)
  function linhaChave(rotulo, tipo, id, ligada, filha) {
    return '<button class="linha-chave' + (filha ? ' filha' : '') + '" data-chave="' + tipo + '" data-id="' + id + '" role="switch" aria-checked="' + ligada + '">' +
      '<span class="lc-rotulo">' + rotulo + '</span><i class="chave' + (ligada ? ' ligada' : '') + '"></i></button>';
  }
  function emBreve(itens) {
    return '<div class="card" style="display:flex;flex-direction:column;gap:10px"><span class="rotulo">EM BREVE (0.6)</span>' +
      itens.map(function (t) { return '<span style="font-size:14px;line-height:1.5">' + t + '</span>'; }).join('') + '</div>';
  }
  function secaoAntiga(sec) {
    if (sec === 'aparencia') {
      var marcada = false;
      var bolas = CORES.concat(minhasCores().map(function (c) { return ['Sua cor ' + c, c, 1]; })).map(function (c) {
        var m = c[1].toUpperCase() === String(config.cor).toUpperCase(); if (m) marcada = true;
        var bt = '<button class="cor' + (m ? ' marcada' : '') + '" data-cor="' + c[1] + '" aria-label="' + c[0] + '" data-dica="' + c[0] + '" style="background:' + c[1] + '"></button>';
        return c[2] ? '<span class="cor-minha">' + bt + '<button class="cor-tira" data-cor-tira="' + c[1] + '" aria-label="Tirar esta cor">' + svg('x', 9) + '</button></span>' : bt;
      }).join('');
      return '<div class="card" style="display:flex;flex-direction:column;gap:14px"><span class="rotulo">COR DE DESTAQUE</span><div class="cores">' + bolas +
        '<button class="cor-outra' + (marcada ? '' : ' marcada') + '" id="outra-cor" aria-expanded="' + seletorAberto + '">' + (marcada ? svg('mais', 14) : '<span class="amostra"></span>') + 'Outra cor</button></div>' +
        (seletorAberto ? seletorHtml() : '<span class="fraco" style="font-size:13px;line-height:1.5">Muda os olhinhos, a aba marcada e os botões principais.</span>') + '</div>' +
        '';
    }
    if (sec === 'ilha') {
      var modo = modoIlha(), lg = lugarAtual();
      var AJUDA_MODO = { reservar: 'Os apps não passam por baixo da ilha.', porCima: 'Os apps usam a tela inteira e a ilha fica por cima.', esconder: 'A ilha some; encoste o mouse na borda da tela para ela aparecer.' };
      if (notch()) return cartao('', dockLigada() ? '' : linhaOpcoes('Lugar', segsHtml('data-casa', [['topo', 'Em cima'], ['baixo', 'Embaixo']], lg.casa)), '<span class="fraco aj-ajuda">A ilha pequena fica presa na borda, por cima dos apps, e não tira espaço deles.</span>');
      return cartao('', (dockLigada() ? '' : linhaOpcoes('Lugar', segsHtml('data-casa', [['topo', 'Em cima'], ['baixo', 'Embaixo']], lg.casa))) +
        (lg.solta ? '<div class="aj-linha"><span class="fraco">A ilha está solta na tela.</span><button class="botao" data-voltar-casa>Voltar para o lugar</button></div>' : '') +
        linhaOpcoes('Com os apps', segsHtml('data-modo', [['reservar', 'Reservar espaço'], ['porCima', 'Por cima'], ['esconder', 'Esconder sozinha']], modo), AJUDA_MODO[modo]) + (modo === 'reservar' && !lg.solta ? faixaHtml() : '') +
        linhaOpcoes('Arrastar', segsHtml('data-escolha="semArrastar" data-valor', [['false', 'Pode arrastar'], ['true', 'Fixa']], String(!!config.semArrastar)), 'Segure a ilha fechada e leve para outro lugar. Dois cliques nos olhinhos e ela volta.'));
    }
    if (sec === 'agenda') {
      var g = config.cidadeGeo, ags = config.agendas || [];
      return '<div class="card" style="display:flex;flex-direction:column;gap:10px"><span class="rotulo">TEMPO</span>' +
        '<div class="linha-campo"><span class="ic-campo">' + svg('local', 16) + '</span><input id="campo-cidade" class="campo" autocomplete="off" spellcheck="false" placeholder="Sua cidade" value="' + esc(cidadeAtual()) + '"><button class="botao" data-cidade-salvar>Usar</button></div><div id="cidades" class="cidades" role="listbox" aria-label="Cidades" hidden></div>' +
        '<span class="fraco" style="font-size:13px;line-height:1.5">' + (tempoErro ? esc(tempoErro) : g ? 'Mostrando o tempo de ' + esc(g.nome) + (g.uf ? ', ' + esc(g.uf) : '') + '. Previsão do Open-Meteo (grátis, sem conta).' : 'Previsão do Open-Meteo (grátis, sem conta).') + '</span></div>' +
        '<div class="card" style="display:flex;flex-direction:column;gap:10px"><span class="rotulo">AGENDA (GOOGLE OU OUTLOOK)</span>' +
        ags.map(function (u, i) { return '<div class="agenda-link"><i style="background:' + CORES_AGENDA[i % CORES_AGENDA.length] + '"></i><span class="reticencias">' + esc(u.replace(/^https?:\/\//, '').slice(0, 70)) + '</span><button class="cal-btn" data-agenda-tirar="' + i + '" aria-label="Tirar esta agenda">' + svg('x', 13) + '</button></div>'; }).join('') +
        '<div class="linha-campo"><span class="ic-campo">' + svg('link', 16) + '</span><input id="campo-agenda" class="campo" autocomplete="off" spellcheck="false" placeholder="Cole o link da agenda (iCal)"><button class="botao" data-agenda-add>Adicionar</button></div>' +
        (agendaErro ? '<span style="font-size:13px;color:#ff8a8a">' + esc(agendaErro) + '</span>' : '') +
        '<details class="ajuda"><summary>Onde acho o link?</summary>' +
        '<p><b>Google Agenda</b> (no navegador): Configurações → clique na sua agenda à esquerda → “Integrar agenda” → copie o <b>Endereço secreto no formato iCal</b>.</p>' +
        '<p><b>Outlook</b> (outlook.com ou do trabalho): Configurações → Calendário → Calendários compartilhados → “Publicar um calendário” → escolha a agenda e “Pode ver todos os detalhes” → copie o link <b>ICS</b>.</p>' +
        '<p class="fraco">O link é secreto: quem tiver ele vê sua agenda. Ele fica guardado só neste PC.</p></details></div>';
    }
    if (sec === 'prateleira') {
      if (!prat) enviar({ tipo: 'pratEstado' });
      var temDrive = prat && prat.temDrive;
      return cartaoEscolha('ONDE GUARDAR OS ARQUIVOS', 'pratSoLocal', [[false, 'Google Drive'], [true, 'Só neste PC']],
          !prat ? 'Procurando o Google Drive…' : !temDrive ? 'Não achei o Google Drive para computador neste PC. Instale e entre na sua conta para os arquivos ficarem salvos lá; enquanto isso, a Prateleira guarda só o caminho do arquivo.' :
          config.pratSoLocal ? 'A Prateleira guarda só o caminho do arquivo (se ele mudar de lugar, some daqui).' : 'Soltar um arquivo copia para a pasta Ilhota do seu Google Drive: fica salvo na nuvem e aparece nos outros PCs com o Drive. Os textos e imagens fixados do Copiados também ficam lá.') +
        (temDrive && !config.pratSoLocal && prat.pasta ? '<button class="botao" style="align-self:flex-start" data-prat-pasta>' + svg('pasta', 15) + 'Abrir a pasta no Drive</button>' : '');
    }
    if (sec === 'lembrete') {
      var lb = lembreteCfg();
      return '<div class="card" style="display:flex;flex-direction:column;gap:12px"><span class="rotulo">LEMBRETE</span>' +
        '<div class="segs"><button data-lembrete-ligar="1" class="' + (lb.ligado ? 'ativa' : '') + '">Ligado</button><button data-lembrete-ligar="0" class="' + (!lb.ligado ? 'ativa' : '') + '">Desligado</button></div>' +
        '<div class="linha-passo"><span><b>Repetir a cada</b><span class="fraco">Um lembrete de tempos em tempos.</span></span><span class="passo"><button data-lembrete-min="-5" aria-label="Menos 5 minutos">−</button><b>' + (lb.min || 30) + ' min</b><button data-lembrete-min="5" aria-label="Mais 5 minutos">+</button></span></div>' +
        '<div class="linha-campo"><span class="ic-campo">' + svg('texto', 16) + '</span><input id="campo-lembrete" class="campo" maxlength="80" autocomplete="off" placeholder="Texto do lembrete (ex.: beber água)" value="' + esc(lb.texto || '') + '"></div>' +
        '<div class="linha-img"><span class="lb-foto pequena"' + (lb.imagem ? ' style="background-image:url(' + lb.imagem + ')"' : '') + '>' + (lb.imagem ? '' : svg('coracao', 20, true)) + '</span><span class="fraco" style="font-size:13px;flex:1">Imagem: escolha uma ou arraste uma imagem para cá. Sem imagem, aparece um coração.</span>' +
        '<button class="botao" data-lembrete-imagem>Escolher</button>' + (lb.imagem ? '<button class="cal-btn" data-lembrete-sem-imagem aria-label="Tirar a imagem">' + svg('x', 13) + '</button>' : '') + '</div>' +
        '<button class="botao principal" style="align-self:flex-start" data-lembrete-ver>' + svg('alarme', 15) + 'Ver como fica</button></div>';
    }
    if (sec === 'inicio' && !lz.ajPedi) { lz.ajPedi = true; lzPedir('estadoAjudante'); }
    if (sec === 'inicio') return '<div class="card" style="display:flex;flex-direction:column;gap:2px">' +
      linhaChave('<span><b>Tecla Windows abre a busca da Ilhota</b><span class="fraco">Desligada, a tecla Windows abre o Iniciar normal.</span></span>', 'teclaWin', '', config.teclaWin !== false) +
      linhaChave('<span><b>Traduzir na pesquisa sem pedir</b><span class="fraco">Se nada no PC tiver esse nome e for outra língua. O que você digitou vai para o tradutor do Google.</span></span>', 'tradAuto', '', config.tradAuto === true) +
      linhaChave('<span><b>Alt+Tab com as miniaturas da Ilhota</b><span class="fraco">Desligado, ou com um jogo em tela cheia, fica o do Windows.</span></span>', 'altTab', '', config.altTab !== false) +
      linhaChave('<span><b>Abrir a Ilhota junto com o Windows</b><span class="fraco">Ao ligar o PC, a Ilhota já aparece.</span></span>', 'comWindows', '', !!info.comWindows) +
      linhaChave('<span><b>Ajudante de administrador</b><span class="fraco">' + ajTexto() + '</span></span>', 'ajudante', '', lz.aj.tem) + '</div>';
    var at = estadoAtualizacao.estado || 'nunca', v = esc(estadoAtualizacao.versao || '');
    var txt = { nunca: 'Ainda não conferiu.', conferindo: 'Conferindo se há versão nova…', 'em-dia': 'Você está na versão mais nova.',
      baixando: 'Baixando a versão ' + v + '…', pronta: 'Versão ' + v + ' pronta para instalar.', 'sem-acesso': 'Não consegui falar com o GitHub agora. Tento de novo mais tarde.' }[at] || '';
    var ultima = quandoConferiu(estadoAtualizacao.ultima), ocupado = at === 'conferindo' || at === 'baixando';
    return '<div class="card" style="display:flex;flex-direction:column;gap:10px"><span class="rotulo">ATUALIZAÇÕES</span><b style="font-size:18px">Ilhota ' + esc(info.versao) + '</b>' +
      '<span style="font-size:14px;line-height:1.5">' + txt + '</span>' + (ultima ? '<span class="fraco" style="font-size:12px">' + ultima + '</span>' : '') +
      '<div style="display:flex;gap:8px;margin-top:4px"><button class="botao" id="procurar"' + (ocupado ? ' disabled style="opacity:.5"' : '') + '>' + svg('girar', 16) + 'Procurar agora</button>' +
      (at === 'pronta' ? '<button class="botao principal" id="instalar">Instalar agora</button>' : '') + '</div>' +
      '<span class="fraco" style="font-size:12px;line-height:1.5">Confere sozinha ao abrir e a cada 6 horas. A versão nova instala quando você clicar em Instalar agora ou na próxima vez que ligar o PC.</span></div>';
  }
  // ---------- 0.14: Ajustes organizados pelo que a pessoa vê
  function cartao(rot, corpo, extra) {
    return '<div class="card aj-card">' + (rot ? '<span class="rotulo">' + rot + '</span>' : '') + corpo + (extra || '') + '</div>';
  }
  function botaoPadrao(qual, txt) { return '<button class="padrao-btn" data-padrao="' + qual + '">' + svg('desfazer', 14) + '<span>' + (txt || 'Voltar ao padrão') + '</span></button>'; }
  function segsHtml(attr, opcoes, valor) {
    return '<div class="segs">' + opcoes.map(function (o) { return '<button ' + attr + '="' + o[0] + '" class="' + (o[0] === valor ? 'ativa' : '') + '">' + o[1] + '</button>'; }).join('') + '</div>';
  }
  function medidaTexto(k, v) { return v + (MEDIDAS[k][2] ? (MEDIDAS[k][2] === '%' ? '%' : ' ' + MEDIDAS[k][2]) : ''); }
  function linhaMedida(k, nome) {
    var m = modeloValendo(), d = MEDIDAS[k], pct = Math.round((m[k] - d[0]) / (d[1] - d[0]) * 100);
    return '<div class="aj-medida"><span>' + nome + '</span>' + deslizanteHtml('medida:' + k, pct, false, false, nome) + '<span class="num-peq" data-num="medida:' + k + '">' + medidaTexto(k, m[k]) + '</span></div>';
  }
  function controlesFundo() {
    return linhaMedida('fundo', 'Fundo parado') +
      linhaMedida('blur', 'Blur') +
      linhaMedida('conteudo', 'Conteúdo parado') +
      '<span class="fraco aj-ajuda">' + (info.blurDisponivel !== true ? 'Blur indisponível neste monitor. ' : '') + 'Com o mouse em cima ou aberta, a ilha volta a ficar sólida.</span>';
  }
  // Linha com o nome de um lado e as opções do outro
  function linhaOpcoes(nome, controle, ajuda) {
    return '<div class="aj-linha"><span class="aj-nome"><b>' + nome + '</b>' + (ajuda ? '<span class="fraco">' + ajuda + '</span>' : '') + '</span>' + controle + '</div>';
  }
  // Prévia: só quando a ilha vira o painel (0.18). Com o painel separado, a própria ilha fica à vista e muda na hora.
  var PREVIA_ALT = 84;
  function temPrevia() { return formatoEscolhido() !== 'barra' && !barraSai(); }
  function previaHtml() { return temPrevia() ? '<div class="prev-aj" id="prev-aj"><div class="prev-mon"><div class="prev-ilha"></div></div></div>' : ''; }
  function atualizarPrevia() {
    var box = document.getElementById('prev-aj'); if (!box) return;
    if (box.clientWidth < 100) { setTimeout(atualizarPrevia, 120); return; } // o painel ainda está abrindo
    var alvo = box.querySelector('.prev-ilha');
    var c = $('#pilula').cloneNode(true);
    c.removeAttribute('id'); c.classList.remove('pilula'); c.classList.add('pilula-previa');
    c.querySelectorAll('[id]').forEach(function (x) { x.removeAttribute('id'); });
    c.querySelectorAll('[data-item]').forEach(function (x) { x.removeAttribute('data-item'); });
    c.querySelectorAll('.peca-off, .esp-barra').forEach(function (x) { x.remove(); });
    c.querySelectorAll('button').forEach(function (x) { x.tabIndex = -1; });
    c.setAttribute('aria-hidden', 'true');
    alvo.innerHTML = ''; alvo.appendChild(c);
    var m = modeloValendo(), cs = ilha.style;
    ['--alt-pilula', '--raio-pilula', '--ico', '--max-apps'].forEach(function (v) { alvo.style.setProperty(v, cs.getPropertyValue(v)); });
    alvo.style.width = larguraPilula();
    alvo.classList.toggle('so-olhos', ilha.classList.contains('so-olhos'));
    alvo.style.background = 'rgba(' + getComputedStyle(document.documentElement).getPropertyValue('--fundo-rgb') + ',' + m.fundo / 100 + ')'; alvo.style.setProperty('--fundo-previa', m.fundo / 100); c.style.opacity = m.conteudo / 100;
    alvo.dataset.conteudo = m.fundo >= 100 && visual() === 'clara' || m.corConteudo === 'preto' && m.fundo < 100 ? 'preto' : 'branco'; alvo.dataset.olhos = ilha.dataset.olhos || '';
    var baixo = lugarAtual().casa === 'baixo', fo = formato();
    alvo.dataset.fmt = fo; alvo.classList.toggle('baixo', baixo);
    alvo.classList.toggle('prev-blur', blurVisivel(m, fo));
    alvo.style.setProperty('--blur-previa', (m.blur * .3) + 'px');
    alvo.style.setProperty('--fil', ilha.style.getPropertyValue('--fil'));
    // no tamanho real quando cabe; se a ilha for mais larga que a faixa, diminui só o necessário
    var larg = Math.max(box.clientWidth, (parseFloat(alvo.style.width) || 600) + 48), k = box.clientWidth / larg, mon = box.querySelector('.prev-mon');
    var alt = PREVIA_ALT / k, folga = fo === 'integrada' ? 0 : (alt - m.alt) / 2;
    mon.style.width = larg + 'px'; mon.style.height = alt + 'px'; mon.style.transform = 'scale(' + k + ')';
    alvo.style.top = baixo ? (alt - folga - m.alt) + 'px' : folga + 'px';
    if (!box._ro) { box._larg = box.clientWidth; box._ro = new ResizeObserver(function () { if (box.isConnected && Math.abs(box.clientWidth - box._larg) > 1) { box._larg = box.clientWidth; atualizarPrevia(); } }); box._ro.observe(box); }
  }
  function formatoEscolhido() { var f = formatoReal(); return f === 'integrada' || f === 'barra' || f === 'notch' ? f : 'ilha'; }
  function nomeModelo() { return config.modelo === 'compacta' ? 'Compacta' : 'Completa'; }
  function telaFormato() {
    var n = config.modelo, fo = formatoEscolhido();
    return cartao('', linhaOpcoes('Formato', segsHtml('data-formato', [['ilha', 'Ilha'], ['integrada', 'Integrada'], ['notch', 'Pequena']].concat(dockLigada() ? [] : [['barra', 'Barra completa']]), fo),
        { ilha: 'Uma pílula solta na borda.', integrada: 'Encostada no monitor.', notch: 'Só os olhinhos, na borda. O resto aparece com o mouse em cima. Não tira espaço dos apps.', barra: 'Ocupa a largura toda. Não arrasta.' }[fo]) +
        (fo === 'ilha' ? linhaOpcoes('Folga em volta', segsHtml('data-ilha-vao', [['0', 'Nenhuma'], ['3', 'Pouca'], ['8', 'Mais']], String(ilhaVao()))) : '')) +
      cartao('', linhaOpcoes('Modelo', segsHtml('data-modelo', [['compacta', 'Compacta'], ['completa', 'Completa']], n), 'Cada um guarda suas peças, tamanho e transparência.') +
        (n === 'compacta' && fo !== 'notch' ? linhaChave('<span><b>Mouse em cima mostra a Completa</b></span>', 'mouseCompleta', '', config.mouseCompleta !== false) + linhaChave('<span><b>Abrir o painel mostra a Completa</b></span>', 'cliqueCompleta', '', config.cliqueCompleta !== false) : '') +
        (fo === 'notch' ? linhaChave('<span><b>Mouse em cima mostra a ilha inteira</b></span>', 'notchMouse', '', config.notchMouse !== false) + linhaChave('<span><b>Abrir o painel mostra a ilha inteira</b></span>', 'notchClique', '', config.notchClique !== false) : '')) +
      (dockLigada() ? '' : fo !== 'barra' ? cartao('', linhaOpcoes('Ao abrir', segsHtml('data-ao-abrir', [['fica', 'Painel separado'], ['vira', 'Vira o painel']], config.aoAbrir === 'vira' ? 'vira' : 'fica'), config.aoAbrir === 'vira' ? 'A ilha cresce e some enquanto o painel está aberto.' : 'A ilha continua à vista.')) :
        modoIlha() !== 'reservar' ? cartao('', linhaOpcoes('Ao abrir', segsHtml('data-barra-abrir', [['sai', 'Painel separado'], ['ilha', 'Vira o painel']], config.barraAbrir === 'ilha' ? 'ilha' : 'sai'))) : '') +
      botaoPadrao('formato');
  }
  // Peças (0.17.1): um lugar só para ligar, ordenar e, na Barra completa, escolher o lado de cada uma
  function telaPecas() {
    var barra = formatoEscolhido() === 'barra', todas = modeloValendo().pecas.map(function (x, i) { return { id: x.id, on: x.on, i: i }; }).filter(function (x) { return (x.id !== 'jogo' || jgTem) && !(dockLigada() && DOCK_LEVA[x.id] !== undefined); });
    function lado(id) { return barra ? segsHtml('data-zona-peca="' + id + '" data-zona', [['e', 'Esquerda'], ['m', 'Meio'], ['d', 'Direita']], zonaDe(id)) : ''; }
    function linha(x) {
      var p = PECAS.filter(function (q) { return q[0] === x.id; })[0];
      return '<div class="ordem-linha' + (barra && x.on ? ' com-lado' : '') + '" data-i="' + x.i + '">' + (x.on ? '<span class="alca" data-alca aria-label="Arrastar para mudar a ordem">' + svg('alca', 16) + '</span>' : '') +
        (x.on ? lado(x.id) : '') + linhaChave(svg(p[1], 17) + '<span>' + p[2] + '</span>', 'peca', String(x.i), x.on) + '</div>';
    }
    var ligadas = todas.filter(function (x) { return x.on; }), fora = todas.filter(function (x) { return !x.on; });
    var html = barra ? [['e', 'ESQUERDA'], ['m', 'MEIO'], ['d', 'DIREITA']].map(function (z) {
        var l = ligadas.filter(function (x) { return zonaDe(x.id) === z[0]; }), olhos = zonaDe('olhos') === z[0];
        return cartao(z[1], (olhos ? '<div class="ordem-linha com-lado fixa">' + lado('olhos') + '<span class="linha-chave"><span class="lc-rotulo">' + svg('busca', 17) + '<span>Olhinhos (pesquisa)</span></span></span></div>' : '') +
          (l.length ? '<div class="ordem" data-ordem="pecas">' + l.map(linha).join('') + '</div>' : olhos ? '' : '<span class="fraco aj-ajuda">Nada deste lado.</span>'));
      }).join('') +
      cartao('', linhaChave('<span><b>Hora e data juntas</b></span>', 'barraHd', '', barraHdJunto()) + linhaChave('<span><b>Palavra Pesquisar junto dos olhinhos</b></span>', 'barraPesquisar', '', barraPesquisar())) :
      cartao('NA ILHA (' + nomeModelo().toUpperCase() + ')', '<span class="fraco aj-ajuda">Arraste pela alça para mudar a ordem. Os olhinhos sempre ficam.</span><div class="ordem" data-ordem="pecas">' + ligadas.map(linha).join('') + '</div>');
    return html +
      (ligadas.some(function (x) { return x.id === 'desktop'; }) ? cartao('', cartaoIconeDesktop()) : '') +
      (fora.length ? cartao('DESLIGADAS', '<div class="ordem">' + fora.map(linha).join('') + '</div>') : '') +
      botaoPadrao('pecas');
  }
  function telaTamanho() {
    return cartao('TAMANHO DA ' + nomeModelo().toUpperCase(), linhaMedida('alt', 'Altura da ilha') + linhaMedida('ico', 'Tamanho dos ícones') + linhaMedida('max', 'Apps que cabem') + linhaMedida('raio', 'Arredondamento')) +
      botaoPadrao('tamanho');
  }
  function telaCores() {
    var m = modeloValendo();
    return cartao('VISUAL', '<div class="visuais">' + VISUAIS.map(function (v) {
        return '<button class="visual" data-visual="' + v[0] + '" aria-pressed="' + (visual() === v[0]) + '"><span class="vis-mini ' + (v[0] === 'ilha' ? 'viva' : v[0]) + '"><i></i><i></i><i></i><i></i></span>' + v[1] + '</button>';
      }).join('') + '</div><span class="fraco aj-ajuda">' + { musica: 'O painel pega as cores da capa. Sem música, fica preto.', vidro: info.blurDisponivel === true ? 'Mostra desfocado o que está atrás.' : 'O Windows não está deixando usar o desfoque neste PC: o painel fica sólido.', clara: 'Fundo branco e letra escura.', preta: 'Como sempre foi.', ilha: 'Muda com a hora e o tempo de ' + esc(cidadeAtual() || 'sua cidade') + '. À noite os olhinhos dormem.' }[visual()] + '</span>' +
        (visual() === 'ilha' ? '<div class="cn-ver"><span class="fraco">Ver como fica:</span>' + segsHtml('data-cena', [['', 'Agora']].concat(Object.keys(CENAS_VER).map(function (k) { return [k, CENAS_VER[k][0]]; })), cenaTeste) + '<button class="botao" data-cena="dia">Ver o dia passar</button></div>' : '')) +
      comEngrenagem(secaoAntiga('aparencia'), 'ms-settings:personalization-colors', 'Cores') +
      cartao('ILHA FECHADA (' + nomeModelo().toUpperCase() + ')', linhaOpcoes('Cor do conteúdo', segsHtml('data-cor-conteudo', [['auto', 'Automática'], ['branco', 'Branco'], ['preto', 'Preto']], m.corConteudo),
        m.corConteudo === 'auto' ? 'Muda com o que está atrás da ilha.' : '') + controlesFundo()) +
      cartao('MÚSICA', (visual() !== 'musica' ? '' : linhaOpcoes('Cor da capa na ilha', segsHtml('data-mgrad', [['nao', 'Desligada'], ['lado', 'Ao lado da capa'], ['todo', 'Na ilha toda']], gradMusica()))) +
        linhaOpcoes('Barrinhas', segsHtml('data-eqcor', [['branco', 'Brancas'], ['capa', 'Cor da capa']], config.eqCor || 'branco'))) +
      botaoPadrao('cores');
  }
  function abasOrdenadas() {
    var ord = config.abasOrdem || [], ids = ABAS.map(function (a) { return a[0]; }).filter(function (id) { return FIXAS.indexOf(id) < 0; });
    ids.sort(function (a, b) { var ia = ord.indexOf(a), ib = ord.indexOf(b); return (ia < 0 ? 99 + ids.indexOf(a) : ia) - (ib < 0 ? 99 + ids.indexOf(b) : ib); });
    // Ajustes fica no fim, mas antes da Energia quando ela é a última (como sempre foi)
    if (ids[ids.length - 1] === 'energia') return ['inicio'].concat(ids.slice(0, -1), ['personalizar', 'energia']);
    return ['inicio'].concat(ids, ['personalizar']);
  }
  function telaAberta() {
    var linhas = abasOrdenadas().filter(function (id) { return FIXAS.indexOf(id) < 0 && (id !== 'jogos' || jgTem); }).map(function (id, i) {
      var a = ABAS.filter(function (x) { return x[0] === id; })[0], on = (config.abasOff || []).indexOf(id) < 0;
      var h = '<div class="ordem-linha" data-i="' + i + '" data-aba-id="' + id + '"><span class="alca" data-alca aria-label="Arrastar para mudar a ordem">' + svg('alca', 16) + '</span><div class="ordem-corpo">' +
        linhaChave(svg(a[1], 18) + '<b>' + a[2] + '</b>', 'aba', id, on);
      if (SUBS[id] && on) h += SUBS[id].map(function (x) { return linhaChave(svg(x[1], 16, true) + '<span>' + x[2] + '</span>', 'sub', x[0], subLigada(x[0]), true); }).join('');
      return h + '</div></div>';
    }).join('');
    return cartao('', '<span class="fraco aj-ajuda">Arraste pela alça para mudar a ordem. Início e Ajustes sempre aparecem. O que estiver desligado não carrega e não gasta nada; mensageiro desligado também não avisa pela ilha.</span><div class="ordem" data-ordem="abas">' + linhas + '</div>') + botaoPadrao('aberta');
  }
  function telaNotificacoes() {
    var apps = (config.appsAvisos || []).slice().sort(function (a, b) { return a.localeCompare(b); }), na = config.notifApps || {};
    var lista = apps.length ? apps.map(function (a) {
      return '<div class="aj-app"><span class="reticencias">' + esc(nomeApp({ app: a })) + '</span>' + segsHtml('data-napp="' + esc(a) + '" data-nv', [['normal', 'Normal'], ['sino', 'Só no sino'], ['bloq', 'Bloquear']], na[a] || 'normal') + '</div>';
    }).join('') : '<span class="fraco" style="font-size:13px">Os apps aparecem aqui quando mandarem a primeira notificação.</span>';
    return cartao('', linhaChave('<span><b>Aviso desce na ilha</b><span class="fraco">Desligado, os avisos ficam só no sino.</span></span>', 'toast', '', !config.semToast) +
        linhaOpcoes('Mostrar avisos', segsHtml('data-baloes', [['so', 'Só na Ilhota'], ['windows', 'Na Ilhota e no Windows']], config.baloes === 'windows' ? 'windows' : 'so'))) +
      cartao('CADA APP', lista) + botaoPadrao('notificacoes');
  }
  function telaAjustesAssistente() {
    return cartao('PERGUNTAS E PERMISSÕES NA ILHA', '<div id="as-integracoes-ajustes">' + astIntegracoesHtml() + '</div>' +
      '<span class="fraco aj-ajuda">Dá para responder pela ilha o que você pede na aba Assistente e, com a chave ligada, ao Claude Code ou Codex rodando neste PC. Conversas do app do Claude ou do ChatGPT mandam só o aviso.</span>');
  }
  // engrenagem para a configuração do Windows no primeiro cartão de um trecho (aparece com o mouse em cima, como nos Controles)
  function comEngrenagem(html, url, nome) {
    var i = html.indexOf('<div class="card'); if (i < 0) return html;
    var j = html.indexOf('>', i);
    return html.slice(0, i) + html.slice(i, j).replace('class="card', 'class="card aj-card') + '>' + cfgWin(url, nome) + html.slice(j + 1);
  }
  function secaoAjustes(sec) {
    if (sec === 'formato') return telaFormato();
    if (sec === 'dock') return telaDock();
    if (sec === 'pecas') return telaPecas();
    if (sec === 'tamanho') return telaTamanho();
    if (sec === 'posicao') return comEngrenagem(secaoAntiga('ilha'), 'ms-settings:display', 'Tela') + botaoPadrao('tela');
    if (sec === 'telainicio') return telaAjustesInicio();
    if (sec === 'abas') return telaAberta();
    if (sec === 'agenda') return comEngrenagem(secaoAntiga(sec), 'ms-settings:dateandtime', 'Data e hora');
    if (sec === 'prateleira' || sec === 'lembrete') return secaoAntiga(sec);
    if (sec === 'cores') return telaCores();
    if (sec === 'notificacoes') return comEngrenagem(telaNotificacoes(), 'ms-settings:notifications', 'Notificações');
    if (sec === 'assistente') return telaAjustesAssistente();
    if (sec === 'lugar') return telaLugar();
    return comEngrenagem(secaoAntiga('inicio'), 'ms-settings:startupapps', 'Apps que abrem com o Windows') +
      comEngrenagem(cartao('', linhaOpcoes('Barra do Windows', segsHtml('data-barra-win', [['esconder', 'Esconder'], ['manter', 'Manter junto']], config.barraWin === 'manter' ? 'manter' : 'esconder'),
          config.barraWin === 'manter' ? 'Ao escolher Manter, a ilha passa para a Compacta.' : 'A Ilhota faz o papel dela.') +
        linhaOpcoes('Bandeja (em teste)', segsHtml('data-bandeja', [['nao', 'Desligada'], ['sim', 'Ligada']], config.bandeja === true ? 'sim' : 'nao'), 'Apps em segundo plano, o cantinho do relógio.')), 'ms-settings:taskbar', 'Barra de tarefas') +
      comEngrenagem(secaoAntiga('atualizacoes'), 'ms-settings:windowsupdate', 'Windows Update') +
      cartao('', '<span class="fraco aj-ajuda">Volta todos os ajustes ao jeito que a Ilhota vem instalada. Fixados, agenda, Prateleira e notificações guardadas não são apagados.</span>',
        padraoConfirmando ? '<button class="padrao-btn perigo" data-padrao="tudo">' + svg('desfazer', 14) + '<span>Tem certeza? Clique de novo para voltar tudo</span></button>' : botaoPadrao('tudo', 'Voltar tudo ao padrão'));
  }
  // 0.28: cada coisa que a Ilhota faz no lugar do Windows, com a sua chave
  function trocaCfg() { return config.trocas && typeof config.trocas === 'object' ? config.trocas : (config.trocas = {}); }
  var TROCAS_PADRAO = { volume: true, print: true, printTecla: false, colar: true, encaixe: true, explorador: true, pastas: false, janelas: true, completar: true };
  function trocaOn(k) { var v = trocaCfg()[k]; return v === undefined ? TROCAS_PADRAO[k] : v === true; }
  function telaLugar() {
    var l = function (k, nome, txt, filha) { return linhaChave('<span><b>' + nome + '</b>' + (txt ? '<span class="fraco">' + txt + '</span>' : '') + '</span>', 'troca', k, trocaOn(k), filha); };
    var vao = trocaCfg().vao === undefined ? 8 : trocaCfg().vao, mesa = config.mesa || {};
    return cartao('ARQUIVOS', l('explorador', 'Explorador da Ilhota', 'Abre com Win+E.') + (trocaOn('explorador') ? l('pastas', 'Pastas também abrem nele', 'Vale para as pastas abertas na área de trabalho e por outros programas.', true) + (trocaOn('pastas') ? l('janelas', 'Trocar também as janelas que abrirem no do Windows', 'Por exemplo, “Mostrar na pasta” do navegador. Painel de Controle, celular e rede continuam no do Windows.', true) : '') : '') +
        '<button class="botao aj-solto" data-explorador>Abrir o explorador</button>') +
      cartao('TECLADO', l('volume', 'Volume', 'Mostra o nosso ao usar as teclas de volume. Com Shift, muda o brilho do monitor onde está o mouse.') +
        l('print', 'Print', 'Win+Shift+S.') + (trocaOn('print') ? l('printTecla', 'Usar também a tecla Print Screen', 'Desligue o Lightshot antes, se ele usar essa tecla.', true) : '') +
        l('colar', 'Copiados', 'Win+V: escolha e ele já cola.')) +
      cartao('JANELAS', l('encaixe', 'Encaixe', 'Arraste uma janela até a ilha, um lado ou um canto da tela, ou use Win+Z.') +
        (trocaOn('encaixe') ? linhaOpcoes('Espaço entre as janelas', segsHtml('data-vao', [['0', 'Nenhum'], ['8', 'Pequeno'], ['16', 'Grande']], String(vao))) + l('completar', 'Sugerir outra janela para o espaço que sobrar', '', true) : '')) +
      cartao('ÁREA DE TRABALHO', linhaOpcoes('Peças', '<button class="botao" data-mesa-editar>' + svg('lapis', 15) + 'Editar</button>', 'Relógio, tempo, calendário, música, nota e atalhos, atrás dos programas.') +
        linhaChave('<span><b>Esconder os ícones do Windows</b></span>', 'mesaIcones', '', mesa.semIcones === true)) + botaoPadrao('lugar');
  }
  function manterRolagem(f) { var sc = document.querySelector('.secao'), y = sc ? sc.scrollTop : 0; f(); var sc2 = document.querySelector('.secao'); if (sc2) sc2.scrollTop = y; }
  // Arrastar pela alça para mudar a ordem (peças da ilha fechada e abas): a linha segue o mouse e as outras abrem espaço
  conteudo.addEventListener('pointerdown', function (e) {
    var al = e.target.closest('[data-alca]'); if (!al || e.button !== 0) return;
    var lista = al.closest('[data-ordem]'), el = al.closest('.ordem-linha'); if (!lista || !el) return;
    e.preventDefault();
    var linhas = Array.prototype.slice.call(lista.children), ini = linhas.indexOf(el), y0 = e.clientY;
    var rets = linhas.map(function (x) { return x.getBoundingClientRect(); }), passo = rets[ini].height + 4, alvo = ini;
    el.classList.add('arrastando-linha'); al.setPointerCapture(e.pointerId);
    function mover(ev) {
      var dy = ev.clientY - y0, meio = rets[ini].top + rets[ini].height / 2 + dy;
      dy = Math.max(rets[0].top - rets[ini].top, Math.min(rets[rets.length - 1].bottom - rets[ini].bottom, dy));
      el.style.transform = 'translateY(' + dy + 'px)';
      alvo = ini;
      rets.forEach(function (r, i) { var m = r.top + r.height / 2; if (i > ini && meio > m) alvo = Math.max(alvo, i); if (i < ini && meio < m) alvo = Math.min(alvo, i); });
      linhas.forEach(function (x, i) {
        if (x === el) return;
        var d = ini < alvo && i > ini && i <= alvo ? -passo : ini > alvo && i < ini && i >= alvo ? passo : 0;
        x.style.transform = d ? 'translateY(' + d + 'px)' : '';
      });
    }
    function soltar() {
      al.removeEventListener('pointermove', mover); al.removeEventListener('pointerup', soltar); al.removeEventListener('pointercancel', soltar);
      if (alvo !== ini) {
        if (lista.dataset.ordem === 'pecas') { // a lista mostra só parte das peças: troca a ordem entre elas, sem mexer no lugar das outras
          var pc = modeloValendo().pecas, idx = linhas.map(function (l) { return +l.dataset.i; }), itens = idx.map(function (i) { return pc[i]; }), x = itens.splice(ini, 1)[0]; itens.splice(alvo, 0, x);
          idx.forEach(function (i, n) { pc[i] = itens[n]; }); aplicarModo(); }
        else if (lista.dataset.ordem === 'dock') { var dp = dockCfg().pecas, w = dp.splice(ini, 1)[0]; dp.splice(alvo, 0, w); aplicarModo(); }
        else { var ids = linhas.map(function (l) { return l.dataset.abaId; }), y = ids.splice(ini, 1)[0]; ids.splice(alvo, 0, y); config.abasOrdem = ids; desenharAbas(); }
        salvar();
      }
      manterRolagem(desenharConteudo);
    }
    al.addEventListener('pointermove', mover); al.addEventListener('pointerup', soltar); al.addEventListener('pointercancel', soltar);
  });
  var padraoConfirmando = false;
  function voltarPadrao(qual) {
    var tudo = qual === 'tudo';
    if (tudo && !padraoConfirmando) { padraoConfirmando = true; desenharConteudo(); setTimeout(function () { if (padraoConfirmando) { padraoConfirmando = false; if (aberta && config.aba === 'personalizar') desenharConteudo(); } }, 5000); return; }
    padraoConfirmando = false;
    var mv = modeloValendo(), mp = modeloPadrao(config.modelo);
    function copiar(l) { l.forEach(function (k) { mv[k] = mp[k]; }); }
    if (qual === 'pecas') { copiar(['pecas']); ['iconeDesktop', 'barraZonas', 'barraHd', 'barraPesquisar', 'barraLayout'].forEach(function (k) { delete config[k]; }); }
    if (qual === 'dock' || tudo) config.dock = { on: qual === 'dock' };
    if (qual === 'tamanho') copiar(['alt', 'ico', 'max', 'raio']);
    if (qual === 'cores') copiar(['fundo', 'blur', 'conteudo', 'corConteudo']);
    if (tudo) { delete config.modelos; delete config.compacta; delete config.translucida; ['iconeDesktop', 'barraZonas', 'barraHd', 'barraPesquisar', 'barraLayout'].forEach(function (k) { delete config[k]; }); }
    if (qual === 'formato' || tudo) { config.modelo = 'completa'; ['mouseCompleta', 'cliqueCompleta', 'notchMouse', 'notchClique', 'vaoIlha', 'formato', 'barraAbrir', 'aoAbrir'].forEach(function (k) { delete config[k]; }); }
    if (qual === 'telainicio' || tudo) ['inicioDestaque', 'inicioOff', 'agendaInicio'].forEach(function (k) { delete config[k]; });
    if (qual === 'aberta' || tudo) { config.abasOff = []; config.subOff = []; delete config.abasOrdem; }
    if (qual === 'cores' || tudo) { delete config.midiaGrad; delete config.eqCor; delete config.visual; delete config.fundoVisual; config.cor = '#FFFFFF'; aplicarVisual(); }
    if (qual === 'notificacoes' || tudo) { config.notifApps = {}; delete config.semToast; config.baloes = 'so'; enviar({ tipo: 'baloes', so: true }); }
    if (qual === 'lugar' || tudo) { delete config.trocas; config.mesa = {}; }
    if (tudo) config.barraWin = 'esconder';
    if (qual === 'tela' || tudo) { config.modoIlha = 'reservar'; delete config.semArrastar; delete config.faixaOn; delete config.faixaBlur; config.casaIlha = 'topo'; config.lugares = {}; }
    if (tudo) { config.teclaWin = true; enviar({ tipo: 'teclaWin', ligada: true }); delete config.altTab; enviar({ tipo: 'altTab', ligada: true }); }
    salvar(); aplicarModo(); desenharAbas(); desenharApps(); desenharConteudo();
    aviso(tudo ? 'Tudo voltou ao padrão.' : 'Voltou ao padrão.');
  }
  function telaPersonalizar() {
    var sec = paginaAjustes(config.secaoAjustes), g = grupoDaSecao(sec), partes = PARTES[g];
    config.secaoAjustes = sec;
    if (partes) { if (!config.ajustesParte) config.ajustesParte = {}; config.ajustesParte[g] = sec; }
    var menu = SECOES.map(function (x) {
      var ponto = x[0] === 'sistema' && estadoAtualizacao.estado === 'pronta' ? '<i class="ponto" aria-hidden="true"></i>' : '';
      return '<button class="sec' + (x[0] === g ? ' ativa' : '') + '" data-secao="' + x[0] + '"' + (x[0] === g ? ' aria-current="page"' : '') + '>' + svg(x[1], 17, x[0] === g) + '<span>' + x[2] + '</span>' + ponto + '</button>';
    }).join('');
    // 0.13: atalho discreto para as Configurações do Windows, no pé do menu
    menu += '<button class="sec sec-windows" data-abrir-url="ms-settings:" data-dica="Abre as Configurações do Windows">' + svg('engrenagem', 17) + '<span>Config. do Windows</span></button>';
    var topo = partes ? '<nav class="aj-partes" aria-label="Partes">' + partes.map(function (x) {
      return '<button data-secao="' + x[0] + '" class="' + (x[0] === sec ? 'ativa' : '') + '"' + (x[0] === sec ? ' aria-current="page"' : '') + '>' + x[1] + '</button>';
    }).join('') + '</nav>' : '';
    if (g === 'ilha' || g === 'cores') topo += previaHtml(); // a prévia não rola junto: fica sempre à vista
    return '<div class="ajustes"><nav class="secoes" aria-label="Seções dos ajustes">' + menu + '</nav><div class="aj-lado">' + topo + '<div class="secao rolagem">' + secaoAjustes(sec) + '</div></div></div>';
  }

  var ENERGIA = [['bloquear', 'cadeado', 'Bloquear', 'Volta para a tela de senha'], ['suspender', 'lua', 'Suspender', 'Dorme e acorda rápido'], ['reiniciar', 'girar', 'Reiniciar', 'Pede confirmação'], ['desligar', 'power', 'Desligar', 'Pede confirmação']];
  function telaEnergia() {
    return '<div class="energia">' + ENERGIA.map(function (e) {
      var conf = confirmando === e[0];
      return '<button class="en' + (conf ? ' confirmar' : '') + '" data-energia="' + e[0] + '"><span class="ic">' + svg(e[1], 24) + '</span><span><b style="font-size:18px;display:block">' + (conf ? 'Clique de novo' : e[2]) + '</b><span class="fraco" style="font-size:13px">' + (conf ? 'para ' + e[2].toLowerCase() + ' o PC' : e[3]) + '</span></span></button>';
    }).join('') + '</div>';
  }

  conteudo.addEventListener('click', function (e) {
    // ---------- 0.9
    if (e.target.closest('[data-tempo-fechar]')) { tempoAberto = false; desenharConteudo(); return; }
    var tm = e.target.closest('[data-tempo-modo]');
    if (tm) { config.tempoModo = tm.dataset.tempoModo; tempoAnimar = true; salvar(); desenharConteudo(); return; }
    if (e.target.closest('[data-abrir-previsao]')) { if (tempo) { tempoAberto = true; tempoAnimar = true; desenharConteudo(); } return; }
    if (e.target.closest('[data-tempo-abrir]') && !e.target.closest('button')) { if (tempo) { tempoAberto = true; tempoAnimar = true; desenharConteudo(); } return; }
    var ia = e.target.closest('[data-ir-ajustes]');
    if (ia) { config.aba = 'personalizar'; config.secaoAjustes = paginaAjustes(ia.dataset.irAjustes); salvar(); desenharAbas(); desenharConteudo(); return; }
    var pt = e.target.closest('[data-prat]');
    if (pt) { config.pratSub = pt.dataset.prat; salvar(); desenharConteudo(); if (pt.dataset.prat === 'arquivos') conferirArquivos(); return; }
    var cf = e.target.closest('[data-copiado-fixar]');
    if (cf) { enviar({ tipo: 'copiadoFixar', id: cf.dataset.copiadoFixar }); return; }
    var ct = e.target.closest('[data-copiado-tirar]');
    if (ct) { enviar({ tipo: 'copiadoTirar', id: ct.dataset.copiadoTirar }); receberCopiados(copiadosLista.filter(function (c) { return c.id !== ct.dataset.copiadoTirar; })); return; }
    if (e.target.closest('[data-copiados-limpar]')) { enviar({ tipo: 'copiadosLimpar' }); receberCopiados(copiadosLista.filter(function (c) { return c.fixo; })); return; }
    var cp = e.target.closest('[data-copiar]');
    if (cp) { enviar({ tipo: 'copiar', id: cp.dataset.copiar }); var av = document.getElementById('prat-aviso'); if (av) { av.hidden = false; clearTimeout(av._t); av._t = setTimeout(function () { av.hidden = true; }, 1300); } return; }
    var ap = e.target.closest('[data-arq-pasta]');
    if (e.target.closest('[data-prat-pasta]')) { enviar({ tipo: 'pratAbrirPasta' }); fechar(); return; }
    var ats = e.target.closest('[data-arq-tirar-sim]');
    if (ats) { var a3 = arqsAtuais()[+ats.dataset.arqTirarSim]; tirandoArq = null; if (a3) { enviar({ tipo: 'pratTirar', caminho: a3.caminho }); prat.itens = prat.itens.filter(function (x) { return x !== a3; }); } desenharConteudo(); return; }
    if (e.target.closest('[data-arq-tirar-nao]')) { tirandoArq = null; desenharConteudo(); return; }
    if (ap) { var a1 = arqsAtuais()[+ap.dataset.arqPasta]; if (a1) enviar({ tipo: 'mostrarNaPasta', caminho: a1.caminho }); return; }
    var at = e.target.closest('[data-arq-tirar]');
    if (at) { if (noDrive()) { var a4 = arqsAtuais()[+at.dataset.arqTirar]; tirandoArq = a4 ? a4.caminho : null; } else { config.prateleira.splice(+at.dataset.arqTirar, 1); salvar(); } desenharConteudo(); return; }
    var aq = e.target.closest('[data-arq]');
    if (aq) { if (arrastouArq) return; var a2 = arqsAtuais()[+aq.dataset.arq]; if (a2) { enviar({ tipo: 'abrirArquivo', caminho: a2.caminho }); fechar(); } return; }
    var cs = e.target.closest('[data-cidade-i]'); if (cs) { usarCidade(cidAchadas[+cs.dataset.cidadeI]); return; }
    if (e.target.closest('[data-cidade-salvar]')) { var vc = (document.getElementById('campo-cidade') || {}).value; if (vc && vc.trim()) { config.cidade = vc.trim(); config.cidadeGeo = null; tempo = null; tempoErro = ''; salvar(); pedirTempo(true); setTimeout(desenharConteudo, 1500); } return; }
    if (e.target.closest('[data-agenda-add]')) {
      var va = ((document.getElementById('campo-agenda') || {}).value || '').trim();
      if (va) { config.agendas = (config.agendas || []).concat([va]); salvar(); agendaErro = ''; pedirAgenda(true); desenharConteudo(); }
      return;
    }
    var atr = e.target.closest('[data-agenda-tirar]');
    if (atr) { config.agendas.splice(+atr.dataset.agendaTirar, 1); salvar(); agendaEventos = []; agendaPorDia = {}; agendaErro = ''; pedirAgenda(true); desenharConteudo(); return; }
    var ll = e.target.closest('[data-lembrete-ligar]');
    if (ll) { var c1 = lembreteCfg(); c1.ligado = ll.dataset.lembreteLigar === '1'; config.lembrete = c1; lembreteUltimo = Date.now(); salvar(); desenharConteudo(); return; }
    var lm = e.target.closest('[data-lembrete-min]');
    if (lm) { var c2 = lembreteCfg(); c2.min = Math.min(240, Math.max(5, (c2.min || 30) + +lm.dataset.lembreteMin)); config.lembrete = c2; salvar(); desenharConteudo(); return; }
    if (e.target.closest('[data-lembrete-imagem]')) { enviar({ tipo: 'escolherImagem' }); return; }
    if (e.target.closest('[data-lembrete-sem-imagem]')) { var c3 = lembreteCfg(); c3.imagem = ''; config.lembrete = c3; salvar(); desenharConteudo(); return; }
    if (e.target.closest('[data-lembrete-ver]')) { fechar(); setTimeout(mostrarLembrete, 650); return; }
    if (e.target.closest('[data-wifi-mais]')) { alternarPainel('wifi'); return; }
    if (e.target.closest('[data-wifi-voltar]')) { alternarPainel('wifi'); return; }
    var wr = e.target.closest('[data-wifi-rede]');
    if (wr) { delete wifiFalhou[wr.dataset.wifiRede]; delete wifiSenha[wr.dataset.wifiRede]; wifiEsperando[wr.dataset.wifiRede] = 1; enviar({ tipo: 'wifiConectar', id: wr.dataset.wifiRede, conectar: wr.dataset.wifiCon !== '1' }); desenharConteudo(); return; }
    if (e.target.closest('[data-bt-mais]')) { alternarPainel('bt'); return; }
    if (e.target.closest('[data-bt-voltar]')) { alternarPainel('bt'); return; }
    var bc = e.target.closest('[data-bt-codigo]');
    if (bc) { enviar({ tipo: 'btCodigoResposta', ok: bc.dataset.btCodigo === '1' }); btCodigoAtual = null; desenharConteudo(); return; }
    var br = e.target.closest('[data-bt-remover]');
    if (br) { btRemovendo = br.dataset.btRemover; desenharConteudo(); return; }
    if (e.target.closest('[data-bt-remover-nao]')) { btRemovendo = null; desenharConteudo(); return; }
    var bs = e.target.closest('[data-bt-remover-sim]');
    if (bs) { btEsperando[bs.dataset.btRemoverSim] = 1; enviar({ tipo: 'btRemover', id: bs.dataset.btRemoverSim }); btRemovendo = null; desenharConteudo(); return; }
    var bt2 = e.target.closest('[data-bt-tela]');
    if (bt2) { var nt = bt2.dataset.btTela; trocarCartao(function () { btTela = nt; if (nt === 'parear') procurarBt(); else { enviar({ tipo: 'btParar' }); btProcurando = false; btLista = btLista || null; enviar({ tipo: 'btLista' }); } }); return; }
    if (e.target.closest('[data-bt-procurar]')) { procurarBt(); desenharConteudo(); return; }
    var bn = e.target.closest('[data-bt-novo]');
    if (bn) { enviar({ tipo: 'btParar' }); btProcurando = false; btPareando[bn.dataset.btNovo] = 1; delete btFalhou[bn.dataset.btNovo]; enviar({ tipo: 'btParear', id: bn.dataset.btNovo }); desenharConteudo(); return; }
    var bd = e.target.closest('[data-bt-dev]');
    if (bd) { var con = bd.dataset.btCon !== '1'; btEsperando[bd.dataset.btDev] = 1; if (con) { btAuto[bd.dataset.btDev] = Date.now(); delete btNaoConectou[bd.dataset.btDev]; setTimeout(function () { if (btAberto) enviar({ tipo: 'btLista' }); }, 16000); } enviar({ tipo: 'btConectar', id: bd.dataset.btDev, conectar: con }); desenharConteudo(); return; }
    var au = e.target.closest('[data-abrir-url]');
    if (au) { enviar({ tipo: 'abrir', url: au.dataset.abrirUrl }); fechar(); return; }
    var es = e.target.closest('[data-escolha]');
    if (es) { config[es.dataset.escolha] = es.dataset.valor === 'true'; salvar(); aplicarModo(); desenharConteudo(); if (es.dataset.escolha === 'pratSoLocal') setTimeout(function () { enviar({ tipo: 'pratEstado' }); }, 400); return; }
    var cs = e.target.closest('[data-casa]');
    if (cs) { pousar({ casa: cs.dataset.casa, solta: false }); setTimeout(desenharConteudo, 500); desenharConteudo(); return; }
    if (e.target.closest('[data-voltar-casa]')) { voltarParaCasa(); setTimeout(desenharConteudo, 500); return; }
    var mo = e.target.closest('[data-modo]');
    if (mo) { config.modoIlha = mo.dataset.modo; salvar(); aplicarModo(); desenharConteudo(); return; }
    if (e.target.closest('[data-explorador]')) { fechar(); enviar({ tipo: 'explorador' }); return; }
    if (e.target.closest('[data-mesa-editar]')) { fechar(); enviar({ tipo: 'mesaEditar' }); return; }
    var va = e.target.closest('[data-vao]'); if (va) { trocaCfg().vao = +va.dataset.vao; salvar(); manterRolagem(desenharConteudo); return; }
    var ch = e.target.closest('[data-chave]');
    if (ch) { trocarChave(ch.dataset.chave, ch.dataset.id); return; }
    var se = e.target.closest('[data-secao]');
    if (se) { config.secaoAjustes = paginaAjustes(se.dataset.secao); if(config.secaoAjustes==='assistente')Object.keys(asts).forEach(function(ia){asts[ia].externaPedida=false;}); seletorAberto = false; salvar(); desenharConteudo(); return; }
    var bwn = e.target.closest('[data-barra-win]');
    if (bwn) { var mant = bwn.dataset.barraWin === 'manter'; if (mant && config.barraWin !== 'manter') config.modelo = 'compacta'; config.barraWin = mant ? 'manter' : 'esconder'; salvar(); aplicarModo(); desenharConteudo(); return; }
    var bab = e.target.closest('button[data-barra-abrir]');
    var aoa = e.target.closest('[data-ao-abrir]');
    if (aoa && aberta) { config.aoAbrir = aoa.dataset.aoAbrir; salvar(); aplicarLugar(); marcarAnimando(); formaAberta(); desenharConteudo(); return; }
    if (bab && aberta) { config.barraAbrir = bab.dataset.barraAbrir; salvar(); aplicarLugar(); desenharConteudo(); return; }
    var zn = e.target.closest('button[data-zona-peca]');
    if (zn && aberta) { config.barraZonas = config.barraZonas || {}; config.barraZonas[zn.dataset.zonaPeca] = zn.dataset.zona; salvar(); aplicarModo(); ajustarPilula(); desenharConteudo(); return; }
    var fmt = e.target.closest('[data-formato]');
    var dm = e.target.closest('[data-dock-modo]');
    var iv0 = e.target.closest('[data-ilha-vao]'); if (iv0) { config.vaoIlha = +iv0.dataset.ilhaVao; salvar(); aplicarModo(); manterRolagem(desenharConteudo); return; }
    var dv0 = e.target.closest('[data-dock-vao]'); if (dv0) { dockCfg().vao = +dv0.dataset.dockVao; salvar(); aplicarModo(); manterRolagem(desenharConteudo); return; }
    if (dm) { dockCfg().modo = dm.dataset.dockModo; salvar(); aplicarModo(); desenharConteudo(); return; }
    if (fmt && aberta) { config.formato = fmt.dataset.formato; mostrandoCompleta = false; completaNoClique(); salvar(); aplicarModo(); desenharConteudo(); return; }
    var vis = e.target.closest('button[data-mgrad], button[data-eqcor], button[data-icdesk]'); // só os botões dos Ajustes (a ilha também tem esses atributos)
    if (vis && aberta) {
      if (vis.dataset.mgrad) config.midiaGrad = vis.dataset.mgrad;
      if (vis.dataset.eqcor) config.eqCor = vis.dataset.eqcor;
      if (vis.dataset.icdesk) config.iconeDesktop = vis.dataset.icdesk;
      salvar(); aplicarPecas(); aplicarCorCapa(); desenharConteudo(); return;
    }
    var cc = e.target.closest('[data-cor-conteudo]');
    var vs = e.target.closest('[data-visual]');
    var cv = e.target.closest('[data-cena]');
    if (cv && cv.dataset.cena === 'dia') { verDiaPassar(); return; }
    if (cv) { cenaTeste = cv.dataset.cena; pintarCena(); desenharConteudo(); return; }
    var dq = e.target.closest('[data-destaque]');
    if (dq) { config.inicioDestaque = dq.dataset.destaque; config.inicioOff = (config.inicioOff || []).filter(function (x) { return x !== dq.dataset.destaque; }); salvar(); manterRolagem(desenharConteudo); return; }
    if (vs) { escolherVisual(vs.dataset.visual); desenharConteudo(); return; }
    if (cc) { modeloValendo().corConteudo = cc.dataset.corConteudo; salvar(); aplicarModo(); desenharConteudo(); return; }
    var mo2 = e.target.closest('[data-modelo]');
    if (mo2) { config.modelo = mo2.dataset.modelo === 'compacta' ? 'compacta' : 'completa'; mostrandoCompleta = false; salvar(); aplicarModo(); desenharConteudo(); return; }
    var nap = e.target.closest('[data-napp]');
    if (nap) { var na = config.notifApps || (config.notifApps = {}); if (nap.dataset.nv === 'normal') delete na[nap.dataset.napp]; else na[nap.dataset.napp] = nap.dataset.nv; salvar(); desenharSino(); interacoesDesenharSino(); manterRolagem(desenharConteudo); return; }
    var pd = e.target.closest('[data-padrao]');
    if (pd) { voltarPadrao(pd.dataset.padrao); return; }
    var bj = e.target.closest('[data-bandeja]');
    if (bj) { config.bandeja = bj.dataset.bandeja === 'sim'; salvar(); atualizarVisibilidadeBandeja(); desenharConteudo(); return; }
    var bl = e.target.closest('[data-baloes]');
    if (bl) { config.baloes = bl.dataset.baloes; salvar(); enviar({ tipo: 'baloes', so: config.baloes !== 'windows' }); desenharConteudo(); return; }
    var c = e.target.closest('[data-cor]');
    if (c) { config.cor = c.dataset.cor; aplicarCor(config.cor); seletorAberto = false; salvar(); desenharConteudo(); return; }
    if (e.target.closest('#cor-guardar')) { if (!corGuardada()) config.minhasCores = minhasCores().concat([String(config.cor).toUpperCase()]).slice(-14); salvar(); manterRolagem(desenharConteudo); return; }
    var ct = e.target.closest('[data-cor-tira]'); if (ct) { config.minhasCores = minhasCores().filter(function (c) { return c !== ct.dataset.corTira; }); salvar(); manterRolagem(desenharConteudo); return; }
    if (e.target.closest('#outra-cor')) { seletorAberto = !seletorAberto; desenharConteudo(); return; }
    var en = e.target.closest('[data-energia]');
    if (en) {
      var acao = en.dataset.energia;
      if ((acao === 'reiniciar' || acao === 'desligar') && confirmando !== acao) { confirmando = acao; desenharConteudo(); return; }
      confirmando = null; fechar(); enviar({ tipo: 'energia', acao: acao }); return;
    }
    var dia = e.target.closest('[data-dia]');
    if (dia) { calSel = calSel === dia.dataset.dia ? null : dia.dataset.dia; desenharConteudo(); return; }
    if (e.target.closest('#sp-traduzir')) { config.traduzir = config.traduzir === false; salvar(); linhaAntes = -1; desenharMantendoBusca(); if (sp) marcarLetra(posAgora(sp)); return; }
    var spa = e.target.closest('[data-sp-aba]');
    if (spa) { spAbaDir = spa.dataset.spAba; linhaAntes = -1; if (spAbaDir === 'fila') enviar({ tipo: 'spotifyFila' }); if (spAbaDir === 'letra') pedirLetra(); desenharConteudo(); return; }
    var pr = e.target.closest('[data-proc]');
    if (pr) { procConfirma = { id: pr.dataset.id, acao: pr.dataset.proc }; desenharConteudo(); return; }
    var co = e.target.closest('[data-pc-ordem]');
    if (co) { config.pcOrdem = +co.dataset.pcOrdem; salvar(); desenharConteudo(); enviar({ tipo: 'pcOrdem', ordem: config.pcOrdem }); return; }
    if (e.target.closest('[data-tarefas]')) { enviar({ tipo: 'comando', nome: 'tarefas' }); fechar(); return; }
    if (e.target.closest('[data-proc-cancela]')) { procConfirma = null; desenharConteudo(); return; }
    if (e.target.closest('[data-proc-ok]') && procConfirma) { enviar({ tipo: procConfirma.acao, id: procConfirma.id }); aviso(procConfirma.acao === 'pcFechar' ? 'Fechando…' : 'Reiniciando…'); procConfirma = null; desenharConteudo(); return; }
    var cal = e.target.closest('[data-cal]');
    if (cal) { var dl = parseInt(cal.dataset.cal, 10); calDesloc = dl === 0 ? 0 : calDesloc + dl; desenharConteudo(); return; }
    if (e.target.closest('[data-novo-fixado]')) { escolhendoFixado = true; buscaFixado = ''; desenharConteudo(); var bf = document.getElementById('busca-fixado'); if (bf) bf.focus(); return; }
    if (e.target.closest('[data-voltar-fixado]')) { escolhendoFixado = false; desenharConteudo(); return; }
    var efx = e.target.closest('[data-escolher-fixado]');
    if (efx) { fixar(efx.dataset.escolherFixado, efx.dataset.nome); escolhendoFixado = false; desenharConteudo(); return; }
    var ir = e.target.closest('[data-ir]');
    var vs = e.target.closest('[data-voltar-site]');
    if (vs) { enviar({ tipo: 'voltarSite', site: vs.dataset.voltarSite }); return; }
    var fl = e.target.closest('[data-flutuar]');
    if (fl) { enviar({ tipo: 'flutuar', site: fl.dataset.flutuar }); fechar(); return; }
    if (e.target.closest('[data-letra-flutuante]')) { enviar({ tipo: 'letraFlutuante' }); return; }
    if (ir) { config.aba = ir.dataset.ir; salvar(); desenharAbas(); desenharConteudo(); pedirDados(); return; }
    var mc = e.target.closest('[data-midia]');
    if (mc) { comandarMidia(mc.dataset.midia); return; }
    var sc = e.target.closest('[data-sp]');
    if (sc) { enviar({ tipo: 'spotifyCmd', c: sc.dataset.sp, tocando: !!(sp && sp.tocando), pos: sp && sp.tem ? posAgora(sp) : 0 }); if (sc.dataset.sp === 'anterior' && sp && sp.tem && posAgora(sp) > 3) { sp.pos = 0; sp.recebido = Date.now(); tiqueTempo(); } if (sc.dataset.sp === 'tocar' && sp) { sp.pos = posAgora(sp); sp.recebido = Date.now(); sp.tocando = !sp.tocando; desenharMantendoBusca(); } return; }
    var fo = e.target.closest('[data-fonte]');
    if (fo) { config.fonteMusica = fo.dataset.fonte; salvar(); desenharConteudo(); pedirDados(); return; }
    var fc = e.target.closest('[data-conversa]');
    if (fc) { config.fonteConversa = fc.dataset.conversa; salvar(); desenharConteudo(); marcarConversaAtualVista(); return; }
    if (e.target.closest('#sp-conectar')) { if (!spConectando) { spConectando = true; enviar({ tipo: 'spotifyConectar' }); desenharConteudo(); } return; }
    if (e.target.closest('#sp-desconectar')) { enviar({ tipo: 'spotifyDesconectar' }); spListas = null; spBusca = null; return; }
    var pl = e.target.closest('[data-pular]');
    if (pl) { var np = parseInt(pl.dataset.pular, 10); enviar({ tipo: 'spotifyPular', n: np, uri: pl.dataset.uri }); if (spFila) { spFila = spFila.slice(np); desenharMantendoBusca(); } aviso('Pulando…'); return; }
    var tc = e.target.closest('[data-tocar]');
    if (tc) { enviar({ tipo: 'spotifyTocar', uri: tc.dataset.tocar }); aviso('Tocando…'); return; }
    var sd = e.target.closest('[data-saida]');
    if (sd) { enviar({ tipo: 'saida', id: sd.dataset.saida }); if (ctrl) { ctrl.saidas.forEach(function (o) { o.padrao = o.id === sd.dataset.saida; }); window.ilhota.controles(ctrl); } return; }
    if (e.target.closest('#mudo')) { enviar({ tipo: 'mudo' }); return; }
    var am = e.target.closest('[data-app-mudo]');
    if (am) { enviar({ tipo: 'appMudo', id: am.dataset.appMudo }); am.classList.toggle('mudo'); return; }
    var rp = e.target.closest('[data-rapido]');
    if (rp) {
      var n = rp.dataset.rapido;
      if (n === 'rede') { enviar({ tipo: 'abrir', url: 'ms-settings:network' }); return; }
      var atual = ctrl ? ctrl[n] : -1;
      if (atual < 0) { enviar({ tipo: 'abrir', url: n === 'noturno' ? 'ms-settings:nightlight' : n === 'bt' ? 'ms-settings:bluetooth' : 'ms-settings:notifications' }); return; }
      ctrl[n] = atual ? 0 : 1; window.ilhota.controles(ctrl);
      enviar({ tipo: 'rapido', nome: n, ligar: !!ctrl[n] }); return;
    }
    if (e.target.closest('#procurar')) { enviar({ tipo: 'procurarAtualizacao' }); return; }
    if (e.target.closest('#instalar')) { enviar({ tipo: 'instalarAtualizacao' }); aviso('Instalando… a Ilhota volta em alguns segundos'); return; }
  });
  // cidades que combinam com o que foi digitado, para escolher sem errar o nome nem o estado
  var cidAchadas = [], cidRelogio = null, cidVez = 0, cidMarca = -1;
  function fecharCidades() { cidVez++; clearTimeout(cidRelogio); cidAchadas = []; cidMarca = -1; var l = document.getElementById('cidades'); if (l) { l.hidden = true; l.innerHTML = ''; } }
  function usarCidade(x) { if (!x) return; fecharCidades(); config.cidade = x.name; config.cidadeGeo = { busca: x.name, nome: x.name, uf: x.admin1 || '', lat: x.latitude, lon: x.longitude }; tempo = null; tempoErro = ''; salvar(); pedirTempo(true); desenharConteudo(); setTimeout(desenharConteudo, 1500); }
  function marcarCidade(i) { cidMarca = i; [].forEach.call(document.querySelectorAll('#cidades button'), function (b, k) { b.classList.toggle('on', k === i); b.setAttribute('aria-selected', String(k === i)); if (k === i) b.scrollIntoView({ block: 'nearest' }); }); }
  conteudo.addEventListener('input', function (e) {
    if (e.target.id !== 'campo-cidade') return; var q = e.target.value.trim(), vez = ++cidVez, ch = norm(q); clearTimeout(cidRelogio); if (q.length < 3) { fecharCidades(); return; }
    if (cidJa[ch]) { mostrarCidades(cidJa[ch]); return; }
    // na hora, para saber que está procurando
    cidAchadas = []; cidMarca = -1; var l0 = document.getElementById('cidades'); if (!l0.querySelector('.cid-indo')) l0.innerHTML = '<span class="cid-diz" role="status">Procurando…</span>' + '<i class="cid-indo"></i>'.repeat(3); l0.hidden = false;
    cidRelogio = setTimeout(function () {
      fetch('https://geocoding-api.open-meteo.com/v1/search?count=6&language=pt&name=' + encodeURIComponent(q)).then(function (r) { return r.json(); }).then(function (j) {
        cidJa[ch] = j.results || []; if (vez === cidVez) mostrarCidades(cidJa[ch]);
      }).catch(function () { var l = document.getElementById('cidades'); if (vez === cidVez && l) l.innerHTML = '<span class="fraco">Sem conexão para procurar</span>'; });
    }, 120);
  });
  var cidJa = {};
  function mostrarCidades(r) {
    var l = document.getElementById('cidades'); if (!l) return; cidAchadas = r; cidMarca = -1; l.hidden = false;
    l.innerHTML = cidAchadas.length ? cidAchadas.map(function (x, i) { return '<button type="button" role="option" aria-selected="false" data-cidade-i="' + i + '"><b>' + esc(x.name) + '</b><span>' + esc([x.admin1, x.country].filter(Boolean).join(', ')) + '</span></button>'; }).join('') : '<span class="fraco">Nenhuma cidade com esse nome</span>';
  }
  conteudo.addEventListener('keydown', function (e) {
    if (e.target.id === 'campo-cidade' && cidAchadas.length) {
      if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { e.preventDefault(); marcarCidade((cidMarca + (e.key === 'ArrowDown' ? 1 : cidMarca < 0 ? 0 : -1) + cidAchadas.length) % cidAchadas.length); return; }
      if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); fecharCidades(); return; }
      if (e.key === 'Enter') { usarCidade(cidAchadas[Math.max(0, cidMarca)]); return; }
    }
    if (e.key !== 'Enter') return;
    if (e.target.id === 'campo-cidade') { var b1 = document.querySelector('[data-cidade-salvar]'); if (b1) b1.click(); }
    if (e.target.id === 'campo-agenda') { var b2 = document.querySelector('[data-agenda-add]'); if (b2) b2.click(); }
  });
  function conferirArquivos() { enviar({ tipo: 'pratEstado' }); if (noDrive()) return; var p = config.prateleira || []; if (p.length) enviar({ tipo: 'arquivosConferir', caminhos: p.map(function (a) { return a.caminho; }) }); }
  conteudo.addEventListener('input', function (e) {
    if (e.target.id !== 'sp-busca') return;
    spTexto = e.target.value; var q = spTexto.trim(); clearTimeout(buscaTimer);
    buscaTimer = setTimeout(function () { if (!q) { spBusca = null; desenharMantendoBusca(); } else enviar({ tipo: 'spotifyBuscar', q: q }); }, 350);
  });
  function desenharMantendoBusca() {
    var i = document.getElementById('sp-busca'), foco = document.activeElement === i, pos = i ? i.selectionStart : 0;
    desenharConteudo();
    var n = document.getElementById('sp-busca'); if (n && foco) { n.focus(); n.setSelectionRange(pos, pos); }
  }
  conteudo.addEventListener('change', function (e) {
    if (e.target.id === 'hex') {
      var v = e.target.value.trim(); if (v.charAt(0) !== '#') v = '#' + v;
      if (/^#[0-9a-fA-F]{6}$/.test(v)) { config.cor = v.toUpperCase(); aplicarCor(config.cor); salvar(); }
      desenharConteudo();
    }
  });


  // ---------- controle deslizante (nosso). data-deslizante = o que ele controla; data-v = 0..100
  function deslizanteHtml(chave, v, grosso, mudo, rotulo) {
    v = Math.max(0, Math.min(100, Math.round(v || 0)));
    return '<div class="deslizante' + (grosso ? ' grosso' : '') + (mudo ? ' mudo' : '') + '" data-deslizante="' + esc(chave) + '" data-v="' + v + '" role="slider" tabindex="0" aria-label="' + esc(rotulo) + '" aria-valuemin="0" aria-valuemax="100" aria-valuenow="' + v + '">' +
      '<div class="trilho"><span class="cheio" style="width:' + v + '%"></span><span class="bola" style="left:' + v + '%"></span></div></div>';
  }
  var arrastando = false;
  function pintarDeslizante(el, v) {
    el.dataset.v = v; el.setAttribute('aria-valuenow', v);
    el.querySelector('.cheio').style.width = v + '%'; el.querySelector('.bola').style.left = v + '%';
    var n = document.querySelector('[data-num="' + el.dataset.deslizante + '"]');
    if (n) { var md = el.dataset.deslizante.indexOf('medida:') === 0 ? el.dataset.deslizante.slice(7) : ''; n.textContent = md ? medidaTexto(md, valorMedida(md, v)) : el.dataset.deslizante === 'dock' ? Math.round(36 + v / 100 * 44) + ' px' : v; }
  }
  function valorMedida(k, pct) { var d = MEDIDAS[k]; return Math.round(d[0] + pct / 100 * (d[1] - d[0])); }
  // arrastando um tamanho: as outras telas acompanham, sem gravar nem mexer no espaço dos apps
  var outrasEm = 0;
  function mostrarNasOutras() { var n = Date.now(); if (n - outrasEm < 120) return; outrasEm = n; enviar({ tipo: 'configVivo', config: config }); }
  function mandarDeslizante(chave, v, final) {
    if (chave.indexOf('medida:') === 0) {
      var k = chave.slice(7), m = modeloValendo(), nv = valorMedida(k, v);
      if (m[k] !== nv) { m[k] = nv; aplicarPecas(); ilha.style.setProperty('--larg-pilula', larguraPilula()); atualizarPrevia(); }
      if (final) { salvar(); aplicarModo(); } else mostrarNasOutras();
      return;
    }
    if (chave === 'faixa') { config.faixaBlur = Math.max(1, v); mandarFaixa(); if (final) salvar(); else mostrarNasOutras(); return; }
    if (chave === 'dock') { var da = Math.round(36 + v / 100 * 44); if (dockCfg().alt !== da) { dockCfg().alt = da; aplicarDock(); } if (final) { salvar(); aplicarModo(); } else mostrarNasOutras(); return; }
    if (chave === 'volume') { if (ctrl && ctrl.som) ctrl.som.v = v; enviar({ tipo: 'volume', v: v }); if (dockLigada()) dockVolumeIcone(); }
    else if (chave.indexOf('app:') === 0) enviar({ tipo: 'appVolume', id: chave.slice(4), v: v });
    else if (chave.indexOf('brilho:') === 0) enviar({ tipo: 'brilho', i: parseInt(chave.slice(7), 10), v: v });
  }
  function ligarDeslizantes(raiz) {
    (raiz || conteudo).querySelectorAll('[data-deslizante]').forEach(function (el) {
      var ultimo = 0;
      function mover(e, final) {
        var r = el.querySelector('.trilho').getBoundingClientRect();
        var v = Math.round(Math.max(0, Math.min(1, (e.clientX - r.left) / r.width)) * 100);
        pintarDeslizante(el, v);
        var agora = Date.now(); if (final || agora - ultimo > 60) { ultimo = agora; mandarDeslizante(el.dataset.deslizante, v, final); }
      }
      el.addEventListener('pointerdown', function (e) {
        arrastando = true; el.setPointerCapture(e.pointerId); mover(e);
        function mv(ev) { mover(ev); }
        function fim(ev) { mover(ev, true); arrastando = false; el.removeEventListener('pointermove', mv); el.removeEventListener('pointerup', fim); }
        el.addEventListener('pointermove', mv); el.addEventListener('pointerup', fim);
      });
      el.addEventListener('keydown', function (e) {
        var d = { ArrowLeft: -2, ArrowDown: -2, ArrowRight: 2, ArrowUp: 2, PageDown: -10, PageUp: 10 }[e.key]; if (!d) return;
        e.preventDefault(); var v = Math.max(0, Math.min(100, parseInt(el.dataset.v, 10) + d)); pintarDeslizante(el, v); mandarDeslizante(el.dataset.deslizante, v, true);
      });
      el.addEventListener('wheel', function (e) {
        e.preventDefault(); var v = Math.max(0, Math.min(100, parseInt(el.dataset.v, 10) + (e.deltaY < 0 ? 2 : -2))); pintarDeslizante(el, v); mandarDeslizante(el.dataset.deslizante, v, true);
      }, { passive: false });
    });
  }

  // ---------- Controles
  var ctrl = null;
  // 0.13.1: atalho para a configuração do Windows de cada item; só aparece com o mouse em cima do cartão
  function cfgWin(url, nome, extra) {
    return '<button class="cfg-win' + (extra ? ' ' + extra : '') + '" data-abrir-url="' + url + '" aria-label="' + nome + ' no Windows" data-dica="' + nome + ' no Windows">' + svg('engrenagem', 14) + '</button>';
  }
  function telaControles() {
    if (!ctrl) return '<div class="em-breve"><span class="fraco">Carregando…</span></div>';
    var s = ctrl.som || { v: 0, mudo: false, saida: '' };
    var saidas = (ctrl.saidas || []).map(function (o) {
      return '<button class="saida' + (o.padrao ? ' ativa' : '') + '" data-saida="' + esc(o.id) + '">' + svg(o.tipo, 17, o.padrao) + '<span class="nome">' + esc(o.nome) + '</span>' + (o.padrao ? svg('check', 15) : '') + '</button>';
    }).join('');
    var brilho = (ctrl.brilho || []).map(function (b) {
      return '<div style="display:flex;flex-direction:column;gap:6px"><div style="display:flex;align-items:center;gap:8px"><span style="font-size:13px;flex:1">' + esc(b.nome) + '</span>' +
        (b.v < 0 ? '' : '<span class="num-peq" data-num="brilho:' + b.i + '">' + b.v + '</span>') + '</div>' +
        (b.v < 0 ? '<span class="fraco" style="font-size:12px">Este monitor não deixa mudar o brilho pelo PC. Dá para ligar isso no menu dele (DDC/CI).</span>' : deslizanteHtml('brilho:' + b.i, b.v, false, false, 'Brilho do ' + b.nome)) + '</div>';
    }).join('');
    var r = ctrl.rede || {}, icRede = r.tipo === 'wifi' ? 'wifi' : r.tipo === 'cabo' ? 'cabo' : 'semrede';
    function tileCfg(t, url, nome, ligado) { return '<div class="rapido-caixa">' + t + cfgWin(url, nome, ligado ? 'no-ligado' : '') + '</div>'; }
    function tile(id, ic, nome, sub, ligado) { return '<button class="rapido' + (ligado ? ' ligado' : '') + '" data-rapido="' + id + '" aria-pressed="' + !!ligado + '">' + svg(ic, 20) + '<b>' + nome + '</b><span>' + esc(sub) + '</span></button>'; }
    // setinha das redes só quando o PC tem placa de Wi-Fi (no cabo também, se tiver)
    var tileRede = tile('rede', icRede, r.tipo === 'cabo' ? 'Internet' : 'Wi-Fi', r.tipo === 'nada' ? 'Sem conexão' : (r.nome || '') + (r.internet ? '' : ' · sem internet'), r.tipo !== 'nada');
    var urlRede = r.tipo === 'wifi' || r.temWifi ? 'ms-settings:network-wifi' : 'ms-settings:network';
    var tiles = (r.temWifi === false ? tileCfg(tileRede, urlRede, 'Rede', r.tipo !== 'nada') :
      '<div class="rapido-caixa">' + tileRede + cfgWin(urlRede, 'Rede', (r.tipo !== 'nada' ? 'no-ligado ' : '') + 'com-mais') +
        '<button class="rapido-mais' + (r.tipo !== 'nada' ? ' no-ligado' : '') + (wifiAberto && setaGira !== 'wifi' ? ' aberto' : '') + '" data-wifi-mais aria-label="Redes Wi-Fi" aria-expanded="' + wifiAberto + '" data-dica="Redes Wi-Fi">' + svg('seta-dir', 14) + '</button></div>') +
      '<div class="rapido-caixa">' + tile('bt', 'bt', 'Bluetooth', ctrl.bt < 0 ? 'Não encontrado' : ctrl.bt ? 'Ligado' : 'Desligado', ctrl.bt === 1) + cfgWin('ms-settings:bluetooth', 'Bluetooth', (ctrl.bt === 1 ? 'no-ligado ' : '') + 'com-mais') +
        '<button class="rapido-mais' + (ctrl.bt === 1 ? ' no-ligado' : '') + (btAberto && setaGira !== 'bt' ? ' aberto' : '') + '" data-bt-mais aria-label="Aparelhos Bluetooth" aria-expanded="' + btAberto + '" data-dica="Aparelhos">' + svg('seta-dir', 14) + '</button></div>' +
      tileCfg(tile('noturno', 'lua', 'Modo noturno', ctrl.noturno < 0 ? 'Abrir ajuste' : ctrl.noturno ? 'Ligado' : 'Desligado', ctrl.noturno === 1), 'ms-settings:nightlight', 'Luz noturna', ctrl.noturno === 1) +
      tileCfg(tile('silencio', 'sino', 'Não perturbe', ctrl.silencio < 0 ? 'Abrir ajuste' : ctrl.silencio ? 'Ligado' : 'Desligado', ctrl.silencio === 1), 'ms-settings:notifications', 'Notificações', ctrl.silencio === 1);
    var apps = (ctrl.apps || []).map(function (a) {
      var ic = a.icone ? ' style="background-image:url(' + a.icone + ')"' : '';
      return '<div class="app-som"><button class="ic' + (a.mudo ? ' mudo' : '') + '" data-app-mudo="' + esc(a.id) + '" aria-label="' + (a.mudo ? 'Tirar o mudo de ' : 'Deixar mudo ') + esc(a.nome) + '" data-dica="' + (a.mudo ? 'Tirar o mudo' : 'Deixar mudo') + '"' + ic + '>' + (a.icone ? '' : svg('som', 14)) + '</button>' +
        '<span class="nome">' + esc(a.nome) + '</span>' + deslizanteHtml('app:' + a.id, a.v, false, a.mudo, 'Volume de ' + a.nome) + '<span class="num" data-num="app:' + esc(a.id) + '">' + a.v + '</span></div>';
    }).join('') || '<span class="fraco" style="font-size:13px">Nenhum app tocando som agora.</span>';
    return '<div class="grade" style="grid-template-columns:minmax(0,1.1fr) minmax(0,1fr);flex:1;min-height:0">' +
      '<div class="grade" style="grid-template-rows:minmax(0,1fr) auto;min-height:0">' +
        '<div class="card rola" style="display:flex;flex-direction:column;gap:12px"><div style="display:flex;align-items:center;gap:12px"><b style="font-size:14px">Volume</b>' + cfgWin('ms-settings:sound', 'Som') + '<span style="flex:1"></span><span class="grande" style="font-size:30px;letter-spacing:-1px" data-num="volume">' + s.v + '</span>' +
          '<button class="mudo-btn' + (s.mudo ? ' ativo' : '') + '" id="mudo" aria-label="' + (s.mudo ? 'Tirar o mudo' : 'Deixar mudo') + '" data-dica="' + (s.mudo ? 'Tirar o mudo' : 'Deixar mudo') + '">' + svg(s.mudo ? 'mudo' : 'som', 18, s.mudo) + '</button></div>' +
          deslizanteHtml('volume', s.v, true, s.mudo, 'Volume') + '<span class="rotulo" style="margin-top:4px">SAÍDA DE SOM</span><div style="display:flex;flex-direction:column;gap:6px">' + saidas + '</div></div>' +
        '<div class="card" style="display:flex;flex-direction:column;gap:12px"><div style="display:flex;align-items:center;gap:8px"><span class="rotulo" style="flex:1">BRILHO</span>' +
          cfgWin('ms-settings:display', 'Tela') + '</div>' + brilho + '</div></div>' +
      '<div class="grade" style="grid-template-rows:auto minmax(0,1fr);min-height:0"><div class="grade" style="grid-template-columns:repeat(2,minmax(0,1fr));gap:10px">' + tiles + '</div>' +
        (btAberto ? cartaoBt() : wifiAberto ? cartaoWifi() : '<div class="card rola cartao-dir' + entrarCartao + '" style="display:flex;flex-direction:column;gap:8px"><div style="display:flex;align-items:center;gap:8px"><span class="rotulo" style="flex:1">VOLUME POR APP</span>' + cfgWin('ms-settings:apps-volume', 'Volume dos apps') + '</div>' + apps + '</div>') + '</div></div>';
  }

  // ---------- Wi-Fi: redes por perto, conectar/desconectar; rede nova com senha vai para o painel do Windows
  var wifiAberto = false, wifiLista = null, wifiEsperando = {}, wifiFalhou = {}, wifiSenha = {};
  // seta gira para baixo enquanto o cartão desce; ao fechar, sobe e o cartão some antes de trocar
  var setaGira = null, entrarCartao = '';
  function alternarPainel(qual) {
    var abrir = qual === 'bt' ? !btAberto : !wifiAberto;
    var cartao = document.querySelector('.cartao-dir');
    function trocar() {
      btAberto = abrir && qual === 'bt'; wifiAberto = abrir && qual === 'wifi';
      if (abrir) { if (qual === 'bt') { btLista = null; btTela = 'lista'; enviar({ tipo: 'btLista' }); } else { wifiLista = null; enviar({ tipo: 'wifiLista' }); } }
      setaGira = abrir ? qual : null; entrarCartao = ' painel-entra';
      desenharConteudo(); entrarCartao = '';
      if (abrir) requestAnimationFrame(function () { requestAnimationFrame(function () {
        var s = document.querySelector(qual === 'bt' ? '[data-bt-mais]' : '[data-wifi-mais]'); if (s) s.classList.add('aberto'); setaGira = null;
      }); });
    }
    document.querySelectorAll('.rapido-mais.aberto').forEach(function (s) { s.classList.remove('aberto'); });
    if (cartao) { cartao.classList.add('painel-sai'); setTimeout(trocar, 180); } else trocar();
  }
  // troca o conteúdo do cartão da direita com a mesma animação (sai subindo, entra descendo)
  function trocarCartao(fn) {
    var cartao = document.querySelector('.cartao-dir');
    function f() { fn(); entrarCartao = ' painel-entra'; desenharConteudo(); entrarCartao = ''; }
    if (cartao) { cartao.classList.add('painel-sai'); setTimeout(f, 180); } else f();
  }
  function cartaoWifi() {
    var redes = wifiLista && wifiLista.redes || [];
    function aviso(t, botao) { return '<span class="fraco" style="font-size:13px;white-space:normal">' + t + '</span>' + (botao || ''); }
    var botaoLocal = '<button class="botao" style="align-self:flex-start" data-abrir-url="ms-settings:privacy-location">Abrir Localização</button>';
    var motivo = wifiLista && wifiLista.motivo;
    var lista = wifiLista === null ? '<span class="fraco procurando" style="font-size:13px">Procurando redes…</span>' :
      motivo === 'semWifi' ? aviso('Este PC não tem placa de Wi-Fi.') :
      motivo === 'acesso' ? aviso('O Windows não deixou a ilha ver as redes. No Windows 11, isso depende da Localização ligada.', botaoLocal) :
      motivo === 'travou' || motivo === 'erro' || !wifiLista.ok ? aviso('O Windows não respondeu. Use a “Lista do Windows”.') :
      !redes.length ? aviso('Nenhuma rede apareceu. No Windows 11, a lista de redes só aparece com a Localização ligada.', botaoLocal) :
      redes.map(function (d) {
        var esp = wifiEsperando[d.id];
        var sub = esp ? (d.conectada ? 'Desconectando…' : 'Conectando…') : d.conectada ? 'Conectada' : wifiSenha[d.id] ? 'Digite a senha na janela do Windows' : wifiFalhou[d.id] ? 'Não conectou. Tente de novo.' : d.salva ? 'Salva' : d.senha ? 'Com senha' : 'Aberta';
        return '<button class="bt-item' + (d.conectada ? ' conectado' : '') + '" data-wifi-rede="' + esc(d.id) + '" data-wifi-con="' + (d.conectada ? '1' : '0') + '"' + (esp ? ' disabled' : '') + '>' +
          '<span class="bt-ic">' + svg(['wifi0', 'wifi1', 'wifi2', 'wifi', 'wifi'][Math.max(0, Math.min(4, d.sinal))], 18) + '</span><span class="bt-txt"><b>' + esc(d.nome) + '</b><span>' +
          (d.senha && !d.conectada && !esp ? svg('cadeado', 11) + ' ' : '') + sub + '</span></span>' +
          '<span class="bt-acao">' + (esp ? '' : d.conectada ? 'Desconectar' : 'Conectar') + '</span></button>';
      }).join('');
    return '<div class="card rola cartao-dir' + entrarCartao + '" style="display:flex;flex-direction:column;gap:8px">' +
      '<div style="display:flex;align-items:center;gap:8px"><button class="cal-btn" data-wifi-voltar aria-label="Voltar">' + svg('voltar', 15) + '</button><span class="rotulo" style="flex:1">WI-FI</span>' +
      '<button class="cal-btn texto" data-abrir-url="ms-availablenetworks:" data-dica="Abrir a lista de redes do Windows">Lista do Windows</button>' +
      '<button class="cal-btn" data-abrir-url="ms-settings:network-wifi" aria-label="Ajustes do Wi-Fi" data-dica="Ajustes do Wi-Fi">' + svg('engrenagem', 15) + '</button></div>' + lista + '</div>';
  }

  // ---------- Bluetooth: aparelhos pareados, conectar/desconectar, parear novo, ajustes
  var btAberto = false, btLista = null, btEsperando = {};
  var btTela = 'lista', btNovos = null, btPareando = {}, btFalhou = {}, btCodigoAtual = null, btRemovendo = null, btAuto = {}, btNaoConectou = {}, btProcurando = false;
  function procurarBt() { btNovos = null; btProcurando = true; btFalhou = {}; enviar({ tipo: 'btProcurar' }); }
  function cartaoParear() {
    var procurandoHtml = '<span class="fraco procurando" style="font-size:13px">Procurando aparelhos perto…</span>';
    var lista = btNovos === null || (!btNovos.length && btProcurando) ? procurandoHtml :
      !btNovos.length ? '<span class="fraco" style="font-size:13px">Nenhum aparelho novo apareceu.</span>' :
      btNovos.map(function (d) {
        var p = btPareando[d.id], f = btFalhou[d.id];
        if (btCodigoAtual && btCodigoAtual.id === d.id) return '<div class="bt-codigo"><span class="bt-txt"><b>' + esc(d.nome) + '</b><span>' +
          (btCodigoAtual.confirmar ? 'Confira se o código no aparelho é igual a este:' : 'Digite este código no aparelho:') + '</span></span>' +
          '<span class="bt-numero">' + esc(btCodigoAtual.codigo) + '</span>' +
          (btCodigoAtual.confirmar ? '<div style="display:flex;gap:8px"><button class="botao cheio" data-bt-codigo="1">Conectar</button><button class="botao" data-bt-codigo="0">Cancelar</button></div>' : '') + '</div>';
        return '<button class="bt-item" data-bt-novo="' + esc(d.id) + '"' + (p ? ' disabled' : '') + '>' +
          '<span class="bt-ic">' + svg(d.tipo, 18) + '</span><span class="bt-txt"><b>' + esc(d.nome) + '</b><span>' +
          (p ? 'Pareando…' : f ? 'Não deu. Tente de novo.' : 'Pronto para parear') + '</span></span>' +
          '<span class="bt-acao">' + (p ? '' : 'Parear') + '</span></button>';
      }).join('') + (btProcurando ? procurandoHtml : '');
    return '<div class="card rola cartao-dir' + entrarCartao + '" style="display:flex;flex-direction:column;gap:8px">' +
      '<div style="display:flex;align-items:center;gap:8px"><button class="cal-btn" data-bt-tela="lista" aria-label="Voltar">' + svg('voltar', 15) + '</button><span class="rotulo" style="flex:1">PAREAR NOVO</span>' +
      (btNovos === null || btProcurando ? '' : '<button class="cal-btn texto" data-bt-procurar>Procurar de novo</button>') + '</div>' +
      '<span class="fraco" style="font-size:12px">Deixe o aparelho em modo de pareamento.</span>' + lista +
      '<button class="link-fraco" data-abrir-url="ms-settings-connectabledevices:devicediscovery" style="margin-top:auto">Não achou? Procurar pelo Windows</button></div>';
  }
  function cartaoBt() {
    if (btTela === 'parear') return cartaoParear();
    var lista = btLista === null ? '<span class="fraco" style="font-size:13px">Procurando…</span>' : !btLista.length ? '<span class="fraco" style="font-size:13px">Nenhum aparelho pareado.</span>' :
      btLista.map(function (d) {
        var esp = btEsperando[d.id];
        if (btRemovendo === d.id) return '<div class="bt-linha bt-confirma"><span class="bt-ic">' + svg(d.tipo, 18) + '</span><span class="bt-txt"><b>Remover ' + esc(d.nome) + '?</b><span>Para usar de novo, vai precisar parear outra vez.</span></span>' +
          '<button class="botao perigo" data-bt-remover-sim="' + esc(d.id) + '">Remover</button><button class="botao" data-bt-remover-nao>Cancelar</button></div>';
        return '<div class="bt-linha"><button class="bt-item' + (d.conectado ? ' conectado' : '') + '" data-bt-dev="' + esc(d.id) + '" data-bt-con="' + (d.conectado ? '1' : '0') + '"' + (esp ? ' disabled' : '') + '>' +
          '<span class="bt-ic">' + svg(d.tipo, 18, d.conectado) + '</span><span class="bt-txt"><b>' + esc(d.nome) + '</b><span>' +
          (esp ? (d.conectado ? 'Desconectando…' : 'Conectando…') : d.conectado ? 'Conectado' : btNaoConectou[d.id] ? 'Não conectou. Pode estar ligado em outro aparelho.' : 'Não conectado') + '</span></span>' +
          '<span class="bt-acao">' + (esp ? '' : d.conectado ? 'Desconectar' : 'Conectar') + '</span></button>' +
          (esp ? '' : '<button class="bt-lixo" data-bt-remover="' + esc(d.id) + '" aria-label="Remover ' + esc(d.nome) + '" data-dica="Remover aparelho">' + svg('lixo', 15) + '</button>') + '</div>';
      }).join('');
    return '<div class="card rola cartao-dir' + entrarCartao + '" style="display:flex;flex-direction:column;gap:8px">' +
      '<div style="display:flex;align-items:center;gap:8px"><button class="cal-btn" data-bt-voltar aria-label="Voltar">' + svg('voltar', 15) + '</button><span class="rotulo" style="flex:1">BLUETOOTH</span>' +
      '<button class="cal-btn texto" data-bt-tela="parear" data-dica="Parear um aparelho novo">' + svg('mais', 14) + '&nbsp;Parear novo</button>' +
      '<button class="cal-btn" data-abrir-url="ms-settings:bluetooth" aria-label="Ajustes do Bluetooth" data-dica="Ajustes do Bluetooth">' + svg('engrenagem', 15) + '</button></div>' +
      (ctrl && ctrl.bt === 0 ? '<span class="fraco" style="font-size:13px">O Bluetooth está desligado.</span>' : lista) + '</div>';
  }

  // ---------- PC
  var pcDados = null, procConfirma = null;
  function gb(n) { return String(n).replace('.', ',') + ' GB'; }
  function colunaPc(n, nome, larg) {
    return '<button class="rotulo col-pc' + ((config.pcOrdem || 0) === n ? ' ativa' : '') + '" data-pc-ordem="' + n + '" style="width:' + larg + 'px" aria-label="Ordenar por ' + nome.toLowerCase() + '">' + nome + '</button>';
  }
  var pcPartes = [], PC_NOMES = { motor: 'motor do navegador', 'ilhota.app': 'a ilha' };
  function pcPartesTxt(n) { return pcPartes.slice(0, n).map(function (x) { var s = Object.keys(SUBS).reduce(function (l, k) { return l.concat(SUBS[k]); }, []).find(function (y) { return x.nome.indexOf(y[0] === 'ytmusic' ? 'music.youtube' : y[0]) >= 0; }); return (PC_NOMES[x.nome] || (s ? s[2] : x.nome)) + ' ' + tam(x.mb); }).join(' · '); }
  function pcMemoria(d) {
    var r = d.ram; if (!r) return ''; var a = config.ramAuto || 0;
    return '<div class="card lz-mem"><span class="lz-mm"><b>Memória em uso</b><span>' + [['menor', r.menor], ['média', r.media], ['maior', r.maior]].map(function (x) { return x[0] + ' ' + gb(x[1]); }).join(' · ') + '</span></span>' +
      '<span class="lz-ms"><span class="fraco">Liberar sozinha</span><div class="segs">' + [[0, 'Nunca'], [80, 'Em 80%'], [90, 'Em 90%']].map(function (x) { return '<button data-lz="ramAuto:' + x[0] + '" class="' + (a === x[0] ? 'ativa' : '') + '" aria-pressed="' + (a === x[0]) + '">' + x[1] + '</button>'; }).join('') + '</div></span>' +
      '<button class="botao" data-lz="ram"' + (lz.ram === 'indo' ? ' disabled' : '') + '>' + (lz.ram === 'indo' ? 'Liberando…' : typeof lz.ram === 'number' ? (lz.ram >= 50 ? tam(lz.ram) + ' liberados' : 'Já estava livre') : 'Liberar memória') + '</button></div>';
  }
  function telaPc() {
    var d = pcDados;
    if (!d) return '<div class="em-breve"><span class="fraco">Carregando…</span></div>';
    function stat(rot, sub, valor, pct) { return '<div class="card stat"><span class="rotulo reticencias">' + rot + '</span><span class="valor">' + valor + '</span><div class="barrinha"><i style="width:' + Math.max(0, Math.min(100, pct)) + '%"></i></div><span class="fraco reticencias" style="font-size:12px">' + esc(sub) + '</span></div>'; }
    var cards = stat('PROCESSADOR', d.cpuNome || '', (d.cpu != null ? d.cpu : '–') + '%', d.cpu || 0);
    if (d.gpu) cards += stat('VÍDEO', d.gpu.nome, d.gpu.uso + '%' + (d.gpu.temp ? '<small style="font-size:14px;color:var(--fraco);letter-spacing:0;margin-left:8px">' + d.gpu.temp + '°C</small>' : ''), d.gpu.uso);
    if (d.gpu && d.gpu.memTotal) cards += stat('MEMÓRIA DE VÍDEO', 'de ' + gb(d.gpu.memTotal), gb(d.gpu.memUsada), d.gpu.memUsada / d.gpu.memTotal * 100);
    cards += stat('MEMÓRIA', 'de ' + gb(d.ramTotal), gb(d.ramUsada), d.ramTotal ? d.ramUsada / d.ramTotal * 100 : 0);
    (d.discos || []).slice(0, 1).forEach(function (k) { cards += stat('DISCO ' + esc(k.letra), 'de ' + k.total + ' GB', k.usado + ' GB', k.total ? k.usado / k.total * 100 : 0); });
    var procs = (d.apps || []).map(function (p) {
      var conf = procConfirma && procConfirma.id === p.id;
      var acoes = conf ? '<span class="fraco" style="font-size:12px">' + (procConfirma.acao === 'pcFechar' ? 'Fechar' : 'Reiniciar') + ' ' + esc(p.nome) + '?</span><button class="mini-btn principal" data-proc-ok="1">Sim</button><button class="mini-btn" data-proc-cancela="1">Não</button>'
        : p.id === 'Ilhota' ? '' // a própria ilha: fechar por aqui derrubava tudo sem a pessoa saber
        : '<button class="mini-btn" data-proc="pcReiniciar" data-id="' + esc(p.id) + '">' + svg('girar', 13) + 'Reiniciar</button><button class="mini-btn" data-proc="pcFechar" data-id="' + esc(p.id) + '">' + svg('x', 13) + 'Fechar</button>';
      return '<div class="proc' + (conf ? ' confirmando' : '') + '"><span class="ic"' + (p.icone ? ' style="background-image:url(' + p.icone + ')"' : '') + '></span><span class="nome">' + esc(p.nome) + (p.id === 'Ilhota' && pcPartes.length ? '<small title="' + esc(pcPartesTxt(20)) + '">' + esc(pcPartesTxt(4)) + '</small>' : '') + '</span><span class="acoes">' + acoes + '</span>' +
        '<span class="m">' + (p.ram >= 1024 ? (p.ram / 1024).toFixed(1).replace('.', ',') + ' GB' : p.ram + ' MB') + '</span><span class="c">' + String(p.cpu).replace('.', ',') + '%</span><span class="g">' + (p.gpu != null ? String(p.gpu).replace('.', ',') + '%' : '–') + '</span></div>';
    }).join('');
    return '<div style="display:flex;flex-direction:column;gap:12px;flex:1;min-height:0"><div class="grade" style="grid-template-columns:repeat(' + (d.gpu ? 5 : 3) + ',minmax(0,1fr))">' + cards + '</div>' + pcMemoria(d) +
      '<div class="card rola" style="flex:1;display:flex;flex-direction:column;gap:2px"><div style="display:flex;align-items:center;gap:10px;margin-bottom:6px"><span class="rotulo" style="flex:1">O QUE MAIS ESTÁ GASTANDO</span><button class="mini-btn" data-tarefas>' + svg('pc', 13) + 'Gerenciador de Tarefas</button>' + colunaPc(0, 'MEMÓRIA', 80) + colunaPc(1, 'PROC.', 52) + colunaPc(2, 'VÍDEO', 52) + '</div>' + procs + '</div></div>';
  }

  // ---------- 0.27: PC > Uso, Limpeza, Programas e Windows (o trabalho é feito em Limpeza.cs e AjustesWindows.cs)
  function tam(mb) { return mb >= 1000 ? (mb / 1024).toFixed(1).replace('.', ',') + ' GB' : mb >= 1 ? Math.round(mb) + ' MB' : 'menos de 1 MB'; }
  var LZ_SUBS = [['uso', 'pc', 'Uso'], ['limpeza', 'gota', 'Limpeza'], ['programas', 'lista', 'Programas'], ['windows', 'janelas', 'Windows']];
  var LZ_GRUPOS = [['anuncios', 'ANÚNCIOS E SUGESTÕES'], ['fundo', 'EM SEGUNDO PLANO'], ['inicio', 'ABREM JUNTO COM O WINDOWS']];
  var lz = { disco: null, medindo: false, aberto: null, itens: null, marcados: {}, fase: '', indo: '', feito: null, progs: null, busca: '', prog: null, progFase: '', restos: [], restosOff: {}, win: null, antes: null, aj: { tem: false }, sensor: null, ram: '', proxima: null };
  function ajTexto() { return lz.aj.ocupado ? 'Responda ao aviso do Windows…' : lz.aj.falhou ? 'Não deu certo. Tente de novo.' : 'Limpa pastas do Windows, libera mais memória e faz a tecla Windows funcionar com o Gerenciador de Tarefas na frente. O Windows pede sua autorização uma vez.'; }
  function lzSub() { return LZ_SUBS.some(function (x) { return x[0] === config.pcSub; }) ? config.pcSub : 'uso'; }
  function lzPedir(q, o) { o = o || {}; o.tipo = 'limpeza'; o.q = q; enviar(o); }
  function lzEntrar() {
    var s = lzSub();
    if (s === 'limpeza') { lzPedir('espaco'); if (config.limpezaAuto) lzPedir('proxima', { quando: config.limpezaAuto }); if (!lz.fase) lzPedir('itens'); }
    else if (s === 'programas') { if (!lz.progFase) lzPedir('programas'); }
    else if (s === 'windows') lzPedir('windows');
  }
  function lzMarcado(x) { var g = (config.limpezaItens || {})[x.id]; return !x.aberto && (lz.marcados[x.id] !== undefined ? lz.marcados[x.id] : g !== undefined ? g : x.on); }
  function lzMarca(on) { return '<span class="lz-marca' + (on ? ' on' : '') + '" aria-hidden="true">' + (on ? svg('ok', 13) : '') + '</span>'; }
  function lzTopo(extra) {
    var s = lzSub();
    return '<div class="lz-acao"><div class="fontes">' + LZ_SUBS.map(function (x) { return '<button class="fonte' + (x[0] === s ? ' ativa' : '') + '" data-lz="sub:' + x[0] + '"' + (x[0] === s ? ' aria-current="page"' : '') + '>' + svg(x[1], 16, x[0] === s) + x[2] + '</button>'; }).join('') + '</div>' + (extra || '') + '</div>';
  }
  function lzEspaco() {
    var d = lz.disco;
    if (!d) return '<div class="card lz-col"><div class="em-breve"><span class="fraco">' + (lz.medindo === null ? 'Não consegui medir o disco.' : 'Medindo o disco…') + '</span></div></div>';
    var max = d.partes.reduce(function (m, p) { return Math.max(m, p.mb); }, 1);
    return '<div class="card lz-col"><div class="lz-cab"><div style="flex:1"><span class="lz-num">' + tam(d.total - d.usado) + '</span><span class="fraco"> livres de ' + tam(d.total) + '</span></div>' +
      '<button class="cal-btn" data-lz="medir" aria-label="Medir de novo" data-dica="Medir de novo"' + (lz.medindo ? ' disabled' : '') + '>' + (lz.medindo ? '<i class="lz-roda"></i>' : svg('girar', 15)) + '</button></div>' +
      '<div class="barrinha"><i style="width:' + d.usado / d.total * 100 + '%"></i></div><div class="rola lz-lista">' +
      d.partes.map(function (p) {
        var tem = p.itens && p.itens.length, ab = tem && lz.aberto === p.id, tag = tem ? 'button' : 'div';
        return '<' + tag + ' class="lz-parte"' + (tem ? ' data-lz="parte:' + p.id + '" aria-expanded="' + ab + '"' : '') + '><span class="lz-pn"><b>' + esc(p.nome) + '</b>' + (tem ? '<i class="lz-seta' + (ab ? ' aberta' : '') + '">' + svg('dir', 12) + '</i>' : '') + '<em>' + tam(p.mb) + '</em></span><span class="barrinha"><i style="width:' + p.mb / max * 100 + '%"></i></span></' + tag + '>' +
          (ab ? '<div class="lz-dentro">' + p.itens.map(function (x, i) { return x.caminho ? '<button data-lz="pasta:' + p.id + ':' + i + '" aria-label="Abrir a pasta de ' + esc(x.nome) + '"><span>' + esc(x.nome) + '</span><em>' + tam(x.mb) + '</em></button>' : '<div><span>' + esc(x.nome) + '</span><em>' + tam(x.mb) + '</em></div>'; }).join('') + '</div>' : '');
      }).join('') + (lz.medindo && d.parcial ? '<span class="fraco lz-mede">Medindo o resto…</span>' : '') + '</div><button class="linha-chave" data-lz="avisar" role="switch" aria-checked="' + (config.limpezaAvisar !== false) + '"><span style="flex:1">Avisar se uma pasta crescer 5 GB na semana</span><i class="chave' + (config.limpezaAvisar !== false ? ' ligada' : '') + '"></i></button>' +
      '<div class="linha-chave lz-auto"><span class="lz-wt" style="flex:1"><span>Limpar sozinha</span>' + (config.limpezaAuto && lz.proxima ? '<small>' + lzQuando(lz.proxima) + '</small>' : '') + '</span><div class="segs">' + [['', 'Nunca'], ['semana', 'Por semana'], ['mes', 'Por mês']].map(function (x) { return '<button data-lz="auto:' + x[0] + '" class="' + ((config.limpezaAuto || '') === x[0] ? 'ativa' : '') + '" aria-pressed="' + ((config.limpezaAuto || '') === x[0]) + '">' + x[1] + '</button>'; }).join('') + '</div></div>' +
      (lz.sensor === null ? '' : '<button class="linha-chave" data-lz="sensor" role="switch" aria-checked="' + lz.sensor + '"><span class="lz-wt" style="flex:1"><span>Sensor de Armazenamento</span><small>O próprio Windows apaga os temporários dele</small></span><i class="chave' + (lz.sensor ? ' ligada' : '') + '"></i></button>') + '</div>';
  }
  function lzQuando(t) { return t <= Date.now() ? 'Assim que o PC ficar parado' : 'Próxima: ' + new Date(t).toLocaleDateString('pt-BR', { day: 'numeric', month: 'long' }); }
  // o que só o ajudante alcança
  function lzAjudante() {
    var a = lz.aj; if (a.tem && !a.velho && !a.ocupado) return '';
    return '<div class="lz-aj">' + svg('cadeado', 18) + '<span class="bt-txt"><b>' + (a.velho ? 'O ajudante mudou' : 'Limpar também o Windows') + '</b><span>' + (a.ocupado ? 'Responda ao aviso do Windows' : a.falhou ? 'Não deu certo. Tente de novo.' : 'Pede sua autorização uma vez') + '</span></span><button class="botao" data-lz="ajudante"' + (a.ocupado ? ' disabled' : '') + '>' + (a.velho ? 'Atualizar' : 'Ligar') + '</button></div>';
  }
  function lzLimpeza() {
    var its = lz.itens, corpo;
    if (!its) corpo = '<div class="em-breve"><span class="fraco">Procurando o que dá para limpar…</span></div>';
    else {
      var sel = its.filter(lzMarcado), soma = sel.reduce(function (a, x) { return a + x.mb; }, 0), oc = lz.fase === 'limpando';
      var pe = oc ? '<button class="botao principal lz-largo" disabled>Limpando…</button>'
        : lz.fase === 'confirma' && soma ? '<span class="lz-perg">Apagar ' + (sel.length === 1 ? '1 item' : sel.length + ' itens') + '? Não vai para a Lixeira.</span><button class="botao" data-lz="nao">Cancelar</button><button class="botao perigo" data-lz="apagar">Apagar ' + tam(soma) + '</button>'
        : '<button class="botao principal lz-largo" data-lz="limpar"' + (soma ? '' : ' disabled') + '>' + (soma ? 'Limpar ' + tam(soma) : 'Escolha o que limpar') + '</button>';
      corpo = (lz.feito !== null ? '<div class="lz-ok">' + svg('ok', 16) + '<b>' + (lz.feito >= 1 ? tam(lz.feito) + ' liberados' : 'Nada saiu: estava tudo em uso') + '</b></div>' : '') +
        (its.length ? '<div class="rola lz-lista">' + its.map(function (x) {
          var on = lzMarcado(x);
          return '<button class="lz-item' + (lz.indo === x.id ? ' indo' : '') + '" data-lz="item:' + x.id + '" role="checkbox" aria-checked="' + on + '"' + (oc || x.aberto ? ' disabled' : '') + '>' + lzMarca(on) + '<span class="bt-txt"><b>' + esc(x.nome) + '</b><span>' + (x.aberto ? 'Feche o ' + esc(x.aberto) + ' para limpar' : esc(x.sub)) + '</span></span><em>' + tam(x.mb) + '</em></button>';
        }).join('') + '</div>' + lzAjudante() + '<div class="lz-pe">' + pe + '</div>' : '<div class="em-breve"><b>Tudo limpo</b></div>' + lzAjudante());
    }
    return '<div class="lz-dois">' + lzEspaco() + '<div class="card lz-col">' + corpo + '</div></div>';
  }
  function lzProgAtual() { return (lz.progs || []).filter(function (x) { return x.id === lz.prog; })[0]; }
  function lzListaProgs() {
    if (!lz.progs) return '<div class="em-breve"><span class="fraco">Lendo os programas…</span></div>';
    var b = norm(lz.busca.trim()), l = lz.progs.filter(function (p) { return !b || norm(p.nome).indexOf(b) >= 0 || norm(p.editor).indexOf(b) >= 0 || p.id === lz.prog; });
    if (!l.length) return '<div class="em-breve"><span class="fraco">Nenhum programa com esse nome</span></div>';
    return l.map(function (p) {
      var f = lz.prog === p.id ? lz.progFase : '';
      if (f === 'restos') {
        var on = lz.restos.filter(function (r, i) { return !lz.restosOff[i]; }), s = on.reduce(function (a, r) { return a + r.mb; }, 0);
        return '<div class="lz-restos"><b>' + esc(p.nome) + ' saiu. Ficou isto para trás:</b>' + lz.restos.map(function (r, i) { return '<button class="lz-item" data-lz="resto:' + i + '" role="checkbox" aria-checked="' + !lz.restosOff[i] + '">' + lzMarca(!lz.restosOff[i]) + '<span class="bt-txt"><b>' + esc(r.nome) + '</b><span>' + esc(r.onde) + '</span></span><em>' + tam(r.mb) + '</em></button>'; }).join('') +
          '<div class="lz-pe"><span class="lz-perg">Vai para a Lixeira.</span><button class="botao" data-lz="deixar">Deixar</button><button class="botao perigo" data-lz="apagarRestos"' + (on.length ? '' : ' disabled') + '>Apagar' + (s >= 1 ? ' ' + tam(s) : '') + '</button></div></div>';
      }
      return '<div class="lz-prog">' + (p.icone ? '<span class="lz-ic img" style="background-image:url(' + p.icone + ')"></span>' : '<span class="lz-ic">' + svg('app', 16) + '</span>') + '<span class="bt-txt"><b>' + (f === 'pergunta' ? 'Desinstalar ' + esc(p.nome) + '?' : esc(p.nome)) + '</b><span>' + (f === 'tirando' ? 'Siga a janela do desinstalador' : esc(p.editor)) + '</span></span>' +
        (f === 'pergunta' ? '<button class="botao" data-lz="progNao">Cancelar</button><button class="botao perigo" data-lz="progSim">Desinstalar</button>'
          : f === 'tirando' ? '<button class="botao" data-lz="progParar">Parar de esperar</button>'
          : (p.mb ? '<em>' + tam(p.mb) + '</em>' : '') + '<button class="botao" data-lz="prog:' + esc(p.id) + '"' + (lz.progFase === 'tirando' || lz.progFase === 'restos' ? ' disabled' : '') + ' aria-label="Desinstalar ' + esc(p.nome) + '">Desinstalar</button>') + '</div>';
    }).join('');
  }
  function lzProgramas() {
    return '<div class="card lz-col" style="flex:1"><label class="lz-busca">' + svg('busca', 16) + '<input id="lz-q" placeholder="Procurar programa" aria-label="Procurar programa" autocomplete="off" spellcheck="false" value="' + esc(lz.busca) + '"></label><div class="rola lz-lista" id="lz-progs">' + lzListaProgs() + '</div></div>';
  }
  function lzWindows() {
    var w = lz.win; if (!w) return lzTopo() + '<div class="em-breve"><span class="fraco">Carregando…</span></div>';
    var falta = w.itens.filter(function (x) { return x.rec && x.on; }).length;
    function grupo(g) {
      var l = w.itens.filter(function (x) { return x.grupo === g[0]; });
      return '<div class="card lz-grupo"><span class="rotulo">' + g[1] + '</span>' + l.map(function (x) {
        return '<button class="linha-chave" data-lz="win:' + esc(x.id) + '" role="switch" aria-checked="' + x.on + '">' + (g[0] === 'inicio' ? '<i class="lz-ini"' + (x.icone ? ' style="background-image:url(' + x.icone + ')"' : '') + '></i>' : '') + '<span class="lz-wt"><span>' + esc(x.nome) + '</span>' + (x.sub ? '<small>' + esc(x.sub) + '</small>' : '') + '</span><i class="chave' + (x.on ? ' ligada' : '') + '"></i></button>';
      }).join('') + (g[0] === 'inicio' ? (l.length ? '' : '<span class="fraco aj-ajuda">Nenhum app seu abre sozinho.</span>') + '<button class="link-fraco" data-abrir-url="ms-settings:startupapps">Ver os outros no Windows</button>' : '') + '</div>';
    }
    return lzTopo('<span style="flex:1"></span>' + (w.mudou ? '<button class="padrao-btn" style="align-self:center" data-lz="winPadrao">' + svg('desfazer', 14) + '<span>Voltar como estava</span></button>' : '') +
      (lz.antes ? '<span class="lz-ok">' + svg('ok', 16) + '<b>Pronto</b></span><button class="botao" data-lz="winDesfazer">Desfazer</button>' : falta ? '<button class="botao principal" data-lz="winTudo">Desligar ' + (falta === 1 ? 'a recomendada' : 'as ' + falta + ' recomendadas') + '</button>' : '')) +
      '<div class="rola lz-dois solto">' + '<div class="lz-pilha">' + grupo(LZ_GRUPOS[0]) + '</div><div class="lz-pilha">' + grupo(LZ_GRUPOS[1]) + grupo(LZ_GRUPOS[2]) + '</div></div>';
  }
  function telaPcTudo() {
    var s = lzSub();
    return '<div class="lz-tela">' + (s === 'windows' ? lzWindows() : lzTopo() + (s === 'limpeza' ? lzLimpeza() : s === 'programas' ? lzProgramas() : telaPc())) + '</div>';
  }
  // redesenha só se a tela é a da vez, sem perder o foco do teclado nem o que está sendo digitado
  function lzDesenhar(sub) {
    if (!aberta || config.aba !== 'pc' || (sub && lzSub() !== sub)) return;
    var a = document.activeElement, k = a && a.dataset && a.dataset.lz;
    if (a && a.id === 'lz-q') { var l = document.getElementById('lz-progs'), y = l.scrollTop; l.innerHTML = lzListaProgs(); l.scrollTop = y; return; }
    desenharConteudo(); if (k) lzFoco(k);
  }
  function lzFoco(k) { var n = [].filter.call(conteudo.querySelectorAll('[data-lz]'), function (x) { return x.dataset.lz === k; })[0]; if (n) n.focus({ preventScroll: true }); }
  function lzTirarProg() { lz.progs = (lz.progs || []).filter(function (x) { return x.id !== lz.prog; }); lz.prog = null; lz.progFase = ''; }
  function lzReceber(o, d) {
    if (o === 'medindo') { lz.medindo = d ? true : lz.disco ? false : null; lzDesenhar('limpeza'); }
    else if (o === 'espaco') { lz.disco = d; lz.medindo = !!d.parcial; lzDesenhar('limpeza'); }
    else if (o === 'itens') { if (lz.fase !== 'limpando') { lz.itens = d; lzDesenhar('limpeza'); } }
    else if (o === 'ajudante') { lz.aj = d; lzDesenhar('limpeza'); if (aberta && config.aba === 'personalizar' && config.secaoAjustes === 'inicio') desenharConteudo(); }
    else if (o === 'proxima') { lz.proxima = d; lzDesenhar('limpeza'); }
    else if (o === 'sensor') { lz.sensor = d; lzDesenhar('limpeza'); }
    else if (o === 'memoria') { lz.ram = d.mb; enviar({ tipo: 'pc' }); lzDesenhar('uso'); }
    else if (o === 'sozinha') mostrarToast({ id: Date.now() * 1000, app: 'Ilhota', limpeza: true, titulo: 'Limpeza feita', texto: tam(d.mb) + ' liberados.', hora: new Date().toISOString() });
    else if (o === 'limpando') { lz.indo = d.id; lzDesenhar('limpeza'); }
    else if (o === 'limpou') {
      if (lz.disco) lz.disco.usado = Math.max(0, lz.disco.usado - d.mb);
      lz.fase = ''; lz.indo = ''; lz.feito = d.mb; lz.itens = d.itens; lz.marcados = {}; d.itens.forEach(function (x) { lz.marcados[x.id] = false; }); // o que sobrou não volta marcado
      lzDesenhar('limpeza'); if (!aberta || config.aba !== 'pc') lz.feito = null;
    }
    else if (o === 'programas') { if (!lz.progFase) { lz.progs = d; lzDesenhar('programas'); } }
    else if (o === 'programa') {
      if (d.id !== lz.prog) return; var p = lzProgAtual(), nome = p ? p.nome : 'O programa';
      if (d.fase === 'restos') { lz.progFase = 'restos'; lz.restos = d.restos; lz.restosOff = {}; }
      else if (d.fase === 'saiu') { lzTirarProg(); aviso(nome + ' saiu, sem deixar nada'); }
      else { lz.prog = null; lz.progFase = ''; aviso(d.fase === 'erro' ? 'Não consegui abrir o desinstalador de ' + nome : nome + ' continua instalado'); }
      lzDesenhar('programas');
    }
    else if (o === 'restosFim') aviso(d.ficaram ? 'Parte dos restos ficou: está em uso ou pede administrador' : 'Os restos foram para a Lixeira');
    else if (o === 'windows') { lz.win = d; lzDesenhar('windows'); }
    else if (o === 'cresceu') mostrarToast({ id: Date.now() * 1000, app: 'Ilhota', limpeza: true, titulo: d.nome + ' cresceu ' + tam(d.mb), texto: 'Na última semana. Clique para ver o espaço.', hora: new Date().toISOString() });
  }
  function lzMudarWin(m) { lz.win.itens.forEach(function (x) { if (m[x.id] !== undefined) x.on = m[x.id]; }); lz.win.mudou = true; lzPedir('windowsMudar', { mudar: m }); }
  conteudo.addEventListener('input', function (e) { if (e.target.id === 'lz-q') { lz.busca = e.target.value; document.getElementById('lz-progs').innerHTML = lzListaProgs(); } });
  conteudo.addEventListener('click', function (e) {
    var b = e.target.closest('[data-lz]'); if (!b || b.disabled) return;
    var i = b.dataset.lz.indexOf(':'), acao = i < 0 ? b.dataset.lz : b.dataset.lz.slice(0, i), v = i < 0 ? '' : b.dataset.lz.slice(i + 1), foco = '', m = {};
    if (acao === 'sub') {
      if (v === lzSub()) return;
      config.pcSub = v; salvar(); lz.antes = null; if (lz.fase === 'confirma') lz.fase = ''; if (lz.fase !== 'limpando') lz.feito = null; if (lz.progFase === 'pergunta') { lz.prog = null; lz.progFase = ''; }
      desenharConteudo(); pedirDados(); lzFoco('sub:' + v); return;
    }
    else if (acao === 'medir') { lz.medindo = true; lzPedir('espaco', { denovo: true }); }
    else if (acao === 'parte') lz.aberto = lz.aberto === v ? null : v;
    else if (acao === 'pasta') { var pp = v.split(':'), pt = lz.disco.partes.filter(function (x) { return x.id === pp[0]; })[0]; enviar({ tipo: 'abrirArquivo', caminho: pt.itens[+pp[1]].caminho }); fechar(); return; }
    else if (acao === 'auto') { if (v) config.limpezaAuto = v; else delete config.limpezaAuto; salvar(); lz.proxima = null; lzPedir('proxima', { quando: v }); }
    else if (acao === 'sensor') { lz.sensor = !lz.sensor; lzPedir('sensor', { on: lz.sensor }); }
    else if (acao === 'ajudante') { lz.aj = Object.assign({}, lz.aj, { ocupado: true }); lzPedir('ajudante', { on: true }); }
    else if (acao === 'ram') { lz.ram = 'indo'; lzPedir('memoria'); }
    else if (acao === 'ramAuto') { if (+v) config.ramAuto = +v; else delete config.ramAuto; salvar(); }
    else if (acao === 'avisar') { config.limpezaAvisar = config.limpezaAvisar === false; salvar(); }
    else if (acao === 'item') { lz.itens.forEach(function (x) { if (x.id === v) { lz.marcados[v] = !lzMarcado(x); config.limpezaItens = config.limpezaItens || {}; if (lz.marcados[v] === x.on) delete config.limpezaItens[v]; else config.limpezaItens[v] = lz.marcados[v]; salvar(); } }); lz.fase = ''; lz.feito = null; }
    else if (acao === 'limpar') { lz.fase = 'confirma'; lz.feito = null; foco = 'nao'; }
    else if (acao === 'nao') { lz.fase = ''; foco = 'limpar'; }
    else if (acao === 'apagar') { lz.fase = 'limpando'; lzPedir('limpar', { ids: lz.itens.filter(lzMarcado).map(function (x) { return x.id; }) }); }
    else if (acao === 'prog') { lz.prog = v; lz.progFase = 'pergunta'; foco = 'progNao'; }
    else if (acao === 'progNao') { foco = 'prog:' + lz.prog; lz.prog = null; lz.progFase = ''; }
    else if (acao === 'progSim') { lz.progFase = 'tirando'; lzPedir('desinstalar', { id: lz.prog }); }
    else if (acao === 'progParar') { lz.prog = null; lz.progFase = ''; lzPedir('pararEspera'); lzPedir('programas'); }
    else if (acao === 'resto') lz.restosOff[v] = !lz.restosOff[v];
    else if (acao === 'deixar') lzTirarProg();
    else if (acao === 'apagarRestos') { lzPedir('restos', { itens: lz.restos.map(function (r, n) { return n; }).filter(function (n) { return !lz.restosOff[n]; }) }); lzTirarProg(); }
    else if (acao === 'win') { lz.win.itens.forEach(function (x) { if (x.id === v) m[v] = !x.on; }); lz.antes = null; lzMudarWin(m); }
    else if (acao === 'winTudo') { lz.antes = {}; lz.win.itens.forEach(function (x) { if (x.rec && x.on) { m[x.id] = false; lz.antes[x.id] = true; } }); lzMudarWin(m); foco = 'winDesfazer'; }
    else if (acao === 'winDesfazer') { m = lz.antes; lz.antes = null; lzMudarWin(m); foco = 'winTudo'; }
    else if (acao === 'winPadrao') { lz.antes = null; lzPedir('windowsPadrao'); }
    lzDesenhar(); if (foco) lzFoco(foco);
  });

  // ---------- pedir dados só com a aba aberta
  var pedidoTimer = null;
  function pedirDados() {
    clearTimeout(pedidoTimer);
    if (!aberta) return;
    if (config.aba === 'jogos') jgEntrar();
    if (config.aba === 'controles') { if (!arrastando) enviar({ tipo: 'controles' }); pedidoTimer = setTimeout(pedirDados, 3000); }
    else if (config.aba === 'pc' && lzSub() !== 'uso') lzEntrar();
    else if (config.aba === 'pc') { enviar({ tipo: 'pcOrdem', ordem: config.pcOrdem || 0 }); pedidoTimer = setTimeout(pedirDados, 2000); }
    else if (config.aba === 'inicio') { pedirTempo(); pedirAgenda(); if (!arrastando && pecaInicio('rapidos')) enviar({ tipo: 'controles' }); pedidoTimer = setTimeout(pedirDados, 5000); }
    else if (config.aba === 'prateleira') { enviar({ tipo: 'copiados' }); conferirArquivos(); }
    else if (false) { // (Spotify pela API: guardado caso o site não toque)
      enviar({ tipo: 'spotify' }); if (spListas === null && sp && sp.conectado) enviar({ tipo: 'spotifyListas' });
      pedidoTimer = setTimeout(pedirDados, 2000);
    }
  }



  // ---------- notificações: sino na pílula, caixa do sino e aviso que desce
  var toastFila = [], avisosTodos = [], notificando = false, avisando = false, toastLista = [], toastSobre = false;
  function nivelApp(a) { return a && a.app ? (config.notifApps || {})[a.app] || 'normal' : 'normal'; }
  function visiveis() {
    var ocultas = config.ocultas || [], limpo = config.limpoAte || 0;
    return avisosTodos.filter(function (a) { return a.id > limpo && ocultas.indexOf(a.id) < 0 && nivelApp(a) !== 'bloq'; }).slice().reverse();
  }
  function naoLidas() { var vista = config.vistoAte || 0; return visiveis().filter(function (a) { return a.id > vista; }).length; }
  function desenharSino() {
    var n = naoLidas() + interacoesPendentes().length, b = $('#sino-num'), s = $('#sino');
    b.hidden = n === 0; b.textContent = n > 99 ? '99+' : n;
    s.classList.toggle('tem', n > 0);
    s.setAttribute('aria-label', n ? n + (n === 1 ? ' notificação nova' : ' notificações novas') : 'Notificações');
    desenharAvisosAtalhos();
    ajustarPilula();
  }
  // A mesma lista do sino, não um scraping novo das conversas. Respeita bloqueios,
  // remoção e limpeza geral. O identificador da fonte impede misturar os mensageiros.
  function fonteDoAviso(a) {
    if (!a) return null;
    var fonte = a.site || (String(a.aumid || '').indexOf('site:') === 0 ? String(a.aumid).slice(5) : a.whatsapp ? 'whatsapp' : null);
    return SUBS.whatsapp.some(function (x) { return x[0] === fonte; }) ? fonte : null;
  }
  function vistoConversa(fonte) {
    return Math.max(+config.vistoAte || 0, +(config.vistoConversas || {})[fonte] || 0);
  }
  function avisosNovosConversa(fonte) {
    var vista = vistoConversa(fonte);
    return visiveis().filter(function (a) { return fonteDoAviso(a) === fonte && a.id > vista; });
  }
  function desenharAvisosAtalhos() {
    ATALHOS_SUB.forEach(function (a) {
      if (a.aba !== 'whatsapp') return;
      var b = $('#pilula [data-peca="' + a.id + '"]') || $('#dock [data-peca="' + a.id + '"]');
      if (!b) return;
      var n = avisosNovosConversa(a.fonte).length, num = b.querySelector('.atalho-num');
      num.hidden = n === 0; num.textContent = n > 99 ? '99+' : n;
      b.classList.toggle('tem', n > 0);
      b.setAttribute('aria-label', 'Abrir ' + a.nome + (n ? ', ' + n + (n === 1 ? ' notificação nova' : ' notificações novas') : ''));
    });
  }
  function marcarConversaAtualVista() {
    if (config.aba !== 'whatsapp' || !abaLigada('whatsapp')) return;
    var fonte = config.fonteConversa || 'whatsapp';
    if (!subLigada(fonte)) return;
    var novas = avisosNovosConversa(fonte);
    if (!novas.length) return;
    var vistos = config.vistoConversas || (config.vistoConversas = {});
    vistos[fonte] = novas.reduce(function (m, a) { return Math.max(m, a.id); }, vistoConversa(fonte));
    salvar(); desenharSino();
  }
  // os apps que já mandaram notificação aparecem em Ajustes > Notificações (para escolher Normal / Só no sino / Bloquear)
  function anotarApps(l) {
    var lista = config.appsAvisos || (config.appsAvisos = []), mudou = false;
    l.forEach(function (a) { if (a && a.app && lista.indexOf(a.app) < 0) { lista.push(a.app); mudou = true; } });
    if (mudou) salvar();
  }
  function recebeuAvisos(l) {
    avisosTodos = l; anotarApps(l);
    toastFila = toastFila.filter(function (x) { return x.a.limpeza || l.some(function (a) { return a.id === x.a.id; }); }); // lida enquanto esperava: não desce mais
    desenharSino();
    if (notificando) desenharNotifs();
  }
  function quando(iso) {
    var d = new Date(iso), agora = new Date(), min = Math.round((agora - d) / 60000);
    if (isNaN(min)) return '';
    if (min < 1) return 'agora';
    if (min < 60) return min + ' min';
    if (d.toDateString() === agora.toDateString()) return dois(d.getHours()) + ':' + dois(d.getMinutes());
    var ontem = new Date(); ontem.setDate(agora.getDate() - 1);
    if (d.toDateString() === ontem.toDateString()) return 'ontem';
    return d.getDate() + '/' + (d.getMonth() + 1);
  }
  // 0.22.3: aviso de site (WhatsApp, Discord, Teams, Slack) não traz ícone de programa → o da marca, na cor dela
  function marcaDoAviso(a) {
    var f = !a.icone && fonteDoAviso(a); if (!f) return null;
    return { classe: ' marca marca-' + f, ic: SUBS.whatsapp.filter(function (x) { return x[0] === f; })[0][1] };
  }
  function icAviso(a) {
    var m = marcaDoAviso(a);
    if (a.img) return '<span class="n-ic" style="background-image:url(' + a.img + ')">' + (m ? '<i class="mini' + m.classe + '">' + svg(m.ic, 13, true) + '</i>' : a.icone ? '<i class="mini" style="background-image:url(' + a.icone + ')"></i>' : '') + '</span>';
    if (m) return '<span class="n-ic app' + m.classe + '">' + svg(m.ic, 26, true) + '</span>';
    if (a.icone) return '<span class="n-ic app" style="background-image:url(' + a.icone + ')"></span>';
    return '<span class="n-ic app" style="display:flex;align-items:center;justify-content:center">' + svg('sino', 20) + '</span>';
  }
  // avisos de programas sem cadastro no Windows chegam com um nome interno
  function nomeApp(a) { return /^NotifyIconGenerated/.test(a.app || '') ? 'Aviso do Windows' : /^nvapp$/i.test(a.app || '') ? 'NVIDIA App' : a.app || ''; }
  function txtAviso(a) {
    return '<span class="n-txt"><span class="linha1"><b>' + esc(a.titulo) + '</b><small>' + esc(nomeApp(a)) + ' · ' + quando(a.hora) + '</small></span>' +
      (a.texto ? '<span class="corpo">' + esc(a.texto) + '</span>' : '') + '</span>';
  }
  function abrirAviso(a) {
    if (!a) return;
    if (a.limpeza) { if (avisando) tirarToast(true); config.pcSub = 'limpeza'; salvar(); abrir('pc'); return; }
    tirarDoSino([a.id]); // como no Windows: abriu, sai da lista
    if (a.whatsapp || a.site) {
      if (notificando) fecharNotifs(true); if (avisando) tirarToast(true);
      var fonte = a.site || 'whatsapp'; config.fonteConversa = fonte; abrir('whatsapp');
      // abriu a conversa: as outras mensagens dela também saem do sino
      tirarDoSino(avisosTodos.filter(function (x) { return x.titulo === a.titulo && fonteDoAviso(x) === fonte; }).map(function (x) { return x.id; }));
      enviar({ tipo: 'abrirConversa', site: fonte, id: a.id, titulo: a.titulo || '' }); return;
    }
    enviar({ tipo: 'abrirAviso', aumid: a.aumid });
    if (notificando) fecharNotifs(); if (avisando) tirarToast();
  }

  // 0.22: o que não pode descer agora espera a vez (painel aberto, pedido da IA, outro aviso na tela) em vez de se perder
  function guardarToast(a) {
    if (toastFila.some(function (x) { return x.a.id === a.id; })) return;
    toastFila.push({ a: a, em: Date.now() }); if (toastFila.length > 6) toastFila.shift();
    var s = $('#sino'); s.classList.remove('balanca'); void s.offsetWidth; s.classList.add('balanca');
  }
  // aviso que desce (não rouba o foco de nada: só muda a forma da ilha)
  function mostrarToast(a) {
    if (a) { anotarApps([a]); if (config.semToast || nivelApp(a) !== 'normal') return; } // Só no sino / Bloquear / aviso desligado
    if (autoEscondida && a && !aberta && !buscando && !notificando && !bandejando && !calendariando && !ilha.classList.contains('escondida')) { mostrarAuto(); setTimeout(function () { mostrarToast(a); }, 60); return; }
    if (!a) return;
    // Na Barra completa o aviso desce embaixo do pedido da IA. Nos outros formatos o pedido tem prioridade:
    // o aviso fica no sino e pode aparecer depois que a pessoa recolher o pedido. Idade limitada.
    var barra = formato() === 'barra';
    if ((!barra && !$('#pede-fixa').hidden) || ilha.classList.contains('escondida')) { guardarToast(a); return; }
    if (notificando) return; // o sino está aberto: já aparece na lista
    if (aberta || buscando || bandejando || calendariando || ilha.classList.contains('barra-recolhendo')) { guardarToast(a); return; }
    if (toastLista.some(function (x) { return x.a.id === a.id; })) return;
    // Ilha e Integrada mostram um por vez: o próximo espera o da tela ficar pelo menos 2,8 s
    if (avisando && !barra && toastLista.length) {
      guardarToast(a); if (!toastSobre) contarToast(toastLista[0], Math.max(300, 2800 - (Date.now() - toastLista[0].em))); return;
    }
    var t = $('#toast');
    if (!avisando || !barra) { toastLista.forEach(function (x) { clearTimeout(x.timer); }); toastLista = []; t.innerHTML = ''; toastSobre = false; }
    // Barra completa: até 3 empilhados, o mais novo perto do sino. Ilha e Integrada: um por vez, como sempre.
    while (toastLista.length >= 3) { var velho = toastLista.pop(); clearTimeout(velho.timer); velho.el.remove(); }
    var el = document.createElement('div');
    el.className = 'toast-item'; el.dataset.toast = a.id;
    el.setAttribute('role', 'button'); el.setAttribute('aria-label', nomeApp(a) + ': ' + a.titulo + (a.texto ? '. ' + a.texto : ''));
    el.innerHTML = '<div class="toast-corpo">' + icAviso(a) + txtAviso(a) + '</div><button class="toast-x" data-toast-x aria-label="Fechar o aviso">' + svg('x', 14) + '</button>';
    t.insertBefore(el, t.firstChild);
    var item = { a: a, el: el, timer: null, em: Date.now() };
    toastLista.unshift(item);
    t.hidden = false;
    if (!avisando) {
      avisando = true;
      // Durante a animação o clique vale na pílula e no aviso (os dois juntos): nada some no meio
      var r = ilha.getBoundingClientRect();
      if (!barra) enviar({ tipo: 'forma', partes: [parteDe(area(Math.max(460, r.width), 76), 26)] });
      enviar({ tipo: 'topo' });
      ilha.classList.add('avisando');
      setTimeout(function () { if (avisando) medirEnviar(); }, 520);
    }
    if (barra) medirEnviar();
    if (!toastSobre) contarToast(item, barra ? 5000 : toastFila.length ? 2800 : 6000);
  }
  function contarToast(item, ms) { clearTimeout(item.timer); item.timer = setTimeout(function () { sairToast(item); }, ms); }
  // um aviso da pilha sai; o último fecha a caixa
  function sairToast(item) {
    clearTimeout(item.timer);
    if (toastLista.indexOf(item) < 0) return;
    if (toastLista.length === 1) { tirarToast(); return; }
    item.el.classList.add('saindo');
    setTimeout(function () {
      var i = toastLista.indexOf(item); if (i < 0) return;
      if (toastLista.length === 1) { tirarToast(); return; }
      toastLista.splice(i, 1); item.el.remove(); medirEnviar();
    }, 200);
  }
  // altura da pilha e, se houver um pedido da IA embaixo do sino, desce para baixo dele
  function ajustarPilhaToast() {
    var n = Math.max(1, document.querySelectorAll('#toast .toast-item').length), pf = $('#pede-fixa');
    var h = n * 76 + (n - 1) * 8 + 'px', d = pf && !pf.hidden ? pf.offsetHeight + 8 + 'px' : '0px';
    if (ilha.style.getPropertyValue('--caixa-h') !== h) ilha.style.setProperty('--caixa-h', h);
    if (ilha.style.getPropertyValue('--toast-desce') !== d) ilha.style.setProperty('--toast-desce', d);
  }
  function retomarToastGuardado() {
    toastFila = toastFila.filter(function (x) { return Date.now() - x.em < 60000; });
    if (!toastFila.length || avisando) return;
    if (aberta || buscando || notificando || bandejando || calendariando || !$('#pede-fixa').hidden || ilha.classList.contains('escondida') || ilha.classList.contains('barra-recolhendo')) return;
    var a = toastFila.shift().a;
    if (typeof ctrl !== 'undefined' && ctrl && ctrl.silencio === 1) { toastFila = []; return; }
    mostrarToast(a);
  }
  function tirarToast(rapido) {
    toastLista.forEach(function (x) { clearTimeout(x.timer); });
    if (!avisando) return;
    avisando = false; toastLista = []; toastSobre = false;
    ilha.classList.remove('avisando');
    if (rapido) { $('#toast').hidden = true; $('#toast').innerHTML = ''; return; }
    setTimeout(function () { if (!avisando) { $('#toast').hidden = true; $('#toast').innerHTML = ''; if (!aberta && !buscando && !notificando) medirEnviar(); retomarToastGuardado(); } }, 520);
  }
  $('#toast').addEventListener('click', function (e) {
    var el = e.target.closest('.toast-item'); if (!el) return;
    var item = toastLista.filter(function (x) { return x.el === el; })[0]; if (!item) return;
    if (e.target.closest('[data-toast-x]')) { tirarDoSino([item.a.id]); sairToast(item); return; } // como no Windows: o X tira de vez
    abrirAviso(item.a);
  });
  // mouse em cima: ninguém some; ao sair, contam de novo
  function soltarToasts(ms) { clearTimeout(toastParado); toastSobre = false; if (avisando) toastLista.forEach(function (x) { contarToast(x, ms); }); }
  // mouse esquecido parado bem onde o aviso desce não pode segurar o aviso (e os próximos) para sempre
  var toastParado = null;
  function segurarToasts() { toastSobre = true; toastLista.forEach(function (x) { clearTimeout(x.timer); }); clearTimeout(toastParado); toastParado = setTimeout(function () { soltarToasts(300); }, 10000); }
  $('#toast').addEventListener('mouseenter', segurarToasts);
  $('#toast').addEventListener('mousemove', function (e) { if (e.movementX || e.movementY) segurarToasts(); });
  $('#toast').addEventListener('mouseleave', function () { soltarToasts(2500); });
  function tirarDoSino(ids) {
    var o = config.ocultas || (config.ocultas = []);
    ids.forEach(function (id) { if (o.indexOf(id) < 0) o.push(id); });
    if (o.length > 300) o.splice(0, o.length - 300);
    notifsDesenhadas = ''; salvar(); desenharSino(); if (notificando) desenharNotifs();
  }

  // caixa do sino
  var notifsDesenhadas = '', gruposAbertos = {};
  function desenharNotifs() {
    var l = visiveis();
    var marca = l.map(function (a) { return a.id; }).join(',') + '|' + new Date().getMinutes() + '|' + Object.keys(gruposAbertos).filter(function (k) { return gruposAbertos[k]; }).join(',');
    if (marca === notifsDesenhadas && $('#notifs-normais').childElementCount) return; // nada mudou: não redesenha (não perde o clique)
    notifsDesenhadas = marca;
    $('#limpar-tudo').hidden = l.length === 0;
    var grupos = [], por = {};
    l.forEach(function (a) { var g = por[a.app]; if (!g) grupos.push(g = por[a.app] = { app: a.app, l: [] }); g.l.push(a); });
    $('#notifs-normais').innerHTML = grupos.length ? grupos.map(grupoHtml).join('')
      : (interacoesPendentes().length ? '' : '<div class="notifs-vazio">' + svg('sino', 28) + 'Nada por aqui.</div>');
    alturaNotifs();
  }
  // um cartão por app: a mais nova à mostra e o resto atrás de "+ N"
  function grupoHtml(g) {
    var a0 = g.l[0], m = marcaDoAviso(a0), nome = nomeApp(a0), ab = !!gruposAbertos[g.app], resto = g.l.length - 1;
    var oque = fonteDoAviso(a0) ? (resto === 1 ? ' mensagem' : ' mensagens') : (resto === 1 ? ' aviso' : ' avisos');
    return '<section class="ng" aria-label="' + esc(nome) + '"><div class="ng-topo"><span class="ng-ic' + (m ? m.classe : '') + '"' + (m ? '>' + svg(m.ic, 15, true) + '</span>' : a0.icone ? ' style="background-image:url(' + a0.icone + ')"></span>' : '>' + svg('sino', 14) + '</span>') +
      '<b>' + esc(nome) + '</b><button class="tirar" data-tirar-app="' + esc(g.app) + '" aria-label="Limpar ' + esc(nome) + '">' + svg('x', 13) + '</button></div>' +
      (ab ? g.l : [a0]).map(function (a) {
        return '<div class="notif ng-item" role="button" tabindex="0" data-aviso="' + a.id + '">' + (a.img ? '<span class="n-ic" style="background-image:url(' + a.img + ')"></span>' : '') +
          '<span class="n-txt"><span class="linha1"><b>' + esc(a.titulo) + '</b><small>' + quando(a.hora) + '</small></span>' + (a.texto ? '<span class="corpo">' + esc(a.texto) + '</span>' : '') + '</span>' +
          '<button class="tirar" data-tirar="' + a.id + '" aria-label="Tirar esta notificação">' + svg('x', 13) + '</button></div>';
      }).join('') +
      (resto ? '<button class="ng-mais" data-grupo="' + esc(g.app) + '" aria-expanded="' + ab + '">' + (ab ? 'Mostrar menos' : '+ ' + resto + oque) + '</button>' : '') + '</section>';
  }
  function alturaNotifs() {
    var h = Math.min(14 + 40 + 8 + $('#notifs-lista').scrollHeight + 12, Math.min(window.innerHeight - 24, 640));
    ilha.style.height = Math.max(h, 150) + 'px';
  }
  function abrirNotifs() {
    if (autoEscondida) mostrarAuto();
    prepararCaixa('notificando');
    notificando = true; $('#sino').setAttribute('aria-expanded', 'true');
    var hMax = Math.min(window.innerHeight - 24, 640);
    if (!caixaSolta()) enviar({ tipo: 'forma', partes: [parteDe(area(480, hMax), 28)] });
    $('#notifs').hidden = false; ilha.classList.remove('fechada'); ilha.classList.add('notificando'); notifsDesenhadas = ''; gruposAbertos = {};
    enviar({ tipo: 'painel', aberto: true });
    interacoesDesenharSino(); desenharNotifs(); astTirarFixa(); if (caixaBarraAberta()) medirEnviar();
    toastFila = [];
    // abriu a caixa = viu tudo
    var maior = avisosTodos.reduce(function (m, a) { return Math.max(m, a.id); }, 0);
    if (maior > (config.vistoAte || 0)) { config.vistoAte = maior; salvar(); desenharSino(); }
  }
  // Ao fechar uma caixa mais estreita que a pílula (sino, bandeja), a área visível acompanha a animação quadro a quadro
  // (antes ficava presa no tamanho da caixa e cortava a pílula por ~1 s)
  function seguirFechando() {
    var k = window.devicePixelRatio || 1, r0 = ilha.getBoundingClientRect(), fim = Date.now() + 560;
    (function passo() {
      if (!ilha.classList.contains('fechando') || aberta || buscando || notificando || bandejando || calendariando || ilha.classList.contains('barra-recolhendo')) return;
      var r = ilha.getBoundingClientRect(), x1 = Math.min(r0.left, r.left), y1 = Math.min(r0.top, r.top), x2 = Math.max(r0.right, r.right), y2 = Math.max(r0.bottom, r.bottom);
      enviar({ tipo: 'forma', partes: [{ x: Math.floor(x1 * k), y: Math.floor(y1 * k), w: Math.ceil((x2 - x1) * k), h: Math.ceil((y2 - y1) * k), r: 22 * k }] });
      if (Date.now() < fim) requestAnimationFrame(passo);
    })();
  }
  function fecharNotifs(rapido) {
    if (!notificando) return;
    notificando = false; $('#sino').setAttribute('aria-expanded', 'false'); soltarOlhos();
    ilha.classList.remove('notificando'); ilha.style.height = '';
    if (rapido) { $('#notifs').hidden = true; return; }
    ilha.classList.add('fechando'); ilha.classList.add('fechada');
    enviar({ tipo: 'painel', aberto: false }); seguirFechando();
    setTimeout(function () { if (!ilha.classList.contains('barra-recolhendo')) ilha.classList.remove('fechando'); if (!notificando) { $('#notifs').hidden = true; astAtualizarFixa(); if (!aberta && !buscando) medirEnviar(); } }, 520);
  }
  // 0.10: janelas soltas da ilha. O botão na pílula traz de volta (a primeira; com o menu escolhe)
  var flutuantes = [];
  function desenharFlut() { var b = $('#flut-btn'); b.hidden = !flutuantes.length; ajustarPilula(); }
  $('#flut-btn').addEventListener('click', function (e) { e.stopPropagation(); if (flutuantes.length) enviar({ tipo: 'voltarSite', site: flutuantes[flutuantes.length - 1] }); });
  $('#mp-letra').addEventListener('click', function (e) { e.stopPropagation(); enviar({ tipo: 'letraFlutuante' }); esconderPop(); });
  $('#sino').addEventListener('click', function (e) { e.stopPropagation(); if (notificando) fecharNotifs(); else abrirNotifs(); });
  $('#notifs-lista').addEventListener('click', function (e) {
    var t = e.target.closest('[data-tirar]');
    if (t) { tirarDoSino([+t.dataset.tirar]); return; }
    var ta = e.target.closest('[data-tirar-app]');
    if (ta) { tirarDoSino(visiveis().filter(function (a) { return a.app === ta.dataset.tirarApp; }).map(function (a) { return a.id; })); return; }
    var gr = e.target.closest('[data-grupo]');
    if (gr) { gruposAbertos[gr.dataset.grupo] = !gruposAbertos[gr.dataset.grupo]; desenharNotifs(); return; }
    var n = e.target.closest('[data-aviso]');
    if (n) abrirAviso(avisosTodos.filter(function (a) { return a.id === +n.dataset.aviso; })[0]);
  });
  $('#notifs-lista').addEventListener('keydown', function (e) { if (e.key === 'Enter' && e.target.dataset.aviso) e.target.click(); });
  $('#limpar-tudo').addEventListener('click', function () {
    config.limpoAte = avisosTodos.reduce(function (m, a) { return Math.max(m, a.id); }, 0); config.ocultas = [];
    notifsDesenhadas = ''; salvar(); desenharNotifs(); desenharSino();
  });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && notificando) fecharNotifs(); });
  // Clicar no cabeçalho da caixa também fecha (igual ao painel); e se a ilha perder o foco, fecha
  document.querySelector('#notifs .notifs-topo').addEventListener('click', function (e) { if (!e.target.closest('#limpar-tudo')) fecharNotifs(); });
  window.addEventListener('blur', function () { if (notificando) setTimeout(function () { if (notificando && !document.hasFocus()) fecharNotifs(); }, 150); });



  // ---------- mídia: barra de avanço (clicar ou arrastar) e controles na pílula fechada
  var arrastandoTempo = false, midiaRedesenhar = false, ultimaMidiaSeq = 0;
  function abrirMusicaPelaPilula() {
    // O Gerente identifica o WebView interno. Nome "Spotify" sozinho nunca identifica o site.
    var site = midia && midia.tem && midia.siteInterno;
    if ((site === 'spotify' || site === 'ytmusic') && abaLigada('musica') && subLigada(site)) {
      config.fonteMusica = site; abrir('musica');
    } else abrir('inicio');
  }
  function comandarMidia(c, pos) {
    if (!midia || !midia.tem) return;
    midiaSegurarAte = Date.now() + 10000;
    enviar({ tipo: 'midiaCmd', c: c, pos: pos === undefined ? posAgora(midia) : pos, site: midia.siteInterno || '', sessao: midia.sessao || '', titulo: midia.titulo || '', artista: midia.artista || '' });
    // Nenhum elemento inverte tocando localmente. Só a amostra global da fonte confirma.
  }
  function identidadeMidia(m) { return m && m.tem ? [m.sessao || '', m.siteInterno || '', m.titulo, m.artista].join('|') : ''; }
  // 0.24.1: a medição nova pode vir um pouco atrás do que já está na tela (tempo sem frações, demora da leitura).
  // Enquanto a mesma música só anda, o tempo não volta; se ficar atrás em 5 medições seguidas, acerta.
  function acertarTempo(antes, novo) {
    if (!antes || !antes.tem || !novo.tem || !antes.tocando || !novo.tocando || antes.titulo !== novo.titulo || antes.artista !== novo.artista) return;
    var atraso = antes.pos + (novo.recebido - antes.recebido) / 1000 - novo.pos;
    if (atraso <= 0 || atraso > 1.5) return;
    var l = (antes.atrasos || []).concat(atraso), menor = Math.min.apply(null, l);
    if (l.length >= 5) { novo.pos += atraso - menor; return; }
    novo.pos += atraso; novo.atrasos = l;
  }
  function receberMidia(m) {
    if (!m || (m.sequencia && m.sequencia <= ultimaMidiaSeq)) return;
    if (m.sequencia) ultimaMidiaSeq = m.sequencia;
    var campos = ['tem', 'titulo', 'artista', 'fonte', 'siteInterno', 'sessao', 'tocando', 'capa', 'icone', 'dur'];
    var mudou = !midia || campos.some(function (k) { return midia[k] !== m[k]; });
    // Mesmo instante de referência (e a mesma amostra) nos monitores.
    m.recebido = +m.amostra || Date.now(); acertarTempo(midia, m); midia = m;
    if (mudou) {
      desenharPilulaMidia();
      if (popAberto) {
        if (!m.tem) esconderPop();
        else { $('#mp-tit').textContent = m.titulo; $('#mp-art').textContent = m.artista || m.fonte || ''; $('#mp-dur').textContent = m.dur ? mmss(m.dur) : ''; }
      }
      if (arrastandoTempo) midiaRedesenhar = true;
    }
    if (arrastandoTempo) return;
    if (arrastando) { midiaRedesenhar = midiaRedesenhar || mudou; return; }
    if (aberta && config.aba === 'inicio' && (mudou || midiaRedesenhar)) desenharConteudo();
    midiaRedesenhar = false; tiqueTempo();
  }
  function posDaBarra(barra, x) { var r = barra.getBoundingClientRect(); return Math.max(0, Math.min(1, (x - r.left) / Math.max(1, r.width))); }
  document.addEventListener('pointerdown', function (e) {
    var barra = e.target.closest('[data-ajustar="midia"]');
    if (e.button !== 0 || arrastandoTempo || !barra || !midia || !midia.tem || !midia.dur) return;
    e.preventDefault(); arrastandoTempo = true;
    var identidade = identidadeMidia(midia), duracao = midia.dur, ponteiro = e.pointerId;
    var mover = function (ev) {
      if (ev.pointerId !== ponteiro) return;
      var f = posDaBarra(barra, ev.clientX), i = barra.querySelector('i');
      if (i) { i.style.transition = 'none'; i.style.width = (f * 100) + '%'; }
      var t = document.querySelector('[data-tempo-atual="' + (barra.dataset.qual || 'midia') + '"]'); if (t) t.textContent = mmss(f * duracao);
    };
    var soltar = function (ev) {
      if (ev.pointerId !== ponteiro) return;
      document.removeEventListener('pointermove', mover); document.removeEventListener('pointerup', soltar); document.removeEventListener('pointercancel', soltar);
      arrastandoTempo = false;
      var i = barra.querySelector('i'); if (i) i.style.transition = '';
      if (ev.type !== 'pointercancel' && identidade === identidadeMidia(midia)) comandarMidia('posicao', posDaBarra(barra, ev.clientX) * duracao);
      if (midiaRedesenhar && aberta && config.aba === 'inicio') desenharConteudo();
      midiaRedesenhar = false; tiqueTempo();
      if (popAberto && (!midia || !midia.tem || !dentroDaMidia(document.elementFromPoint(ev.clientX, ev.clientY)))) esconderPop();
    };
    mover(e);
    document.addEventListener('pointermove', mover); document.addEventListener('pointerup', soltar); document.addEventListener('pointercancel', soltar);
  });
  // Ao trocar de música o player para por um instante ("nada tocando"): o grupo espera 8 s antes de sumir
  var midiaSomeTimer = null, midiaSegurarAte = 0;
  // ---------- 0.16: cor principal da capa (média dos pontos mais vivos) para o degradê da ilha e da janelinha
  var corCapaChave = '', corCapa = null, corCapa2 = null;
  function calcularCorCapa(src) {
    var chave = src || '';
    if (chave === corCapaChave) return; corCapaChave = chave;
    corCapa = corCapa2 = null; aplicarCorCapa();
    if (!src) return;
    var img = new Image();
    img.onload = function () {
      if (corCapaChave !== chave) return;
      try {
        var cv = document.createElement('canvas'); cv.width = cv.height = 24; var x = cv.getContext('2d'); x.drawImage(img, 0, 0, 24, 24);
        var d = x.getImageData(0, 0, 24, 24).data, r = 0, g = 0, b = 0, n = 0, r2 = 0, g2 = 0, b2 = 0, n2 = 0;
        for (var i = 0; i < d.length; i += 4) {
          var R = d[i], G = d[i + 1], B = d[i + 2], mx = Math.max(R, G, B), mn = Math.min(R, G, B);
          r2 += R; g2 += G; b2 += B; n2++;
          if (mx - mn < 40 || mx < 60) continue; // cinza/escuro não conta
          r += R; g += G; b += B; n++;
        }
        // 0.19.1: cor principal = a família de cor que mais aparece (sem misturar roxo com verde); a segunda, se for bem diferente
        var duas = n > 20 ? coresPrincipais(d) : [];
        corCapa = duas[0] || (n2 ? [r2 / n2 | 0, g2 / n2 | 0, b2 / n2 | 0] : null); corCapa2 = duas[1] || null;
      } catch (e) { corCapa = null; }
      if (corCapaChave === chave) aplicarCorCapa();
    };
    img.onerror = function () { if (corCapaChave === chave) { corCapa = null; aplicarCorCapa(); } };
    img.src = src;
  }
  function tomRgb(r, g, b) { var x = Math.max(r, g, b), n = Math.min(r, g, b), d = x - n; if (!d) return 0; return ((x === r ? (g - b) / d : x === g ? 2 + (b - r) / d : 4 + (r - g) / d) * 60 + 360) % 360; }
  function coresPrincipais(d) {
    var f = []; for (var k = 0; k < 24; k++) f.push([0, 0, 0, 0]);
    for (var i = 0; i < d.length; i += 4) {
      var R = d[i], G = d[i + 1], B = d[i + 2], mx = Math.max(R, G, B), v = mx - Math.min(R, G, B); if (v < 30 || mx < 40) continue;
      var x = f[Math.floor(tomRgb(R, G, B) / 15) % 24]; x[0] += R * v; x[1] += G * v; x[2] += B * v; x[3] += v; // cor viva pesa mais que cor lavada
    }
    function peso(c) { return f[(c + 23) % 24][3] + f[c][3] + f[(c + 1) % 24][3]; }
    function melhor(longe) { var m = -1; for (var c = 0; c < 24; c++) { var dt = longe < 0 ? 12 : Math.abs(c - longe); dt = Math.min(dt, 24 - dt); if (longe >= 0 && dt < 5) continue; if (m < 0 || peso(c) > peso(m)) m = c; } return m; }
    function media(c) { var t = [0, 0, 0], q = peso(c); [c + 23, c, c + 1].forEach(function (z) { for (var w = 0; w < 3; w++) t[w] += f[z % 24][w]; }); return t.map(function (z) { return z / q | 0; }); }
    var a = melhor(-1); if (!peso(a)) return [];
    var b = melhor(a); return peso(b) > peso(a) * .12 ? [media(a), media(b)] : [media(a)];
  }
  function aplicarCorCapa() {
    pintarVisualMusica();
    var c = corCapa && avivar(corCapa); // a mesma cor do painel, não a média lavada
    ilha.classList.toggle('tem-cor-capa', !!c && !!(midia && midia.tem));
    if (c) {
      ilha.style.setProperty('--mus-cor', c.join(','));
      ilha.style.setProperty('--eq-capa', 'rgb(' + c.map(function (v) { return Math.min(255, v + 40); }).join(',') + ')');
      $('#midia-pop').style.setProperty('--mus-cor', c.join(','));
    }
    $('#midia-pop').classList.toggle('com-grad', !!c && gradMusica() !== 'nao');
    posicaoGradMidia();
  }
  // o degradê "da capa para o lado" sai de onde a música está na pílula
  function posicaoGradMidia() {
    var g = $('#pilula-midia'); if (!g || g.hidden || naDock(g)) return;
    var w = parseFloat(ilha.style.getPropertyValue('--larg-pilula')) || ilha.getBoundingClientRect().width || 1;
    var cx = g.offsetLeft + 14;
    ilha.style.setProperty('--mus-x', Math.max(5, Math.min(95, cx / w * 100)) + '%');
  }
  function desenharPilulaMidia() {
    var g = $('#pilula-midia'), tem = !!(midia && midia.tem);
    if (!tem) {
      if (g.hidden) return;
      g.classList.add('pm-pausada'); g.querySelectorAll('[data-pm]').forEach(function (b) { b.disabled = true; });
      $('#pm-tocar').innerHTML = svg('tocar', 15, true); $('#pm-tocar').setAttribute('aria-label', 'Nada tocando');
      if (!midiaSomeTimer) midiaSomeTimer = setTimeout(function () { midiaSomeTimer = null; if (!(midia && midia.tem)) { g.hidden = true; ilha.classList.remove('tem-cor-capa'); ajustarPilula(); pintarVisualMusica(); } }, Math.max(8000, midiaSegurarAte - Date.now()));
      return;
    }
    clearTimeout(midiaSomeTimer); midiaSomeTimer = null;
    g.hidden = false; g.querySelectorAll('[data-pm]').forEach(function (b) { b.disabled = false; }); aplicarCorCapa();
    if (tem) {
      var capa = g.querySelector('.pm-capa');
      capa.style.backgroundImage = midia.capa ? 'url(' + midia.capa + ')' : (midia.icone ? 'url(' + midia.icone + ')' : 'none');
      calcularCorCapa(midia.capa || '');
      capa.setAttribute('aria-label', 'Abrir: ' + midia.titulo + (midia.artista ? ' · ' + midia.artista : ''));
      $('#pm-tocar').innerHTML = svg(midia.tocando ? 'pausar' : 'tocar', 15, true);
      g.classList.toggle('pm-pausada', !midia.tocando); // pausada: as barrinhas viram bolinhas paradas
      $('#pm-tocar').setAttribute('aria-label', midia.tocando ? 'Pausar' : 'Tocar');
    }
    ajustarPilula();
  }
  $('#desktop-btn').addEventListener('click', function (e) { e.stopPropagation(); if (aberta || buscando || notificando || bandejando || calendariando) fechar(); enviar({ tipo: 'mostrarDesktop' }); });
  $('#pilula-midia').addEventListener('click', function (e) {
    var b = e.target.closest('[data-pm]'); if (!b) return;
    e.stopPropagation();
    comandarMidia(b.dataset.pm);
  });
  // Janelinha da mídia aberta: a barra anda sozinha (como no Início)
  setInterval(function () { if (popAberto && !arrastandoTempo) tiqueTempo(); }, 500);
  // Gerente.cs faz uma única amostra a cada 2 s, para todas as telas abertas ou fechadas.


  // Mouse parado nos controles de mídia (mesmo tempo da dica dos apps): aparece o título e a barra de tempo
  var popTimer = null, popFora = null, popAberto = false;
  function mostrarPop() {
    popTimer = null;
    if (!midia || !midia.tem || !fechadaParada() || voo) return;
    if (!$('#menu-ctx').hidden || miniAberta || bandejando || notificando || !$('#pede-fixa').hidden) return; // uma janelinha por vez
    var g = $('#pilula-midia').getBoundingClientRect(), p = $('#midia-pop'), i0 = ilha.getBoundingClientRect();
    $('#mp-tit').textContent = midia.titulo; $('#mp-art').textContent = midia.artista || midia.fonte || '';
    $('#mp-dur').textContent = midia.dur ? mmss(midia.dur) : '';
    p.hidden = false; popAberto = true;
    p.style.left = (g.left + g.width / 2) + 'px'; p.style.top = (naDock($('#pilula-midia')) ? dockArea().y - p.getBoundingClientRect().height - 8 : paraCima() ? i0.top - p.getBoundingClientRect().height - 8 : i0.bottom + 8) + 'px';
    $('#dica').hidden = true;
    tiqueTempo();
    var k = window.devicePixelRatio || 1, i = ilha.getBoundingClientRect(), d = p.getBoundingClientRect();
    var raio = parseFloat(getComputedStyle(ilha).borderTopLeftRadius) || 0;
    // duas áreas separadas (a pílula e a janelinha); o vão entre elas fica de fora para não deformar a ilha —
    // o mouse atravessa o vão a tempo (a janelinha espera 350 ms antes de sumir)
    enviar({ tipo: 'forma', partes: [
      { x: Math.floor(i.left * k), y: Math.floor(i.top * k), w: Math.ceil(i.width * k), h: Math.ceil(i.height * k), r: raio * k },
      { x: Math.floor(d.left * k), y: Math.floor(d.top * k), w: Math.ceil(d.width * k), h: Math.ceil(d.height * k), r: 18 * k }] });
  }
  function esconderPop() {
    clearTimeout(popTimer); popTimer = null; clearTimeout(popFora);
    if (!popAberto || arrastandoTempo) return;
    popAberto = false; $('#midia-pop').hidden = true;
    if (fechadaParada()) medirEnviar();
  }
  function dentroDaMidia(el) { return el && el.closest && (el.closest('#pilula-midia') || el.closest('#midia-pop')); }
  document.addEventListener('mouseover', function (e) {
    if (dentroDaMidia(e.target)) {
      clearTimeout(popFora);
      if (!popAberto && !popTimer) popTimer = setTimeout(mostrarPop, 450);
    } else if (popAberto || popTimer) {
      clearTimeout(popTimer); popTimer = null;
      clearTimeout(popFora); popFora = setTimeout(esconderPop, 350);
    }
  });
  document.addEventListener('mouseleave', function () { clearTimeout(popTimer); popTimer = null; clearTimeout(popFora); popFora = setTimeout(esconderPop, 350); });


  // ---------- Ajustes: aplicar as escolhas
  function trocarChave(tipo, id) {
    if (tipo === 'aba') {
      var l = config.abasOff || (config.abasOff = []), i = l.indexOf(id);
      if (i >= 0) l.splice(i, 1); else l.push(id);
      if (SUBS[id] && i < 0) SUBS[id].forEach(function (x) { enviar({ tipo: 'siteDesligar', nome: x[0] }); });
    } else if (tipo === 'sub') {
      var s2 = config.subOff || (config.subOff = []), j = s2.indexOf(id);
      if (j >= 0) s2.splice(j, 1); else { s2.push(id); enviar({ tipo: 'siteDesligar', nome: id }); }
    } else if (tipo === 'ajudante') { lzPedir('ajudante', { on: !lz.aj.tem }); return;
    } else if (tipo === 'teclaWin') {
      config.teclaWin = config.teclaWin === false; enviar({ tipo: 'teclaWin', ligada: config.teclaWin });
    } else if (tipo === 'troca') {
      trocaCfg()[id] = !trocaOn(id);
    } else if (tipo === 'mesaIcones') {
      config.mesa = config.mesa || {}; config.mesa.semIcones = config.mesa.semIcones !== true;
    } else if (tipo === 'tradAuto') { config.tradAuto = config.tradAuto !== true;
    } else if (tipo === 'altTab') {
      config.altTab = config.altTab === false; enviar({ tipo: 'altTab', ligada: config.altTab });
    } else if (tipo === 'comWindows') {
      info.comWindows = !info.comWindows; enviar({ tipo: 'comWindows', ligado: info.comWindows });
    } else if (tipo === 'faixaOn') {
      config.faixaOn = config.faixaOn !== true;
    } else if (tipo === 'dock') {
      dockCfg().on = !dockCfg().on; mostrandoCompleta = false; completaNoClique();
    } else if (tipo === 'notch') {
      config.formato = notch() ? 'ilha' : 'notch'; mostrandoCompleta = false; completaNoClique();
    } else if (tipo === 'dockPeca') {
      dockCfg().pecas.forEach(function (x) { if (x.id === id) x.on = !x.on; });
    } else if (tipo === 'peca') {
      var pc = modeloValendo().pecas[+id]; if (pc) pc.on = !pc.on;
    } else if (tipo === 'mouseCompleta') {
      config.mouseCompleta = config.mouseCompleta === false;
    } else if (tipo === 'notchMouse' || tipo === 'notchClique') {
      config[tipo] = config[tipo] === false; mostrandoCompleta = false; completaNoClique();
    } else if (tipo === 'cliqueCompleta') {
      config.cliqueCompleta = config.cliqueCompleta === false;
    } else if (tipo === 'inicio') {
      var io = config.inicioOff || (config.inicioOff = []), ii = io.indexOf(id);
      if (id === 'rapidos' && config.agendaInicio && visual() !== 'ilha') { config.agendaInicio = false; if (ii >= 0) io.splice(ii, 1); }
      else if (ii >= 0) io.splice(ii, 1); else io.push(id);
    } else if (tipo === 'agendaInicio') {
      config.agendaInicio = !config.agendaInicio;
    } else if (tipo === 'toast') {
      config.semToast = !config.semToast;
    } else if (tipo === 'barraHd') {
      config.barraHd = !barraHdJunto(); aplicarModo(); ajustarPilula();
    } else if (tipo === 'barraPesquisar') {
      config.barraPesquisar = !barraPesquisar(); aplicarModo(); ajustarPilula();
    }
    aplicarModo(); // o programa só avisa as outras telas: esta aqui aplica sozinha
    var sc = document.querySelector('.secao'), topo = sc ? sc.scrollTop : 0;
    salvar(); desenharAbas(); desenharConteudo();
    var sc2 = document.querySelector('.secao'); if (sc2) sc2.scrollTop = topo; // não volta para o começo da lista
  }

  // Modo da ilha (reservar o topo / por cima / esconder sozinha), fundo e tamanho
  var autoEscondida = false, autoTimer = null, coberta = true, ultimoPonteiro = null;
  // Mouse encostado no topo, na altura da ilha: conta como "em cima da ilha" (senão ela some e volta sem parar)
  function mouseNoTopo() {
    var p = ultimoPonteiro; if (!p) return false;
    var r = ilha.getBoundingClientRect(), larg = Math.max(r.width + 160, 480), meio = window.innerWidth / 2;
    return (paraCima() ? p.y > window.innerHeight - 70 : p.y < 70) && Math.abs(p.x - meio) < larg / 2;
  }
  function modoEsconder() { return modoIlha() === 'esconder' && !lugarAtual().solta; } // solta não se esconde (não tem borda)
  var modoAplicado = '', barraWinAplicada = null;
  // 0.28.1: papel de parede borrado na faixa reservada, só com app maximizado (o programa confere e desenha)
  var faixaMandada = -1, faixaSem = false;
  function faixaForca() { var v = config.faixaBlur; return typeof v === 'number' ? Math.max(1, Math.min(100, v)) : 60; }
  function mandarFaixa() { var v = config.faixaOn === true ? faixaForca() : 0; if (!configCarregada || v === faixaMandada) return; faixaMandada = v; enviar({ tipo: 'faixa', v: v }); }
  function faixaHtml() {
    if (faixaSem) return '<span class="fraco aj-ajuda">O desfoque do fundo não funciona neste PC.</span>';
    return linhaChave('<span><b>Borrar o fundo com app maximizado</b><span class="fraco">O papel de parede em volta fica desfocado. Vale para a ilha e a dock.</span></span>', 'faixaOn', '', config.faixaOn === true) +
      (config.faixaOn === true ? '<div class="aj-medida" style="margin-bottom:8px"><span>Intensidade</span>' + deslizanteHtml('faixa', faixaForca(), false, false, 'Intensidade do desfoque') + '<span class="num-peq" data-num="faixa">' + faixaForca() + '</span></div>' : '');
  }
  function aplicarModo() {
    mandarFaixa();
    aplicarDock(); aplicarPecas(); ajustarPilulaSoSeMudou();
    var mb = config.barraWin === 'manter'; if (configCarregada && mb !== barraWinAplicada) { barraWinAplicada = mb; enviar({ tipo: 'barraWin', manter: mb }); }
    aplicarLugar();
    var lg = lugarAtual(), alt = modeloValendo().alt;
    var k = window.devicePixelRatio || 1, dk = dockLigada() && dockCfg().modo === 'reservar' ? Math.round((dockCfg().alt + 2 * dockVao()) * k) : 0, assinatura = [modoIlha(), alt, lg.casa, lg.solta, formato(), folgaBorda(), dk].join('|');
    if (assinatura === modoAplicado) return; // nada mudou (a config chega a cada salvamento)
    modoAplicado = assinatura;
    // solta no meio da tela não guarda espaço; em casa, guarda em cima ou embaixo
    enviar({ tipo: 'reserva', px: modoIlha() === 'reservar' && !lg.solta ? Math.round((alt + 2 * folgaBorda()) * k) : 0, borda: lg.casa === 'baixo' && !lg.solta ? 'baixo' : 'topo', dock: dk });
    ajustarPilula();
    if (modoEsconder()) agendarAutoEsconder(1500); else mostrarAuto();
  }
  // Esconder sozinha: a ilha sobe e fica só uma faixa fina no topo; encostar o mouse nela traz a ilha de volta
  function agendarAutoEsconder(ms) {
    clearTimeout(autoTimer);
    if (!modoEsconder()) return;
    autoTimer = setTimeout(function () {
      if (!coberta) return; // nenhum app chegando no topo: a ilha fica à mostra
      if (mouseNoTopo()) { agendarAutoEsconder(500); return; }
      if (!modoEsconder() || !fechadaParada() || popAberto || !$('#pede-fixa').hidden || !$('#dica').hidden || ilha.classList.contains('escondida')) { if (modoEsconder() && !ilha.classList.contains('escondida')) agendarAutoEsconder(1000); return; }
      autoEscondida = true;
      ilha.classList.add('auto-escondida');
      var k = window.devicePixelRatio || 1, r = ilha.getBoundingClientRect(), larg = Math.max(r.width + 160, 480), x = (window.innerWidth - larg) / 2;
      var faixaY = paraCima() ? Math.floor((window.innerHeight - 3) * k) : 0; // a faixa fica na borda onde ela mora
      setTimeout(function () {
        if (!autoEscondida) return;
        enviar({ tipo: 'forma', partes: [{ x: Math.floor(x * k), y: faixaY, w: Math.ceil(larg * k), h: Math.ceil(3 * k), r: 0 }] });
      }, 320);
    }, ms);
  }
  function mostrarAuto() {
    clearTimeout(autoTimer);
    if (!autoEscondida) return;
    autoEscondida = false; enviar({ tipo: 'topo' });
    // primeiro a área de clique já no lugar final, depois a ilha desliza para baixo
    var k = window.devicePixelRatio || 1, r = ilha.getBoundingClientRect(), raio = parseFloat(getComputedStyle(ilha).borderTopLeftRadius) || 0;
    enviar({ tipo: 'forma', partes: [{ x: Math.floor(r.left * k), y: Math.floor((r.top + (paraCima() ? -70 : 70)) * k), w: Math.ceil(r.width * k), h: Math.ceil(r.height * k), r: raio * k }] });
    requestAnimationFrame(function () { ilha.classList.remove('auto-escondida'); });
    setTimeout(function () { if (!autoEscondida && fechadaParada()) medirEnviar(); }, 420);
  }
  // o programa diz onde o mouse está: encostou na borda, aparece, mesmo que a página não receba o movimento
  function autoPonteiro(p) {
    if (!autoEscondida || !p) return;
    if ((paraCima() ? p.y >= window.innerHeight - 4 : p.y < 4) && Math.abs(p.x - window.innerWidth / 2) < Math.max(ilha.offsetWidth + 160, 480) / 2) mostrarAuto();
  }
  var mouseNaIlha = false;
  document.addEventListener('mouseover', function () { mouseNaIlha = true; });
  // vigia do "esconder sozinha": fechou tudo e o mouse saiu → esconde de novo
  setInterval(function () { if (modoEsconder() && coberta && !autoEscondida && !mouseNaIlha && !mouseNoTopo() && fechadaParada()) agendarAutoEsconder(300); }, 1500);
  document.addEventListener('mousemove', function (e) {
    mouseNaIlha = true;
    if (autoEscondida && (paraCima() ? e.clientY > window.innerHeight - 12 : e.clientY < 12)) mostrarAuto();
    else if (modoEsconder() && !autoEscondida) clearTimeout(autoTimer);
  });
  document.addEventListener('mouseleave', function () { mouseNaIlha = false; if (modoEsconder()) agendarAutoEsconder(700); });

  conteudo.addEventListener('input', function (e) {
    if (e.target.id === 'campo-lembrete') { var c4 = lembreteCfg(); c4.texto = e.target.value; config.lembrete = c4; salvarDepois(); return; }
    if (e.target.id !== 'busca-fixado') return;
    buscaFixado = e.target.value;
    var pos = e.target.selectionStart; desenharConteudo();
    var bf = document.getElementById('busca-fixado'); if (bf) { bf.focus(); bf.setSelectionRange(pos, pos); }
  });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && escolhendoFixado) { escolhendoFixado = false; if (aberta) desenharConteudo(); e.stopPropagation(); } }, true);


  // ---------- Várias janelas do mesmo app: miniaturas ao vivo (o Windows desenha cada janela no quadro)
  var miniAberta = null, miniFora = null, seguraCompleta = false; // seguraCompleta: o ícone clicado não pode sumir ao fechar o painel
  function mostrarMiniaturas(b, ids) {
    esconderPop(); fecharMenu();
    fecharMiniaturas(true); fecharMenu(); $('#dica').hidden = true;
    miniAberta = b;
    var p = $('#mini-pop'), js = ids.map(function (id) { return janelasAbertas.filter(function (j) { return j.id === id; })[0]; }).filter(Boolean);
    p.innerHTML = js.map(function (j) {
      return '<div class="mini' + (j.frente ? ' frente' : '') + '" data-mini="' + esc(j.id) + '" role="button" tabindex="0" aria-label="' + esc(j.titulo) + '">' +
        '<div class="mini-topo"><span class="mini-ic"' + (j.icone ? ' style="background-image:url(' + j.icone + ')"' : '') + '></span><span class="mini-tit">' + esc(j.titulo) + '</span>' +
        '<button class="mini-x" data-mini-fechar="' + esc(j.id) + '" aria-label="Fechar esta janela">' + svg('x', 11) + '</button></div><div class="mini-quadro" data-quadro="' + esc(j.id) + '"></div></div>';
    }).join('');
    p.hidden = false;
    var r = b.getBoundingClientRect(), d = p.getBoundingClientRect(), i = ilha.getBoundingClientRect();
    var noDock = naDock(b), naPilula = noDock || !!b.closest('#pilula'), lim = aberta ? painel.getBoundingClientRect() : null, e0 = 8, e1 = window.innerWidth - 8;
    if (lim && !noDock && lim.width > d.width + 16) { e0 = lim.left + 8; e1 = lim.right - 8; }
    var x = Math.min(Math.max(r.left + r.width / 2 - d.width / 2, e0), e1 - d.width);
    var y = noDock ? dockArea().y - d.height - 8 : aberta && !naPilula ? r.top - d.height - 12 : paraCima() ? i.top - d.height - 8 : i.bottom + 8; // aberta: acima da fileira; fechada: do lado de fora da pílula
    p.style.left = x + 'px'; p.style.top = y + 'px';
    var k = window.devicePixelRatio || 1; d = p.getBoundingClientRect();
    if (!aberta) {
      var raio = parseFloat(getComputedStyle(ilha).borderTopLeftRadius) || 0;
      enviar({ tipo: 'forma', partes: [
        { x: Math.floor(i.left * k), y: Math.floor(i.top * k), w: Math.ceil(i.width * k), h: Math.ceil(i.height * k), r: raio * k },
        { x: Math.floor(d.left * k), y: Math.floor(d.top * k), w: Math.ceil(d.width * k), h: Math.ceil(d.height * k), r: 16 * k }] });
    } else medirEnviar();
    setTimeout(function () {
      if (miniAberta !== b) return;
      var itens = Array.prototype.map.call(p.querySelectorAll('[data-quadro]'), function (q) {
        var rq = q.getBoundingClientRect();
        return { id: q.dataset.quadro, x: Math.round(rq.left * k), y: Math.round(rq.top * k), w: Math.round(rq.width * k), h: Math.round(rq.height * k) };
      });
      enviar({ tipo: 'miniaturas', itens: itens });
    }, 30);
  }
  function fecharMiniaturas(rapido) {
    clearTimeout(miniFora);
    if (!miniAberta) return;
    miniAberta = null; $('#mini-pop').hidden = true;
    enviar({ tipo: 'miniaturas', itens: [] });
    if (!rapido && fechadaParada()) {
      if (mostrandoCompleta && (!mouseExpande() || !ilha.classList.contains('sob-mouse'))) trocarVisivel(false);
      medirEnviar();
    } else if (!rapido && aberta) medirEnviar();
  }
  $('#mini-pop').addEventListener('click', function (e) {
    var x = e.target.closest('[data-mini-fechar]');
    if (x) { e.stopPropagation(); enviar({ tipo: 'janela', acao: 'fechar', id: x.dataset.miniFechar }); fecharMiniaturas(); return; }
    var m = e.target.closest('[data-mini]');
    if (m) { enviar({ tipo: 'janela', acao: 'alternar', id: m.dataset.mini }); fecharMiniaturas(); if (aberta) fechar(); }
  });
  $('#mini-pop').addEventListener('auxclick', function (e) { var m = e.target.closest('[data-mini]'); if (m && e.button === 1) { enviar({ tipo: 'janela', acao: 'fechar', id: m.dataset.mini }); fecharMiniaturas(); } });
  document.addEventListener('mousedown', function (e) { if (miniAberta && !e.target.closest('#mini-pop') && !e.target.closest('[data-item]')) fecharMiniaturas(); }, true);
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && miniAberta) { fecharMiniaturas(); e.stopImmediatePropagation(); } }, true);
  document.addEventListener('mouseleave', function () { if (miniAberta && !aberta) { clearTimeout(miniFora); miniFora = setTimeout(fecharMiniaturas, 600); } });
  document.addEventListener('mouseover', function (e) { if (miniAberta && (e.target.closest('#mini-pop') || e.target.closest('[data-item]'))) clearTimeout(miniFora); });

  // ---------- 0.28: dock. Uma fileira solta embaixo com os apps, a bandeja, o volume, o sino, o relógio e a lixeira.
  // As peças da ilha que vão para ela são os mesmos elementos (mudam de lugar): nada aparece duas vezes.
  var DOCK_PECAS = [['busca', 'busca', 'Pesquisa'], ['apps', 'app', 'Apps fixados e abertos'], ['bandeja', 'bandeja', 'Apps em segundo plano'], ['volume', 'som', 'Volume'],
    ['sino', 'sino', 'Sino'], ['relogio', 'relogio', 'Hora e data'], ['lixeira', 'lixeira', 'Lixeira'], ['desktop', 'desktop2', 'Mostrar área de trabalho']]
    .concat(PECAS.filter(function (p) { return ['midia', 'jogo', 'solta'].indexOf(p[0]) >= 0 || atalhoSub(p[0]); }));
  var DOCK_LEVA = { hora: 0, data: 0, desktop: 0, apps: 1, bandeja: 1, sino: 1 }; // da ilha: 1 = o elemento muda para a dock; 0 = a dock tem o dela
  function dockBase() { return Math.max(0, dockVao() - falta()); }
  function dockVao() { var v = config.dock && config.dock.vao; return typeof v === 'number' ? Math.max(0, Math.min(16, v)) : 3; } // folga embaixo e entre a dock e os apps
  var dockForaTimer = null, dockVol = false, lixo = 0, dockCoberta = true; // dockCoberta: algum app chega na borda de baixo
  var dockEl = document.createElement('div'); dockEl.id = 'dock'; dockEl.className = 'dock'; dockEl.hidden = true; dockEl.setAttribute('role', 'toolbar'); dockEl.setAttribute('aria-label', 'Dock');
  dockEl.innerHTML = '<button class="dock-bt" id="dock-busca" data-dica="Pesquisar" aria-label="Pesquisar"><span class="olhos" aria-hidden="true"><i class="olho"></i><i class="olho"></i></span></button>' +
    '<button class="dock-bt" id="dock-volume" data-dica="Volume" aria-label="Volume" aria-expanded="false"></button>' +
    '<button class="dock-bt dock-hora" id="dock-hora" aria-label="Calendário"><b data-hora></b><span data-data-curta></span></button>' +
    '<button class="dock-bt" id="dock-lixeira" data-dica="Lixeira" aria-label="Lixeira"></button>' +
    '<button class="dock-bt" id="dock-desktop" data-dica="Mostrar área de trabalho" aria-label="Mostrar área de trabalho"><span class="ic-desk-tela">' + svg('desktop2', 19) + '</span><span class="ic-desk-anel"></span></button>' +
    '<div id="dock-vol" class="dock-vol" role="dialog" aria-label="Volume" hidden></div>';
  ilha.parentNode.insertBefore(dockEl, ilha.nextSibling);
  var DOCK_EL = { busca: '#dock-busca', apps: '#apps', bandeja: '#bandeja-btn', volume: '#dock-volume', sino: '#sino', relogio: '#dock-hora', lixeira: '#dock-lixeira', desktop: '#dock-desktop' };
  // música, jogo, janela solta e os atalhos das conversas moram na ilha; ligados na dock, mudam para ela
  var dockExtra = {};
  DOCK_PECAS.forEach(function (p) { if (DOCK_EL[p[0]]) return; var el = $('#pilula > [data-peca="' + p[0] + '"]'); if (el) dockExtra[p[0]] = el; });
  function dockEl1(id) { return dockExtra[id] || $(DOCK_EL[id]); }
  function dockLeva(id) { return dockLigada() && (DOCK_LEVA[id] !== undefined || (!!dockExtra[id] && dockTem(id))); }
  function dockCfg() {
    var d = config.dock && typeof config.dock === 'object' ? config.dock : (config.dock = { on: false });
    if (['reservar', 'porCima', 'esconder'].indexOf(d.modo) < 0) d.modo = 'reservar';
    if (typeof d.alt !== 'number') d.alt = 56;
    if (!Array.isArray(d.pecas)) d.pecas = DOCK_PECAS.map(function (p) { return { id: p[0], on: p[0] !== 'desktop' && !dockExtra[p[0]] }; });
    DOCK_PECAS.forEach(function (p) { if (!d.pecas.some(function (x) { return x.id === p[0]; })) d.pecas.push({ id: p[0], on: !dockExtra[p[0]] }); });
    d.pecas = d.pecas.filter(function (x) { return DOCK_PECAS.some(function (p) { return p[0] === x.id; }); });
    return d;
  }
  function dockLigada() { return configCarregada && !!(config.dock && config.dock.on); }
  function dockTem(id) { return dockLigada() && dockCfg().pecas.some(function (x) { return x.id === id && x.on; }); }
  function naDock(el) { return !!(el && el.closest && el.closest('#dock')); }
  // onde ela fica à vista (a conta não depende da animação de esconder)
  function dockArea() {
    var d = dockCfg(), w = dockEl.offsetWidth;
    return { x: (window.innerWidth - w) / 2, y: window.innerHeight - barraWin.baixo - dockBase() - d.alt, w: w, h: d.alt };
  }
  function dockEscondida() { return dockEl.classList.contains('fora') || dockEl.classList.contains('cheia'); }
  function dockPartes() {
    if (!dockLigada() || dockEl.hidden || dockEl.classList.contains('cheia')) return [];
    var a = dockArea(), k = window.devicePixelRatio || 1;
    if (dockEl.classList.contains('fora')) return [{ x: Math.floor(a.x * k), y: Math.floor((window.innerHeight - barraWin.baixo - 1) * k), w: Math.ceil(a.w * k), h: 1, r: 0 }];
    var l = [parteDe(a, a.h * .36)];
    if (dockVol) { var v = $('#dock-vol'); l.push(parteDe({ x: a.x + v.offsetLeft, y: a.y + v.offsetTop, w: v.offsetWidth, h: v.offsetHeight }, 20)); }
    return l;
  }
  function aplicarDock() {
    var on = dockLigada(), d = dockCfg(), pil = $('#pilula'), st = dockEl.style;
    document.body.classList.toggle('com-dock', on);
    if (!on) {
      if (dockEl.hidden) return;
      ['#apps', '#bandeja-btn', '#sino'].map($).concat(Object.keys(dockExtra).map(function (k) { return dockExtra[k]; })).forEach(function (x) { if (x.parentNode !== pil) pil.appendChild(x); }); // a ordem na ilha vem do CSS (--o)
      dockFecharVol(); dockEl.hidden = true; dockEl.classList.remove('fora'); $('#apps-lista').style.maxWidth = '';
      reenviarForma(); return;
    }
    var nova = dockEl.hidden; dockEl.hidden = false;
    dockEl.dataset.icdesk = config.iconeDesktop || 'tela';
    st.setProperty('--dock-alt', d.alt + 'px'); st.setProperty('--ico', (d.alt - 18) + 'px'); st.setProperty('--dock-base', (barraWin.baixo + dockBase()) + 'px');
    d.pecas.forEach(function (x, i) { var el = dockEl1(x.id); if (!el) return; if (dockExtra[x.id]) { if (!x.on) { if (el.parentNode === dockEl) pil.appendChild(el); return; } var at = atalhoSub(x.id); if (at) el.hidden = !atalhoDisponivel(at); } if (el.parentNode !== dockEl) dockEl.appendChild(el); el.style.setProperty('--o', i + 1); el.classList.toggle('peca-off', !x.on); });
    dockVolumeIcone(); dockLixeiraIcone();
    if (nova) { atualizarHora(); enviar({ tipo: 'controles' }); enviar({ tipo: 'lixeira' }); }
    dockEl.classList.toggle('fora', d.modo === 'esconder' && dockCoberta && !dockVol && !dockMouse(ultimoPonteiro));
    medirDock();
  }
  // os apps cabem no que sobra da tela; passou disso, a fileira rola
  var dockForma = '';
  function medirDock() {
    if (!dockLigada()) return;
    var l = $('#apps-lista'), passo = dockCfg().alt - 14, outras = 0;
    [].forEach.call(dockEl.children, function (x) { if (x.id !== 'apps' && x.id !== 'dock-vol' && x.offsetWidth) outras += x.offsetWidth + 4; });
    l.style.maxWidth = Math.max(2, Math.floor((window.innerWidth - 80 - outras) / passo)) * passo + 'px';
    var f = JSON.stringify(dockPartes()); if (f !== dockForma) { dockForma = f; reenviarForma(); }
  }
  new ResizeObserver(function () { medirDock(); if (caixaNaDock()) posicionarCaixaBarra(); }).observe(dockEl);
  window.addEventListener('resize', function () { medirDock(); });
  // esconder sozinha: volta quando o mouse encosta embaixo, some quando ele se afasta
  function dockMouse(p) { if (!p) return false; var a = dockArea(); return p.y > a.y - 24 && p.x > a.x - 40 && p.x < a.x + a.w + 40; }
  function dockPonteiro(p) {
    if (!dockLigada() || dockCfg().modo !== 'esconder' || dockEl.classList.contains('cheia')) return;
    if (!dockCoberta) { dockMostrar(); return; } // área de trabalho livre: ela fica à mostra, como a ilha
    var fora = dockEl.classList.contains('fora'), a = dockArea();
    if (fora) { if (p && p.y >= window.innerHeight - barraWin.baixo - 3 && p.x > a.x - 40 && p.x < a.x + a.w + 40) dockMostrar(); return; }
    if (dockMouse(p) || dockOcupada()) { clearTimeout(dockForaTimer); dockForaTimer = null; return; }
    if (!dockForaTimer) dockForaTimer = setTimeout(function () { dockForaTimer = null; if (dockCoberta && !dockMouse(ultimoPonteiro) && !dockOcupada() && dockLigada() && dockCfg().modo === 'esconder') { dockEl.classList.add('fora'); setTimeout(medirDock, 320); } }, 600);
  }
  function dockCobrir(b) { if (b === dockCoberta) return; dockCoberta = b; dockPonteiro(ultimoPonteiro); }
  function dockOcupada() { return dockVol || !!caixaNaDock() || (miniAberta && naDock(miniAberta)) || !$('#menu-ctx').hidden || !!arrasto; }
  function dockMostrar() { clearTimeout(dockForaTimer); dockForaTimer = null; if (dockEl.classList.contains('fora')) { dockEl.classList.remove('fora'); enviar({ tipo: 'topo' }); medirDock(); } }
  // pesquisa, sino e bandeja abrem em cima da dock quando o botão deles está nela
  function caixaNaDock() {
    if (!dockLigada()) return null;
    var k = buscando ? 'busca' : notificando ? 'sino' : bandejando ? 'bandeja' : calendariando ? 'relogio' : null;
    return k && dockTem(k) && !dockEl.classList.contains('cheia') ? k : null;
  }
  function dockCaixa(k) {
    var a = dockArea(), r = dockEl1(caixaNaDock()), w = Math.min(CAIXAS[k][2], window.innerWidth - 16), cx = k === 'buscando' ? window.innerWidth / 2 : a.x + r.offsetLeft + r.offsetWidth / 2;
    var h = Math.min(parseFloat(ilha.style.height) || parseFloat(ilha.style.getPropertyValue('--caixa-h')) || 300, a.y - 24);
    return { x: Math.round(Math.max(8, Math.min(window.innerWidth - w - 8, cx - w / 2))), base: a.y - 8, w: w, h: h };
  }
  function dockVolumeIcone() { var m = ctrl && ctrl.som && (ctrl.som.mudo || !ctrl.som.v); $('#dock-volume').innerHTML = svg(m ? 'mudo' : 'som', 19); }
  function dockLixeiraIcone() { var b = $('#dock-lixeira'); b.innerHTML = svg('lixeira', 19, lixo > 0); b.dataset.dica = lixo ? 'Lixeira: ' + lixo + (lixo === 1 ? ' item' : ' itens') : 'Lixeira vazia'; b.setAttribute('aria-label', b.dataset.dica); }
  function dockDesenharVol() {
    var s = (ctrl && ctrl.som) || { v: 0, mudo: false };
    $('#dock-vol').innerHTML = '<button class="cal-btn" data-dv="mudo" aria-label="' + (s.mudo ? 'Ligar o som' : 'Mudo') + '">' + svg(s.mudo ? 'mudo' : 'som', 17) + '</button>' + deslizanteHtml('volume', s.v, false, s.mudo, 'Volume') + '<span class="num-peq" data-num="volume">' + s.v + '</span>' +
      '<button class="cal-btn" data-dv="mais" aria-label="Volume por app e saída de som" data-dica="Volume por app e saída">' + svg('controles', 16) + '</button>';
    ligarDeslizantes($('#dock-vol'));
  }
  function dockAbrirVol() {
    if (buscando || notificando || bandejando || aberta) fechar();
    esconderDica(); if (miniAberta) fecharMiniaturas(true); fecharMenu();
    dockVol = true; $('#dock-volume').setAttribute('aria-expanded', 'true'); dockDesenharVol(); var p = $('#dock-vol'); p.hidden = false;
    var b = $('#dock-volume'), x = b.offsetLeft + b.offsetWidth / 2 - p.offsetWidth / 2, a = dockArea();
    p.style.left = Math.max(8 - a.x, Math.min(window.innerWidth - 8 - a.x - p.offsetWidth, x)) + 'px';
    enviar({ tipo: 'controles' }); enviar({ tipo: 'painel', aberto: true }); medirDock();
  }
  function dockFecharVol() {
    if (!dockVol) return; dockVol = false; $('#dock-vol').hidden = true; $('#dock-volume').setAttribute('aria-expanded', 'false');
    if (!aberta && !buscando && !notificando && !bandejando) enviar({ tipo: 'painel', aberto: false });
    medirDock();
  }
  function dockControles() { if (!dockLigada()) return; dockVolumeIcone(); if (dockVol && !arrastando) dockDesenharVol(); }
  dockEl.addEventListener('click', function (e) {
    var dv = e.target.closest('[data-dv]');
    if (dv) { if (dv.dataset.dv === 'mudo') enviar({ tipo: 'mudo' }); else { dockFecharVol(); abrir('controles'); } return; }
    if (e.target.closest('#dock-vol')) return;
    var as = e.target.closest('[data-atalho-sub]'); if (as) { dockFecharVol(); if (aberta) fechar(); else abrirAtalhoSub(as.dataset.atalhoSub); return; }
    if (e.target.closest('#pilula-midia')) { if (!e.target.closest('[data-pm]')) { dockFecharVol(); abrirMusicaPelaPilula(); } return; }
    var b = e.target.closest('.dock-bt'); if (!b) return;
    if (b.id === 'dock-volume') { if (dockVol) dockFecharVol(); else dockAbrirVol(); return; }
    dockFecharVol();
    if (b.id === 'dock-busca') { if (buscando) fecharBusca(); else abrirBusca(); }
    else if (b.id === 'dock-hora') { if (calendariando) fecharCalendario(); else abrirCalendario(); }
    else if (b.id === 'dock-lixeira') { fechar(); enviar({ tipo: 'comando', nome: 'lixeira' }); }
    else if (b.id === 'dock-desktop') { fechar(); enviar({ tipo: 'mostrarDesktop' }); }
  });
  dockEl.addEventListener('wheel', function (e) {
    if (!e.target.closest('#dock-volume') || !ctrl || !ctrl.som) return;
    e.preventDefault(); ctrl.som.v = Math.max(0, Math.min(100, ctrl.som.v + (e.deltaY < 0 ? 2 : -2))); enviar({ tipo: 'volume', v: ctrl.som.v }); dockVolumeIcone();
    if (dockVol) { var d = $('#dock-vol .deslizante'); pintarDeslizante(d, ctrl.som.v); }
  }, { passive: false });
  document.addEventListener('mousedown', function (e) { if (dockVol && !e.target.closest('#dock-vol, #dock-volume')) dockFecharVol(); }, true);
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && dockVol) { dockFecharVol(); e.stopImmediatePropagation(); } }, true);
  setInterval(function () { if (dockTem('lixeira') && !dockEl.classList.contains('cheia')) enviar({ tipo: 'lixeira' }); }, 30000);
  // botão direito na lixeira: esvaziar pede um segundo clique, porque não tem volta
  function menuLixeira(certeza) {
    if (miniAberta) fecharMiniaturas(true); esconderDica(); dockFecharVol();
    menuAlvo = { lixo: true }; var m = $('#menu-ctx');
    m.innerHTML = '<b class="mc-titulo">Lixeira</b>' + (certeza ? '<button class="mc-item mc-perigo" data-menu="lixoSim" role="menuitem"><i class="mc-marca">' + svg('lixo', 13) + '</i>Apagar de vez ' + (lixo === 1 ? '1 item' : lixo + ' itens') + '</button>'
      : '<button class="mc-item" data-menu="lixoAbrir" role="menuitem"><i class="mc-marca">' + svg('pasta', 13) + '</i>Abrir</button><button class="mc-item" data-menu="lixo" role="menuitem"' + (lixo ? '' : ' disabled') + '><i class="mc-marca">' + svg('lixo', 13) + '</i>' + (lixo ? 'Esvaziar a Lixeira' : 'A Lixeira está vazia') + '</button>');
    m.hidden = false; menuNaDock($('#dock-lixeira'));
  }
  function menuNaDock(b) {
    var m = $('#menu-ctx'), r = m.getBoundingClientRect(), a = dockArea(), x = a.x + b.getBoundingClientRect().left - dockEl.getBoundingClientRect().left + b.offsetWidth / 2 - r.width / 2;
    m.style.left = Math.max(8, Math.min(window.innerWidth - r.width - 8, x)) + 'px'; m.style.top = Math.max(8, a.y - r.height - 8) + 'px';
    if (!aberta && !buscando) { menuSegurando = true; enviar({ tipo: 'painel', aberto: true }); }
    medirEnviar();
  }
  function dockCliqueMenu(acao) {
    if (acao === 'lixo') { menuLixeira(true); return; }
    if (acao === 'lixoAbrir') enviar({ tipo: 'comando', nome: 'lixeira' }); else if (acao === 'lixoSim') enviar({ tipo: 'lixeira', esvaziar: true });
    fecharMenu();
  }
  // arquivos arrastados do Windows por cima da lixeira
  function sobreLixeira(x, y) { if (!dockTem('lixeira') || dockEscondida()) return false; var r = $('#dock-lixeira').getBoundingClientRect(), k = window.devicePixelRatio || 1; x /= k; y /= k; return x >= r.left - 6 && x <= r.right + 6 && y >= r.top - 10 && y <= r.bottom + 14; }

  function cartaoIconeDesktop() { return linhaOpcoes('Ícone de Mostrar área de trabalho', segsHtml('data-icdesk', [['tela', svg('desktop2', 16) + ' Tela'], ['anel', '<i class="anel-mini"></i> Anel']], config.iconeDesktop || 'tela')); }
  function telaDock() {
    var d = dockCfg();
    function linha(x, i) { var p = DOCK_PECAS.filter(function (q) { return q[0] === x.id; })[0]; return '<div class="ordem-linha" data-i="' + i + '"><span class="alca" data-alca aria-label="Arrastar para mudar a ordem">' + svg('alca', 16) + '</span>' + linhaChave(svg(p[1], 17) + '<span>' + p[2] + '</span>', 'dockPeca', x.id, x.on) + '</div>'; }
    return cartao('', linhaChave('<span><b>Usar a dock</b><span class="fraco">Os apps, o sino, o relógio e a lixeira ficam embaixo. A ilha fica só com a música e o painel.</span></span>', 'dock', '', d.on) +
        linhaChave('<span><b>Deixar a ilha pequena</b><span class="fraco">Só os olhinhos, no topo. A música aparece com o mouse em cima.</span></span>', 'notch', '', config.formato === 'notch')) +
      (!d.on ? '' : cartao('', linhaOpcoes('Com os apps', segsHtml('data-dock-modo', [['reservar', 'Reservar espaço'], ['porCima', 'Por cima'], ['esconder', 'Esconder sozinha']], d.modo),
          { reservar: 'Os apps não passam por baixo da dock.', porCima: 'Os apps usam a tela inteira e a dock fica por cima.', esconder: 'Some; encoste o mouse embaixo para ela aparecer.' }[d.modo]) +
          '<div class="aj-medida"><span>Tamanho</span>' + deslizanteHtml('dock', (d.alt - 36) / 44 * 100, false, false, 'Tamanho da dock') + '<span class="num-peq" data-num="dock">' + d.alt + ' px</span></div>' + linhaOpcoes('Folga em volta', segsHtml('data-dock-vao', [['0', 'Nenhuma'], ['3', 'Pouca'], ['8', 'Mais']], String(dockVao()))) + (d.modo === 'reservar' ? faixaHtml() : '')) +
        cartao('NA DOCK', '<span class="fraco aj-ajuda">Arraste pela alça para mudar a ordem.' + (config.bandeja !== true ? ' Os apps em segundo plano só aparecem com a bandeja ligada, em Sistema.' : '') + '</span><div class="ordem" data-ordem="dock">' + d.pecas.map(linha).join('') + '</div>') +
        (dockTem('desktop') ? cartao('', cartaoIconeDesktop()) : '')) +
      (d.on ? botaoPadrao('dock') : '');
  }

  // ---------- 0.28: ilha pequena ("notch"): encostada na borda, só com os olhinhos, por cima dos apps, sem guardar espaço
  function notch() { return config.formato === 'notch'; }
  var NOTCH = { pecas: PECAS.map(function (p) { return { id: p[0], on: false }; }), alt: 20, ico: 20, max: 1, raio: 90, fundo: 100, conteudo: 100, corConteudo: 'auto', blur: 0 };
  function presa() { return formatoReal() === 'barra' || notch(); } // não arrasta
  function modoIlha() { return notch() ? 'porCima' : config.modoIlha || 'reservar'; }
  // com a dock a Barra completa não existe: seriam duas barras
  function formatoReal() { return config.formato === 'barra' && dockLigada() ? 'ilha' : config.formato; }
  // só cresce se tiver o que mostrar além dos olhinhos (a música, um jogo, os atalhos…)
  function notchTemMais() { return modeloValendo().pecas.some(function (x) { var el = $('#pilula > [data-peca="' + x.id + '"]'); return x.on && el && !el.hidden && !dockLeva(x.id) && (x.id !== 'apps' || $('#apps-lista').children.length); }); }
  function mouseExpande() { return notch() ? config.notchMouse !== false && notchTemMais() : config.modelo === 'compacta' && config.mouseCompleta !== false; }

  // ---------- 0.28: Alt+Tab. O programa manda as janelas e qual está escolhida; o teclado também é com ele (a ilha não rouba o foco)
  var trocaEl = document.createElement('div'); trocaEl.id = 'troca'; trocaEl.className = 'troca'; trocaEl.hidden = true; trocaEl.setAttribute('role', 'listbox'); trocaEl.setAttribute('aria-label', 'Trocar de janela');
  ilha.parentNode.appendChild(trocaEl);
  // "Palco": a ilha cresce, mostra a janela escolhida bem grande (viva, o Windows desenha) e as outras viram ícones
  var trocaLista = [], trocaFoto = null, trocaPronta = 0;
  function trocaPartes() { if (!trocaEl || trocaEl.hidden) return []; return [parteDe({ x: trocaEl.offsetLeft, y: trocaEl.offsetTop, w: trocaEl.offsetWidth, h: trocaEl.offsetHeight }, 28)]; }
  function trocar(l, i) {
    if (!l || !l.length) {
      if (trocaEl.hidden) return;
      clearTimeout(trocaFoto); trocaEl.hidden = true; trocaEl.innerHTML = ''; trocaLista = []; document.body.classList.remove('trocando');
      enviar({ tipo: 'miniaturas', itens: [] }); reenviarForma(); return;
    }
    esconderDica(); esconderPop(); fecharMenu(); if (miniAberta) fecharMiniaturas(true); if (aberta || buscando || notificando || bandejando || calendariando) fechar(); dockFecharVol();
    trocaLista = l;
    var W = window.innerWidth, H = window.innerHeight, b = baseLugar(), n = l.length;
    var cols = Math.min(n, 12), linhas = Math.ceil(n / cols), h = Math.min(H * .56, W * .56 * .6, 620), w = Math.max(h / .6, 340), topo = b.cima ? 0 : Math.max(0, b.iy);
    var ic = Math.max(24, Math.min(44, Math.floor((w - 8) / cols) - 14));
    var st = trocaEl.style; st.setProperty('--tr-w', w + 'px'); st.setProperty('--tr-h', h + 'px'); st.setProperty('--tr-ic', ic + 'px'); st.width = w + 32 + 'px';
    var lado = Math.max(8, Math.min(W - w - 40, b.cx - w / 2 - 16)); st.left = lado + 'px';
    // nasce de onde a ilha está, para os dois lados
    var livre = H - (h + 90 + linhas * (ic + 14)) - 8; if (b.cima) { st.top = 'auto'; st.bottom = Math.max(8, Math.min(b.ib, livre)) + 'px'; } else { st.bottom = 'auto'; st.top = Math.max(0, Math.min(topo, livre)) + 'px'; }
    trocaEl.dataset.cols = cols; trocaEl.classList.toggle('de-baixo', b.cima); st.setProperty('--tr-ox', (b.cx - lado) + 'px');
    trocaEl.innerHTML = '<div class="tr-cab"><span class="olhos tr-olhos" aria-hidden="true"><i class="olho"></i><i class="olho"></i></span><b class="tr-tit"></b><span class="tr-app"></span></div><div class="tr-quadro"></div><div class="tr-fila" style="grid-template-columns:repeat(' + cols + ',auto)">' +
      l.map(function (j, k) { return '<button class="tr-item" role="option" tabindex="-1" data-tr="' + k + '" aria-label="' + esc(j.titulo) + '"><i' + (j.icone ? ' style="background-image:url(' + j.icone + ')"' : '') + '>' + (j.icone ? '' : esc((j.app || j.titulo || '?').charAt(0).toUpperCase())) + '</i></button>'; }).join('') + '</div>';
    trocaEl.hidden = false; document.body.classList.add('trocando'); trocaPronta = performance.now() + 190; trocaSel(i); enviar({ tipo: 'topo' }); reenviarForma();
  }
  function trocaSel(i) {
    var j = trocaLista[i]; if (!j) return;
    trocaEl.querySelectorAll('.tr-item').forEach(function (x, n) { x.classList.toggle('sel', n === i); x.setAttribute('aria-selected', n === i); });
    $('.tr-tit').textContent = j.titulo; $('.tr-app').textContent = j.app && j.app !== j.titulo ? j.app : '';
    var cols = +trocaEl.dataset.cols || 1; $('.tr-olhos').style.transform = 'translateX(' + (cols > 1 ? ((i % cols) / (cols - 1) - .5) * 8 : 0).toFixed(1) + 'px)';
    var q = $('.tr-quadro'), foto = j.min && j.foto; q.style.backgroundImage = foto || j.icone ? 'url(' + (foto || j.icone) + ')' : ''; q.classList.toggle('min', !!j.min); q.classList.toggle('foto', !!foto); q.dataset.id = j.min ? '' : j.id;
    // a imagem viva entra quando a ilha terminou de crescer (antes ela apareceria solta, fora da caixa)
    clearTimeout(trocaFoto); trocaFoto = setTimeout(function () {
      if (trocaEl.hidden) return; var r = q.getBoundingClientRect(), k = window.devicePixelRatio || 1;
      enviar({ tipo: 'miniaturas', itens: j.min ? [] : [{ id: j.id, x: Math.round(r.left * k), y: Math.round(r.top * k), w: Math.round(r.width * k), h: Math.round(r.height * k) }] });
    }, Math.max(0, trocaPronta - performance.now()));
  }
  function trocaLinha(d) {
    var l = trocaEl.querySelectorAll('.tr-item'), i = [].findIndex.call(l, function (x) { return x.classList.contains('sel'); }) + d * (+trocaEl.dataset.cols || 1);
    if (i < 0 || !l.length) return; if (i >= l.length) { if (d > 0 && Math.floor(i / trocaEl.dataset.cols) > Math.floor((l.length - 1) / trocaEl.dataset.cols)) return; i = l.length - 1; }
    trocaSel(i); enviar({ tipo: 'trocaIr', i: i });
  }
  var trocaMouse = null;
  trocaEl.addEventListener('mousemove', function (e) {
    // a janela pode nascer embaixo do mouse parado: só conta quando ele anda
    var p = e.clientX + ',' + e.clientY; if (trocaMouse === null || trocaMouse === p) { trocaMouse = p; return; } trocaMouse = p;
    var b = e.target.closest('[data-tr]'); if (!b || b.classList.contains('sel')) return; trocaSel(+b.dataset.tr); enviar({ tipo: 'trocaIr', i: +b.dataset.tr });
  });
  trocaEl.addEventListener('click', function (e) { var b = e.target.closest('[data-tr]'); if (b) enviar({ tipo: 'trocaIr', i: +b.dataset.tr, ok: true }); });

  // ---------- bandeja: apps em segundo plano (o "cantinho do relógio" do Windows)
  var bandejaIcones = [], bandejando = false, bandejaChave = '[]';
  function atualizarVisibilidadeBandeja() {
    var b = $('#bandeja-btn'), ocultar = config.bandeja !== true;
    if (ocultar) {
      bandejaIcones = []; bandejaChave = '[]';
      if (bandejando) fecharBandeja();
    }
    if (b.hidden !== ocultar) { b.hidden = ocultar; ajustarPilula(); }
  }
  function receberBandeja(l) {
    atualizarVisibilidadeBandeja();
    if (config.bandeja !== true) return;
    l = Array.isArray(l) ? l : [];
    var chave = JSON.stringify(l);
    if (chave === bandejaChave) return; // não remonta os botões/foco a cada reenvio periódico
    bandejaChave = chave; bandejaIcones = l;
    if (bandejando) { desenharBandeja(); medirEnviar(); }
  }
  function pedirBandeja() {
    if (config.bandeja === true) enviar({ tipo: 'bandejaAtualizar' });
  }
  function desenharBandeja() {
    var l = bandejaIcones;
    $('#bandeja-lista').innerHTML = l.length ? l.map(function (i) {
      var nome = i.nome || 'App';
      return '<button class="band-ic" data-band="' + esc(i.id) + '" aria-label="' + esc(nome) + '" data-dica="' + esc(nome.split('\n')[0]) + '" style="background-image:url(' + i.icone + ')"></button>';
    }).join('') : '<span class="fraco" style="font-size:13px;grid-column:1/-1;padding:10px 0">Nenhum app em segundo plano.</span>';
    var h = 14 + 40 + 8 + $('#bandeja-lista').scrollHeight + 8 + 16 + 12;
    ilha.style.height = Math.min(h, 500) + 'px';
  }
  function abrirBandeja() {
    if (config.bandeja !== true) return;
    if (autoEscondida) mostrarAuto();
    prepararCaixa('bandejando');
    bandejando = true; $('#bandeja-btn').setAttribute('aria-expanded', 'true');
    if (!caixaSolta()) enviar({ tipo: 'forma', partes: [parteDe(area(360, 500), 28)] });
    $('#bandeja').hidden = false; ilha.classList.remove('fechada'); ilha.classList.add('bandejando');
    enviar({ tipo: 'painel', aberto: true });
    desenharBandeja(); if (caixaBarraAberta()) medirEnviar();
    pedirBandeja();
  }
  function fecharBandeja(rapido) {
    if (!bandejando) return;
    bandejando = false; $('#bandeja-btn').setAttribute('aria-expanded', 'false'); soltarOlhos();
    ilha.classList.remove('bandejando'); ilha.style.height = '';
    if (rapido) { $('#bandeja').hidden = true; return; }
    ilha.classList.add('fechando'); ilha.classList.add('fechada');
    enviar({ tipo: 'painel', aberto: false }); seguirFechando();
    setTimeout(function () { if (!ilha.classList.contains('barra-recolhendo')) ilha.classList.remove('fechando'); if (!bandejando) { $('#bandeja').hidden = true; if (fechadaParada()) medirEnviar(); } }, 520);
  }
  function clicarBandeja(el, botao) {
    var r = el.getBoundingClientRect(), k = window.devicePixelRatio || 1;
    enviar({ tipo: 'bandeja', id: el.dataset.band, botao: botao, x: Math.round((r.left + r.width / 2) * k), y: Math.round((r.top + r.height / 2) * k) });
    if (botao !== 'dir') fecharBandeja(); // botão direito: o menu do app abre e a caixa continua aberta
  }
  $('#bandeja-btn').addEventListener('click', function (e) { e.stopPropagation(); if (bandejando) fecharBandeja(); else abrirBandeja(); });
  $('#bandeja-lista').addEventListener('click', function (e) { var b = e.target.closest('[data-band]'); if (b) clicarBandeja(b, 'esq'); });
  $('#bandeja-lista').addEventListener('contextmenu', function (e) { e.preventDefault(); var b = e.target.closest('[data-band]'); if (b) clicarBandeja(b, 'dir'); });
  document.querySelector('#bandeja .notifs-topo').addEventListener('click', function () { fecharBandeja(); });
  // (perder o foco: quem decide é o programa, que sabe se foi o menu do app; ele chama foraDeFoco)
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && bandejando) fecharBandeja(); });

  // ---------- busca (tecla Windows)
  var buscando = false, indiceApps = [], recentes = [], resultados = [], sel = 0;
  var busca = $('#busca'), q = $('#q');
  var COMANDOS = [
    ['configuracoes', 'Configurações', 'engrenagem', 'ajustes configurações windows'], ['explorador', 'Explorador de Arquivos', 'pasta', 'arquivos explorer pastas'],
    ['downloads', 'Downloads', 'pasta', 'baixados'], ['documentos', 'Documentos', 'pasta', 'docs'],
    ['tarefas', 'Gerenciador de Tarefas', 'tarefas', 'task manager processos'], ['lixeira', 'Lixeira', 'lixeira', 'reciclagem'],
    ['areaTrabalho', 'Mostrar a área de trabalho', 'desktop2', 'desktop minimizar tudo'], ['painel', 'Painel de Controle', 'engrenagem', 'control panel'],
    ['bloquear', 'Bloquear o PC', 'cadeado', 'trancar'], ['suspender', 'Suspender', 'lua', 'dormir'],
    ['reiniciar', 'Reiniciar o PC', 'girar', 'restart'], ['desligar', 'Desligar o PC', 'power', 'shutdown']
  ];
  function norm(t) { return String(t || '').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, ''); }
  function pontos(texto, busca) {
    var t = norm(texto); if (!busca) return 1;
    if (t === busca) return 120; if (t.indexOf(busca) === 0) return 100;
    var palavras = t.split(/[\s\-_.()]+/);
    if (palavras.some(function (p) { return p.indexOf(busca) === 0; })) return 80;
    if (t.indexOf(busca) >= 0) return 50;
    var iniciais = palavras.map(function (p) { return p.charAt(0); }).join('');
    if (busca.length > 1 && iniciais.indexOf(busca) === 0) return 45;
    return 0;
  }
  function conta(texto) {
    var t = texto.replace(/\s/g, '').replace(/,/g, '.').replace(/×/g, '*').replace(/÷/g, '/').replace(/\^/g, '**');
    if (!/^[\d.+\-*/()%]+$/.test(texto.replace(/\s/g, '').replace(/,/g, '.').replace(/[×÷^]/g, '*')) || !/\d[+\-*/%^×÷]/.test(texto.replace(/\s/g, ''))) return null;
    try { var r = Function('"use strict";return (' + t + ')')(); return typeof r === 'number' && isFinite(r) ? Math.round(r * 1e10) / 1e10 : null; } catch (e) { return null; }
  }
  // 0.27: tradução na pesquisa. "traduzir bom dia" (português ↔ inglês sozinho) ou "bom dia em espanhol"
  var IDIOMAS = { portugues: ['pt', 'português'], ingles: ['en', 'inglês'], espanhol: ['es', 'espanhol'], frances: ['fr', 'francês'], italiano: ['it', 'italiano'], alemao: ['de', 'alemão'], japones: ['ja', 'japonês'], coreano: ['ko', 'coreano'], chines: ['zh-CN', 'chinês'], russo: ['ru', 'russo'], arabe: ['ar', 'árabe'], holandes: ['nl', 'holandês'], turco: ['tr', 'turco'], latim: ['la', 'latim'] };
  var trad = null, tradPedida = '', tradTimer = null;
  function lerTraducao(t) {
    t = t.trim(); var p = /^(?:traduzir|traduza|traduz|tradução de|tradução|traducao de|traducao|translate)\s+(.+)$/i.exec(t), txt = p ? p[1] : t;
    var f = /^(.+?)\s+(?:em|para o|para|pro|to)\s+([a-zà-ú]+)$/i.exec(txt), id = f && IDIOMAS[norm(f[2])];
    if (id) return { texto: f[1], para: id[0] };
    return p ? { texto: txt, para: '' } : null;
  }
  function nomeIdioma(c) { for (var k in IDIOMAS) if (IDIOMAS[k][0].split('-')[0] === String(c).split('-')[0]) return IDIOMAS[k][1]; return ''; }
  function pedirTraducao() {
    clearTimeout(tradTimer); var t = lerTraducao(q.value), chave = t ? t.para + '|' + t.texto : '';
    if (!t || t.texto.length > 500) { tradPedida = ''; return; }
    if (chave === tradPedida) return;
    tradPedida = chave; tradTimer = setTimeout(function () { enviar({ tipo: 'traduzir', q: chave, texto: t.texto, para: t.para }); }, 400);
  }
  // opcional (Ajustes, Sistema, Início): sem nada no PC com esse nome, vê se é uma palavra de outra língua. Só letras: nada de senha, número ou endereço
  function tradSozinha() { var t = q.value.trim(); return config.tradAuto === true && t.length >= 3 && t.length <= 200 && /^[\p{L}\p{M}\s'’.,!?-]+$/u.test(t) && !lerTraducao(t) ? t : ''; }
  function pedirSozinha() {
    var t = tradSozinha(); if (!t || resultados.some(function (x) { return x.tipo !== 'web' && x.tipo !== 'traducao'; })) return; var ch = 'auto|' + t; if (ch === tradPedida) return;
    clearTimeout(tradTimer); tradPedida = ch; tradTimer = setTimeout(function () { enviar({ tipo: 'traduzir', q: ch, texto: t, para: 'pt' }); }, 600);
  }
  function montarResultados() {
    var b = norm(q.value.trim()), r = [], usos = config.usos || {};
    var c = q.value.trim() ? conta(q.value.trim()) : null;
    if (c !== null) r.push({ grupo: 'CONTA', tipo: 'conta', nome: String(c).replace('.', ','), sub: 'Enter copia o resultado', valor: String(c).replace('.', ',') });
    var tr = lerTraducao(q.value);
    if (tr) {
      var pronta = trad && trad.q === tr.para + '|' + tr.texto ? trad : null;
      if (!pronta || pronta.texto) r.push({ grupo: 'TRADUÇÃO', tipo: 'traducao', nome: pronta ? pronta.texto : '…', valor: pronta ? pronta.texto : '', sub: pronta ? 'Em ' + nomeIdioma(pronta.para) + ' · Enter copia' : 'Traduzindo…', ic: 'globo' });
    }
    var apps = indiceApps.map(function (a) { return { a: a, p: pontos(a.nome, b) + (usos[a.id] || 0) * (b ? 3 : 10) }; })
      .filter(function (x) { return b ? x.p > (usos[x.a.id] || 0) * 3 : true; }).sort(function (x, y) { return y.p - x.p; }).slice(0, b ? 6 : 8);
    apps.forEach(function (x) { r.push({ grupo: b || !Object.keys(usos).length ? 'APPS' : 'MAIS USADOS', tipo: 'app', id: x.a.id, nome: x.a.nome, sub: 'App', icone: x.a.icone }); });
    // Jogos: em cima só quando o nome combina mais que o dos apps, para o Enter não abrir o jogo errado
    var js = jgProcurar(b).map(function (x) { return { p: x.p, r: { grupo: 'JOGOS', tipo: 'jogo', id: x.j.id, nome: x.j.nome, sub: x.j.instalado ? 'Jogar' : 'Não instalado', instalado: x.j.instalado, icone: jgUrl(x.j.capa) === 'none' ? '' : x.j.capa, ic: 'jogos' } }; });
    if (js.length) r.splice.apply(r, [!apps.length || js[0].p > pontos(apps[0].a.nome, b) && js[0].r.instalado ? r.length - apps.length : r.length, 0].concat(js.map(function (x) { return x.r; })));
    if (b) {
      janelasAbertas.filter(function (j) { return pontos(j.titulo, b) || pontos(j.app, b); }).slice(0, 3)
        .forEach(function (j) { r.push({ grupo: 'JANELAS ABERTAS', tipo: 'janela', id: j.id, nome: j.titulo, sub: j.app, icone: j.icone }); });
      recentes.filter(function (f) { return pontos(f.nome, b); }).slice(0, 4)
        .forEach(function (f) { r.push({ grupo: 'ARQUIVOS', tipo: 'arquivo', caminho: f.caminho, nome: f.nome, sub: 'Aberto recentemente', ic: 'arquivo' }); });
      COMANDOS.filter(function (k) { return pontos(k[1], b) || pontos(k[3], b); }).slice(0, 3)
        .forEach(function (k) { r.push({ grupo: 'COMANDOS', tipo: 'comando', id: k[0], nome: k[1], sub: 'Comando', ic: k[2] }); });
      r.push({ grupo: 'NA INTERNET', tipo: 'web', nome: 'Pesquisar “' + q.value.trim() + '” no Google', sub: 'Abre no navegador', ic: 'globo' });
      // depois da internet: chega com atraso e não pode trocar o que o Enter faz
      var ts = tradSozinha(); if (ts && r.length === 1 && trad && trad.q === 'auto|' + ts && trad.texto && !/^pt/.test(trad.de) && norm(trad.texto) !== norm(ts)) r.push({ grupo: 'TRADUÇÃO', tipo: 'traducao', nome: trad.texto, valor: trad.texto, sub: (nomeIdioma(trad.de) ? 'Do ' + nomeIdioma(trad.de) + ' · ' : '') + 'Copia o texto', ic: 'globo' });
    } else {
      recentes.slice(0, 4).forEach(function (f) { r.push({ grupo: 'RECENTES', tipo: 'arquivo', caminho: f.caminho, nome: f.nome, sub: 'Aberto recentemente', ic: 'arquivo' }); });
    }
    return r;
  }
  function desenharBusca() {
    resultados = montarResultados(); pedirSozinha();
    if (sel >= resultados.length) sel = Math.max(0, resultados.length - 1);
    var grupo = '', html = '';
    resultados.forEach(function (x, i) {
      if (x.grupo !== grupo) { grupo = x.grupo; html += '<div class="res-grupo">' + grupo + '</div>'; }
      var ic = x.tipo === 'conta' ? '<span class="ic">' + svg('calc', 18) + '</span>' : x.icone ? '<span class="ic img" style="background-image:url(' + x.icone + ')"></span>' : '<span class="ic">' + svg(x.ic || 'app', 18) + '</span>';
      html += '<button class="res' + (i === sel ? ' sel' : '') + '" role="option" aria-selected="' + (i === sel) + '" data-res="' + i + '">' + ic +
        '<span class="txt"><b' + (x.tipo === 'conta' ? ' class="conta"' : '') + '>' + esc(x.nome) + '</b><span>' + esc(x.sub || '') + '</span></span><span class="enter">' + svg('enter', 16) + '</span></button>';
    });
    if (!resultados.length) html = '<div class="res-grupo" style="padding:14px">' + (indiceApps.length ? 'Nada encontrado.' : 'Montando a lista de apps… (só na primeira vez)') + '</div>';
    $('#resultados').innerHTML = html;
    var s = document.querySelector('.res.sel'); if (s) s.scrollIntoView({ block: 'nearest' });
    alturaBusca();
  }
  function alturaBusca() {
    var h = Math.min(Math.max(76, 12 + 52 + 6 + $('#resultados').scrollHeight + 12), Math.min(window.innerHeight - 24, 600));
    ilha.style.height = h + 'px';
    enviar({ tipo: 'forma', partes: [parteDe(area(680, Math.max(h, 600)), 28)] });
  }
  function abrirBusca() {
    if (autoEscondida) mostrarAuto();
    var jaAberta = aberta; // vindo do painel o programa já está com o foco aqui: pedir de novo poderia engolir uma letra
    prepararCaixa('buscando');
    buscando = true; $('[data-peca="olhos"]').setAttribute('aria-expanded', 'true'); sel = 0; q.value = '';
    busca.hidden = false; ilha.classList.remove('fechada'); ilha.classList.add('buscando');
    if (!jaAberta) enviar({ tipo: 'painel', aberto: true }); enviar({ tipo: 'recentes' });
    desenharBusca();
    setTimeout(function () { if (buscando) q.focus(); }, 30);
  }
  // 0.25: com o painel aberto e nenhum campo escolhido, começar a digitar já é pesquisar (como no Iniciar).
  // Música, Conversas e Assistente são apps: ali digitar é com eles.
  function teclaPesquisa(e) {
    if (!aberta || buscando || e.defaultPrevented || e.repeat || e.isComposing) return false;
    if (['musica', 'whatsapp', 'claude'].indexOf(config.aba) >= 0) return false;
    if (e.metaKey || ((e.ctrlKey || e.altKey) && !e.getModifierState('AltGraph'))) return false; // atalhos (Ctrl+C…)
    if (e.key === ' ' || (e.key.length !== 1 && e.key !== 'Dead')) return false; // espaço aperta o botão em foco; "Dead" = acento
    var a = document.activeElement;
    return !(a && (a.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(a.tagName)));
  }
  document.addEventListener('keydown', function (e) {
    if (!teclaPesquisa(e)) return;
    if (escolhendoFixado && $('#busca-fixado')) { $('#busca-fixado').focus(); return; } // "Fixar um app" tem a pesquisa dele
    abrirBusca(); q.focus(); // já em foco agora: a própria letra digitada cai no campo
  });
  function fecharBusca(rapido) {
    if (!buscando) return;
    buscando = false; $('[data-peca="olhos"]').setAttribute('aria-expanded', 'false'); soltarOlhos();
    if (rapido === true) { busca.hidden = true; ilha.classList.remove('buscando'); ilha.style.height = ''; return; }
    ilha.classList.add('fechando'); ilha.classList.remove('buscando'); ilha.classList.add('fechada'); ilha.style.height = '';
    enviar({ tipo: 'painel', aberto: false });
    setTimeout(function () { if (!ilha.classList.contains('barra-recolhendo')) ilha.classList.remove('fechando'); if (!buscando) { busca.hidden = true; medirEnviar(); } }, 520);
  }
  function executar(x) {
    if (!x) return;
    var usos = config.usos || (config.usos = {});
    if (x.tipo === 'app') { enviar({ tipo: 'abrirApp', id: x.id }); usos[x.id] = (usos[x.id] || 0) + 1; salvar(); }
    else if (x.tipo === 'jogo') { if (x.instalado) jgAbrir('jogar', x.id); else jgPedir('abrir', { tela: 'jogo', jogo: x.id }); }
    else if (x.tipo === 'janela') enviar({ tipo: 'janela', acao: 'alternar', id: x.id });
    else if (x.tipo === 'arquivo') enviar({ tipo: 'abrirArquivo', caminho: x.caminho });
    else if (x.tipo === 'comando') enviar({ tipo: 'comando', nome: x.id });
    else if (x.tipo === 'web') enviar({ tipo: 'abrir', url: 'https://www.google.com/search?q=' + encodeURIComponent(q.value.trim()) });
    else if (x.tipo === 'traducao') { if (!x.valor) return; try { navigator.clipboard.writeText(x.valor); } catch (e) { } var ts = document.querySelector('.res.sel .txt > span'); if (ts) ts.textContent = 'Copiado'; setTimeout(fecharBusca, 600); return; }
    else if (x.tipo === 'conta') { try { navigator.clipboard.writeText(x.valor); } catch (e) { } aviso('Copiado: ' + x.valor); setTimeout(fecharBusca, 700); return; }
    fecharBusca();
  }
  $('#busca-recolher').addEventListener('click', function () { fecharBusca(); });
  q.addEventListener('input', function () { sel = 0; pedirTraducao(); desenharBusca(); if (jg && q.value.trim().length > 1) jgPedir('buscar', { q: q.value.trim() }); });
  q.addEventListener('keydown', function (e) {
    if (e.key === 'ArrowDown') { e.preventDefault(); sel = Math.min(resultados.length - 1, sel + 1); desenharBusca(); }
    else if (e.key === 'ArrowUp') { e.preventDefault(); sel = Math.max(0, sel - 1); desenharBusca(); }
    else if (e.key === 'Enter') { e.preventDefault(); executar(resultados[sel]); }
    else if (e.key === 'Escape') { e.preventDefault(); if (!$('#menu-ctx').hidden) fecharMenu(); else fecharBusca(); }
  });
  $('#resultados').addEventListener('click', function (e) { var b = e.target.closest('[data-res]'); if (b) executar(resultados[+b.dataset.res]); });
  $('#resultados').addEventListener('mousemove', function (e) {
    var b = e.target.closest('[data-res]'); if (!b || +b.dataset.res === sel) return;
    sel = +b.dataset.res; document.querySelectorAll('.res').forEach(function (x, i) { x.classList.toggle('sel', i === sel); x.setAttribute('aria-selected', i === sel); });
  });

  // ---------- seletor de cor (nosso): quadrado de tom/brilho + faixa de matiz + código
  var seletorAberto = false, hsv = null;
  function hexParaHsv(c) {
    var r = parseInt(c.substr(1, 2), 16) / 255, g = parseInt(c.substr(3, 2), 16) / 255, b = parseInt(c.substr(5, 2), 16) / 255;
    var mx = Math.max(r, g, b), mn = Math.min(r, g, b), d = mx - mn, h = 0;
    if (d) h = mx === r ? ((g - b) / d) % 6 : mx === g ? (b - r) / d + 2 : (r - g) / d + 4;
    return { h: (h * 60 + 360) % 360, s: mx ? d / mx : 0, v: mx };
  }
  function hsvParaHex(o) {
    var c = o.v * o.s, x = c * (1 - Math.abs((o.h / 60) % 2 - 1)), m = o.v - c, r = 0, g = 0, b = 0, i = Math.floor(o.h / 60) % 6;
    if (i === 0) { r = c; g = x; } else if (i === 1) { r = x; g = c; } else if (i === 2) { g = c; b = x; } else if (i === 3) { g = x; b = c; } else if (i === 4) { r = x; b = c; } else { r = c; b = x; }
    return '#' + [r, g, b].map(function (n) { var t = Math.round((n + m) * 255).toString(16); return t.length < 2 ? '0' + t : t; }).join('').toUpperCase();
  }
  // cores feitas pela pessoa: ficam na fila, junto das prontas (até 14)
  function minhasCores() { return (Array.isArray(config.minhasCores) ? config.minhasCores : []).filter(function (c) { return /^#[0-9A-F]{6}$/i.test(c); }); }
  function corGuardada() { var a = String(config.cor).toUpperCase(); return CORES.some(function (c) { return c[1].toUpperCase() === a; }) || minhasCores().some(function (c) { return c.toUpperCase() === a; }); }
  function seletorHtml() {
    hsv = hexParaHsv(config.cor);
    return '<div class="seletor"><div style="display:flex;flex-direction:column;gap:12px">' +
      '<div class="sv" id="sv" role="slider" aria-label="Tom e brilho" tabindex="0"><span class="puxador" id="sv-p"></span></div>' +
      '<div class="matiz" id="matiz" role="slider" aria-label="Cor" tabindex="0"><span class="puxador" id="matiz-p"></span></div></div>' +
      '<div class="seletor-lado"><span class="previa"></span><input class="hex" id="hex" aria-label="Código da cor" maxlength="7" spellcheck="false" value="' + esc(config.cor) + '">' +
      '<button class="botao" id="cor-guardar"' + (corGuardada() ? ' disabled' : '') + '>' + svg('mais', 13) + '<span>' + (corGuardada() ? 'Guardada' : 'Guardar esta cor') + '</span></button></div></div>';
  }
  function pintarSeletor() {
    var sv = $('#sv'); if (!sv) return;
    sv.style.setProperty('--matiz', 'hsl(' + hsv.h + ',100%,50%)');
    var p = $('#sv-p'); p.style.left = (hsv.s * 100) + '%'; p.style.top = ((1 - hsv.v) * 100) + '%'; p.style.background = config.cor;
    var m = $('#matiz-p'); m.style.left = (hsv.h / 360 * 100) + '%'; m.style.background = 'hsl(' + hsv.h + ',100%,50%)';
    var hx = $('#hex'); if (hx && document.activeElement !== hx) hx.value = config.cor;
  }
  function arrastar(el, mover) {
    el.addEventListener('pointerdown', function (e) {
      el.setPointerCapture(e.pointerId); mover(e);
      function mv(ev) { mover(ev); }
      function fim() { el.removeEventListener('pointermove', mv); el.removeEventListener('pointerup', fim); salvar(); }
      el.addEventListener('pointermove', mv); el.addEventListener('pointerup', fim);
    });
  }
  function usarHsv() {
    config.cor = hsvParaHex(hsv); aplicarCor(config.cor); pintarSeletor();
    var algum = false;
    document.querySelectorAll('[data-cor]').forEach(function (e) { var m = e.dataset.cor.toUpperCase() === config.cor; if (m) algum = true; e.classList.toggle('marcada', m); });
    var o = $('#outra-cor'); if (o) o.classList.toggle('marcada', !algum);
    var g = $('#cor-guardar'); if (g) { g.disabled = algum; g.querySelector('span').textContent = algum ? 'Guardada' : 'Guardar esta cor'; }
  }
  function ligarSeletor() {
    var sv = $('#sv'), mz = $('#matiz'); if (!sv) return;
    pintarSeletor();
    arrastar(sv, function (e) { var r = sv.getBoundingClientRect(); hsv.s = Math.min(1, Math.max(0, (e.clientX - r.left) / r.width)); hsv.v = Math.min(1, Math.max(0, 1 - (e.clientY - r.top) / r.height)); usarHsv(); });
    arrastar(mz, function (e) { var r = mz.getBoundingClientRect(); hsv.h = Math.min(359.9, Math.max(0, (e.clientX - r.left) / r.width * 360)); usarHsv(); });
    sv.addEventListener('keydown', function (e) {
      var d = { ArrowLeft: [-.03, 0], ArrowRight: [.03, 0], ArrowUp: [0, .03], ArrowDown: [0, -.03] }[e.key]; if (!d) return;
      e.preventDefault(); hsv.s = Math.min(1, Math.max(0, hsv.s + d[0])); hsv.v = Math.min(1, Math.max(0, hsv.v + d[1])); usarHsv(); salvar();
    });
    mz.addEventListener('keydown', function (e) {
      var d = { ArrowLeft: -6, ArrowRight: 6 }[e.key]; if (!d) return;
      e.preventDefault(); hsv.h = (hsv.h + d + 360) % 360; usarHsv(); salvar();
    });
  }

  // Blur real: o fundo nativo segue o contorno visível. O CSS da Ilhota continua
  // controlando separadamente a opacidade do fundo e dos ícones.
  function blurVisivel(m, fo) {
    return ['ilha', 'integrada', 'barra'].indexOf(fo) >= 0 && info.blurDisponivel === true && m.blur > 0 && m.fundo < 100;
  }
  function estadoBlurBarra() {
    if (!configCarregada) return null;
    var m = modeloVisivel(), c = ilha.classList, fo = formato();
    // O fundo preto do hover cobre o blur. Mantê-lo pronto evita esconder/recriar
    // a camada e aguardar a estabilização da geometria ao retirar o mouse.
    // Na Barra que não muda de tamanho, o painel já saiu do estado nativo aberto,
    // e sua animação é separada da faixa. Pode reativar atrás do preto durante a volta.
    var barraVoltando = c.contains('barra-recolhendo') &&
      c.contains('aberta') && !aberta && barraSai();
    var aoVivo = aberta && c.contains('mostrar-parada'); // Ajustes > Cores: a ilha de verdade mostra o ajuste na hora
    if (!blurVisivel(m, fo) || autoEscondida ||
        (!barraVoltando && !aoVivo && (!fechadaParada() || !c.contains('fechada') || c.contains('barra-recolhendo'))) ||
        c.contains('escondida') || c.contains('auto-escondida') || c.contains('voltando') ||
        c.contains('voando') || c.contains('pousando')) return null;
    var r = ilha.getBoundingClientRect(), k = window.devicePixelRatio || 1;
    // Mede o desenho de verdade, não a forma com folga de clique. Só depois da animação.
    var largura = fo === 'barra' ? window.innerWidth : parseFloat(ilha.style.getPropertyValue('--larg-pilula'));
    if (!Number.isFinite(largura) || Math.abs(r.width - largura) > 1 || Math.abs(r.height - m.alt) > 1 ||
        r.width < 1 || r.left < -.5 || r.left + r.width > window.innerWidth + .5 ||
        r.top < 0 || r.top + r.height > window.innerHeight + .5 ||
        (fo === 'barra' && Math.abs(r.left) > 1)) return null;
    // O recorte nativo replica o raio da pílula e as curvas externas da Integrada.
    var baixo = fo === 'integrada' && paraCima(), cs = getComputedStyle(ilha);
    var raio = fo === 'barra' ? 0 : parseFloat(baixo ? cs.borderTopLeftRadius : cs.borderBottomLeftRadius) || 0;
    var fil = fo === 'integrada' ? parseFloat(ilha.style.getPropertyValue('--fil')) || 0 : 0;
    var x = Math.round(r.left * k), y = Math.round(r.top * k);
    var o = { tipo: 'blurBarra', ligado: true, formato: fo, x: x, y: y,
      w: Math.round((r.left + r.width) * k) - x, h: Math.round((r.top + r.height) * k) - y,
      raio: Math.round(Math.min(raio, r.width / 2, r.height / 2) * k),
      fil: Math.round(fil * k), baixo: !!baixo, intensidade: m.blur };
    if (aoVivo) o.aoVivo = true;
    return o;
  }
  var blurCandidato = '', blurDesde = 0, blurEnviado = '', blurUltimoEnvio = 0, blurUltimaIntensidade = 0;
  function atualizarBlurBarra(imediato) {
    // Só a conclusão do fecho (ou a faixa fixa já recolhendo) pode pular a espera;
    // observers/eventos não passam true e continuam protegidos pela estabilização.
    var o = estadoBlurBarra(), chave = o ? [o.formato, o.x, o.y, o.w, o.h, o.raio, o.fil, o.baixo].join(',') : '', agora = Date.now();
    if (chave !== blurCandidato) {
      blurCandidato = chave; blurDesde = agora;
      if (blurEnviado) { enviar({ tipo: 'blurBarra', ligado: false }); blurEnviado = ''; }
    }
    if (!chave || (imediato !== true && agora - blurDesde < 180)) return;
    // Só geometria exige esconder/aguardar. Intensidade atualiza o mesmo brush.
    if (imediato === true || chave !== blurEnviado || o.intensidade !== blurUltimaIntensidade || agora - blurUltimoEnvio >= 1500) {
      enviar(o); blurEnviado = chave; blurUltimaIntensidade = o.intensidade; blurUltimoEnvio = agora;
    }
  }
  new MutationObserver(atualizarBlurBarra).observe(ilha, { attributes: true, attributeFilter: ['class', 'style'] });
  new MutationObserver(atualizarBlurBarra).observe(document.body, { attributes: true, attributeFilter: ['class'] });
  new ResizeObserver(atualizarBlurBarra).observe(ilha);
  setInterval(atualizarBlurBarra, 250);
  new MutationObserver(checarContraste).observe(ilha, { attributes: true, attributeFilter: ['class'] });
  new ResizeObserver(checarContraste).observe(ilha);
  setInterval(medirContraste, 500);
  // 0.19: Vidro — desfoque do Windows atrás do painel ou da caixinha aberta. Só entra com o tamanho parado;
  // mudou de tamanho ou fechou, o painel volta a ser sólido na mesma hora e o desfoque sai.
  var vidroChave = '', vidroDesde = 0, vidroLigado = false, vidroUltimo = 0;
  function atualizarVidroPainel() {
    var k = configCarregada && visual() === 'vidro' && info.blurDisponivel === true && !ilha.classList.contains('barra-recolhendo') ? caixaBarraAberta() : '';
    var p = k && k !== 'avisando' ? formaCaixaBarra(k)[1] : null, agora = Date.now();
    var chave = p ? [p.x, p.y, p.w, p.h, Math.round(p.r)].join(',') : '';
    if (chave !== vidroChave) {
      vidroChave = chave; vidroDesde = agora;
      if (vidroLigado) { vidroLigado = false; document.documentElement.classList.remove('vidro-ok'); enviar({ tipo: 'blurPainel', ligado: false }); }
    }
    if (!chave || agora - vidroDesde < 480 || (vidroLigado && agora - vidroUltimo < 1500)) return;
    vidroLigado = true; vidroUltimo = agora;
    enviar({ tipo: 'blurPainel', ligado: true, x: p.x, y: p.y, w: p.w, h: p.h, raio: Math.round(p.r), intensidade: 80 });
  }
  setInterval(atualizarVidroPainel, 120);
  new MutationObserver(atualizarVidroPainel).observe(ilha, { attributes: true, attributeFilter: ['class', 'style'] });

  // ---------- dica (nossa, no lugar da do Windows)
  var dica = $('#dica'), dicaTimer = null, dicaFora = false;
  // Com a ilha fechada, a dica fica fora da área da ilha: a área de clique cresce só enquanto ela aparece
  // (antes ela era cortada e sobrava só um risco preto embaixo da pílula).
  function fechadaParada() { return !aberta && !buscando && !notificando && !avisando && !bandejando && !calendariando && !lembrando && !ilha.classList.contains('fechando'); }
  function esconderDica() {
    dica.hidden = true;
    dica.classList.remove('fora');
    if (dicaFora) { dicaFora = false; if (aberta || fechadaParada()) medirEnviar(); }
  }
  document.addEventListener('mouseover', function (e) {
    var el = e.target.closest('[data-dica]');
    clearTimeout(dicaTimer);
    if (!el) { esconderDica(); return; }
    if (!$('#menu-ctx').hidden || miniAberta) return; // menu/miniaturas abertos: sem dica por cima
    if ((buscando || notificando || bandejando || calendariando) && el.closest('#pilula')) { esconderDica(); return; } // a caixinha está logo embaixo do ícone
    if (naDock(el) && (dockVol || caixaNaDock())) { esconderDica(); return; }
    dicaTimer = setTimeout(function () {
      if (naDock(el)) {
        if (dockEscondida()) return;
        var rd = el.getBoundingClientRect(); dica.textContent = el.dataset.dica; dica.hidden = false;
        var md = dica.offsetWidth / 2 + 8; dica.style.left = Math.min(Math.max(rd.left + rd.width / 2, md), window.innerWidth - md) + 'px'; dica.style.top = (dockArea().y - dica.offsetHeight - 8) + 'px';
        dica.classList.add('fora'); dicaFora = true; medirEnviar(); return;
      }
      var r = el.getBoundingClientRect();
      dica.textContent = el.dataset.dica; dica.hidden = false;
      var baseDica = fechadaParada() ? Math.max(r.bottom, ilha.getBoundingClientRect().bottom) : r.bottom; // fechada: sempre abaixo da pílula
      dica.style.left = (r.left + r.width / 2) + 'px'; dica.style.top = (baseDica + 8) + 'px';
      if (el.closest('.abas')) {
        var pb = painel.getBoundingClientRect(), larg = dica.offsetWidth, cabe = pb.left - larg - 12 >= 0;
        dica.style.left = (cabe ? pb.left - 8 - larg / 2 : r.right + 8 + larg / 2) + 'px';
        dica.style.top = (r.top + (r.height - dica.offsetHeight) / 2) + 'px';
        if (cabe) { dica.classList.add('fora'); dicaFora = true; medirEnviar(); }
      }
      // 0.22.6: ícone da ilha com o painel aberto: a dica fica no vão e por cima do painel (antes só aparecia um pedaço)
      if (aberta && barraSai() && el.closest('#pilula')) {
        var ri = ilha.getBoundingClientRect(), meia = dica.offsetWidth / 2 + 8;
        dica.style.left = Math.min(Math.max(r.left + r.width / 2, meia), window.innerWidth - meia) + 'px';
        dica.style.top = (paraCima() ? ri.top - dica.offsetHeight - 8 : ri.bottom + 8) + 'px';
        dica.classList.add('fora'); dicaFora = true; medirEnviar();
      }
      if (fechadaParada() && paraCima()) dica.style.top = (Math.min(r.top, ilha.getBoundingClientRect().top) - dica.getBoundingClientRect().height - 8) + 'px'; // mora embaixo: acima da pílula
      if (fechadaParada()) {
        var k = window.devicePixelRatio || 1, i = ilha.getBoundingClientRect(), d = dica.getBoundingClientRect();
        var raio = parseFloat(getComputedStyle(ilha).borderTopLeftRadius) || 0;
        dicaFora = true;
        enviar({ tipo: 'forma', partes: [
          { x: Math.floor(i.left * k), y: Math.floor(i.top * k), w: Math.ceil(i.width * k), h: Math.ceil(i.height * k), r: raio * k },
          { x: Math.floor(d.left * k), y: Math.floor(d.top * k), w: Math.ceil(d.width * k), h: Math.ceil(d.height * k), r: 10 * k }] });
      }
    }, 450);
  });
  document.addEventListener('mouseleave', function () { clearTimeout(dicaTimer); esconderDica(); });
  document.addEventListener('mousedown', function () { clearTimeout(dicaTimer); esconderDica(); });

  // 0.22.6: os sites (Spotify, WhatsApp…) são janelas por cima da ilha e cobriam o menu do botão direito e a dica.
  // A página diz onde eles estão e o programa abre esse pedaço na janela do site enquanto aparecem.
  var ultimoRecorte = '[]';
  function recortarSite() {
    var k = window.devicePixelRatio || 1, partes = [];
    if (aberta) [['#menu-ctx', 14], ['#dica', 10]].forEach(function (x) {
      var el = $(x[0]); if (el.hidden) return;
      var d = el.getBoundingClientRect(); if (!d.width) return;
      var l = Math.floor(d.left * k) - 1, t = Math.floor(d.top * k) - 1;
      partes.push({ x: l, y: t, w: Math.ceil(d.right * k) + 1 - l, h: Math.ceil(d.bottom * k) + 1 - t, r: Math.round(x[1] * k) });
    });
    var t = JSON.stringify(partes); if (t === ultimoRecorte) return;
    ultimoRecorte = t; enviar({ tipo: 'siteRecorte', partes: partes });
  }
  ['#menu-ctx', '#dica'].forEach(function (s) { new MutationObserver(recortarSite).observe($(s), { attributes: true, attributeFilter: ['hidden', 'style'], childList: true }); });

  // ---------- olhinhos seguem o ponteiro quando ele chega perto
  var olharLonge = null;
  // 0.22.2: olhinhos e barrinhas com relógio próprio. Animação sem fim do navegador redesenha a janela inteira a cada
  // quadro do monitor (60, 144, 240 vezes por segundo) mesmo com os olhinhos parados. Aqui elas ficam em pausa e só
  // andam 25 vezes por segundo (barrinhas, 12), e só no pedaço em que algo se mexe de verdade.
  var CALMAS = { 'pm-eq': [[0, 1]], piscar: [[.95, 1]], olhar: [[.79, .818], [.86, .888], [.93, 1]] };
  var calmas = [], calmasEm = -1e9, calmaVez = 0;
  function quadroCalmo(nome, fase) { // a fase a mostrar: mexendo = a própria; parado = o fim do último movimento
    var ult = 0;
    for (var i = 0, l = CALMAS[nome]; i < l.length; i++) { if (fase >= l[i][0] && fase < l[i][1]) return fase; if (fase >= l[i][1]) ult = l[i][1]; }
    return ult;
  }
  function andarCalmas() {
    if (document.hidden || ilha.classList.contains('escondida')) return;
    var agora = performance.now();
    if (agora - calmasEm > 400) {
      calmasEm = agora;
      calmas = document.getAnimations().filter(function (a) { return CALMAS[a.animationName]; });
      calmas.forEach(function (a) { if (a.playState === 'running') { a.calmaDe = agora - (+a.currentTime || 0); a.pause(); } });
    }
    calmaVez++;
    calmas.forEach(function (a) {
      if (a.animationName === 'pm-eq' && calmaVez % 2) return; // as barrinhas se mexem o tempo todo: metade dos passos
      if (a.playState !== 'paused' || a.calmaDe === undefined) return; // cancelada (olhos seguindo o mouse, música pausada)
      var dur = a.effect.getComputedTiming().duration, t = agora - a.calmaDe, atraso = a.effect.getTiming().delay || 0;
      var corrido = t - atraso; if (corrido < 0) return;
      var volta = Math.floor(corrido / dur), alvo = atraso + (volta + quadroCalmo(a.animationName, corrido / dur - volta)) * dur;
      if (a.calmaEm !== alvo) { a.calmaEm = alvo; a.currentTime = alvo; }
    });
  }
  setInterval(andarCalmas, 40);
  function olhosVisiveis() { return buscando || notificando || avisando || bandejando || calendariando ? null : ilha.classList.contains('olhos-na-ilha') ? document.querySelector('#cena .olhos:not(.dorme)') : document.querySelector(aberta && !barraSai() ? '.painel .olhos' : '.pilula .olhos'); }
  function olharPara(x, y) {
    var o = olhosVisiveis(); if (!o) return;
    document.querySelectorAll('.olhos').forEach(function (e) { if (e !== o) { e.classList.remove('seguindo'); e.style.transform = ''; } });
    var r = o.getBoundingClientRect(), cx = r.left + r.width / 2, cy = r.top + r.height / 2;
    var dx = x - cx, dy = y - cy, dist = Math.sqrt(dx * dx + dy * dy);
    if (dist > 420) { soltarOlhos(); return; }
    clearTimeout(olharLonge);
    var forca = Math.min(1, dist / 80), max = o.classList.contains('grandes') ? 5 : 3.5;
    var tx = dist ? dx / dist * forca * max : 0, ty = dist ? dy / dist * forca * max * 0.7 : 0;
    o.classList.remove('voltando'); o.classList.add('seguindo');
    o.style.transform = 'translate(' + tx.toFixed(1) + 'px,' + ty.toFixed(1) + 'px)';
  }
  function soltarOlhos() {
    document.querySelectorAll('.olhos.seguindo').forEach(function (o) {
      o.classList.remove('seguindo'); o.classList.add('voltando'); o.style.transform = '';
      clearTimeout(olharLonge); olharLonge = setTimeout(function () { o.classList.remove('voltando'); }, 450);
    });
  }

  // ---------- Jogos: a aba, a peça da pílula e a pesquisa. Os dados vêm do Covil pela ponte (docs/PONTE-ILHOTA.md dele)
  // jgTem: o Covil está instalado (sem ele, nada de jogos aparece). jg: o último resumo; nulo com ele fechado
  var jgTem = false, jgNome = 'Covil', jg = null, jgFoco = '', jgAbrindo = '', jgAbrindoTimer = null, jgErro = '', jgCerteza = false, jgArtes = {}, jgPediuArte = {}, jgAchados = { q: '', l: [] };
  function jgEntrar() { if (jgTem && !jg) { jgErro = ''; jgPedir('entrar'); } }
  function jgSoltar() { clearTimeout(jgAbrindoTimer); if (!jgAbrindo) return; jgAbrindo = ''; var d = $('#jg-destaque'); if (d && jg) d.innerHTML = jgDestaque(); }
  function jgUrl(s) { return /^data:image\/(jpeg|png|webp);base64,[A-Za-z0-9+\/=]+$/.test(s || '') ? 'url(' + s + ')' : 'none'; } // só imagem pronta, nada de endereço
  function jgPedir(tipo, x) { enviar(Object.assign({ tipo: 'jogos', pedido: tipo }, x || {})); }
  function jgFundo(j) { // a arte larga vem à parte, uma vez; enquanto não chega, a capa
    if (!j) return 'none'; var a = jgArtes[j.id]; if (!a && !jgPediuArte[j.id]) { jgPediuArte[j.id] = 1; jgPedir('arte', { jogo: j.id }); }
    return jgUrl(a || j.capa);
  }
  function jgQuando(iso) { // "jogou hoje", "jogou ontem", "jogou em 18/12"
    if (!iso) return ''; var d = new Date(iso), h = new Date(); d.setHours(0, 0, 0, 0); h.setHours(0, 0, 0, 0); var n = Math.round((h - d) / 864e5);
    return n <= 0 ? 'jogou hoje' : n === 1 ? 'jogou ontem' : 'jogou em ' + dois(d.getDate()) + '/' + dois(d.getMonth() + 1) + (d.getFullYear() !== h.getFullYear() ? '/' + d.getFullYear() : '');
  }
  function jgHa() { var m = jg && jg.jogandoDesde ? Math.max(0, Math.floor((Date.now() - new Date(jg.jogandoDesde)) / 6e4)) : 0; return m < 60 ? Math.max(1, m) + ' min' : Math.floor(m / 60) + ' h' + (m % 60 ? ' ' + m % 60 + ' min' : ''); }
  function jgHoras(j) { return j.horas >= 1 ? Math.round(j.horas) + ' h' : j.horas ? Math.round(j.horas * 60) + ' min' : ''; }
  function jgEscolhido() { return jg && (jg.recentes.filter(function (x) { return x.id === jgFoco; })[0] || jg.jogando || jg.recentes[0]); }
  function jgCor() { // o painel pega a cor do jogo, como já faz com a capa da música
    var j = aberta && config.aba === 'jogos' && jgEscolhido(), h = document.documentElement;
    if (!j || !j.capa || visual() !== 'musica') { if (h.classList.contains('cor-jogo')) { h.classList.remove('cor-jogo'); pintarVisualMusica(); } return; }
    var im = new Image(); im.onload = function () {
      var c = document.createElement('canvas'), x = c.getContext('2d'); c.width = c.height = 24; x.drawImage(im, 0, 0, 24, 24);
      var l = coresPrincipais(x.getImageData(0, 0, 24, 24).data); if (!l.length || config.aba !== 'jogos') return;
      var a = escurecer(avivar(l[1] || l[0]), .108), b = escurecer(avivar(l[0]), .05), d = b.map(function (v) { return Math.round(v * .42); });
      clearTimeout(visualSomeTimer); h.classList.add('com-capa', 'cor-jogo'); h.style.setProperty('--mc1', 'rgb(' + a + ')'); h.style.setProperty('--mc2', 'rgb(' + b + ')'); h.style.setProperty('--mc3', 'rgb(' + d + ')');
    }; im.src = j.capa;
  }
  function jgBotoes(j) {
    var joga = jg.jogando && jg.jogando.id === j.id;
    if (joga) return '<button class="botao principal" data-jg="voltar">' + svg('tocar', 16, true) + 'Voltar ao jogo</button><button class="botao jg-claro' + (jgCerteza ? ' perigo' : '') + '" data-jg="parar" data-id="' + esc(j.id) + '"' + (jgAbrindo === j.id ? ' disabled' : '') + '>' + (jgAbrindo === j.id ? 'Fechando…' : jgCerteza ? 'Fechar mesmo?' : 'Fechar o jogo') + '</button>';
    // já está baixando: o botão mostra quanto, em vez de oferecer instalar de novo
    var bx = !j.instalado && jg.downloads.filter(function (d) { return d.estado !== 'erro' && (d.id === j.id || norm(d.nome) === norm(j.nome)); })[0];
    if (bx) return '<button class="botao jg-claro" disabled>' + (bx.estado === 'baixando' ? 'Baixando ' : '') + '<span data-jg-baixa="' + esc(bx.id) + '">' + esc(jgBaixa(bx)) + '</span></button>';
    return '<button class="botao principal" data-jg="' + (j.instalado ? 'jogar' : 'instalar') + '" data-id="' + esc(j.id) + '"' + (jgAbrindo === j.id ? ' disabled' : '') + '>' + (jgAbrindo === j.id ? 'Abrindo…' : j.instalado ? svg('tocar', 16, true) + 'Jogar' : 'Instalar') + '</button>';
  }
  function jgDestaque() {
    var j = jgEscolhido(), joga = jg.jogando && jg.jogando.id === j.id;
    return '<div class="jg-txt"><b class="jg-nome">' + esc(j.nome) + '</b><span class="jg-meta">' + (joga ? 'Jogando há ' + jgHa() : [jgHoras(j), jgQuando(j.ultima)].filter(Boolean).join(', ').replace(/^j/, 'J')) + '</span><div class="jg-bts">' + jgBotoes(j) + '</div></div>';
  }
  function telaJogos() {
    if (!jg) return '<div class="em-breve">' + (jgErro ? '<b style="font-size:16px">' + esc(jgErro) + '</b><button class="botao principal" data-jg="entrar">Tentar de novo</button>' : '<span class="fraco">Chamando o ' + esc(jgNome) + '…</span>') + '</div>';
    var j = jgEscolhido(), selos = '';
    if (!j) return '<div class="em-breve"><b style="font-size:16px">Nenhum jogo ainda</b><button class="botao principal" data-jg="tela" data-tela="inicio">Abrir o ' + esc(jgNome) + '</button></div>';
    if (jg.gratisNovos) selos += '<button class="jg-selo" data-jg="tela" data-tela="gratis">' + svg('presente', 15, true) + jg.gratisNovos + (jg.gratisNovos === 1 ? ' jogo grátis' : ' jogos grátis') + '</button>';
    if (jg.desejosNoPreco) selos += '<button class="jg-selo" data-jg="tela" data-tela="loja">' + svg('coracao', 15, true) + jg.desejosNoPreco + (jg.desejosNoPreco === 1 ? ' desejo no preço' : ' desejos no preço') + '</button>';
    return '<div class="jg"><div class="jg-cima"><div class="jg-heroi" id="jg-heroi" style="background-image:' + jgFundo(j) + '"><div class="jg-veu"></div><div class="jg-selos">' + selos + '<button class="jg-selo" data-jg="tela" data-tela="inicio">' + svg('jogos', 15, true) + 'Abrir o ' + esc(jgNome) + '</button></div><div id="jg-destaque">' + jgDestaque() + '</div></div>' + jgFila() + '</div>' +
      '<div class="jg-fila">' + jg.recentes.map(function (x) { return '<button class="jg-capa' + (x.id === j.id ? ' on' : '') + '" data-jg="capa" data-id="' + esc(x.id) + '" aria-label="' + esc(x.nome) + '" aria-pressed="' + (x.id === j.id) + '" style="background-image:' + jgUrl(x.capa) + '">' + (x.capa ? '' : '<span>' + esc(x.nome) + '</span>') + '</button>'; }).join('') + '</div></div>';
  }
  // O que está baixando e a fila, ao lado do jogo. Sem download, o jogo ocupa tudo.
  function jgFila() {
    if (!jg.downloads.length) return '';
    return '<div class="card jg-down"><button class="jg-dt" data-jg="tela" data-tela="downloads" aria-label="Abrir os downloads no ' + esc(jgNome) + '">Downloads' + svg('dir', 14) + '</button><div class="rola">' + jg.downloads.map(function (d) {
      var anda = d.estado === 'baixando' || d.estado === 'pausado';
      return '<div class="jg-item"><span class="jg-mini" style="background-image:' + jgUrl(d.capa) + '">' + (d.capa ? '' : svg('jogos', 18, true)) + '</span><div class="jg-bx"><b class="reticencias">' + esc(d.nome) + '</b>' + (anda ? '<div class="barrinha"><i data-jg-barra="' + esc(d.id) + '" style="width:' + d.porcento + '%"></i></div>' : '') + '<span class="fraco" data-jg-baixa="' + esc(d.id) + '">' + jgBaixa(d) + '</span></div>' +
        (anda && d.pausa ? '<button class="redondo" data-jg="pausa" data-id="' + esc(d.id) + '" aria-label="' + (d.estado === 'pausado' ? 'Continuar' : 'Pausar') + '" data-dica="' + (d.estado === 'pausado' ? 'Continuar' : 'Pausar') + '">' + svg(d.estado === 'pausado' ? 'tocar' : 'pausar', 15, true) + '</button>' : '') + '</div>';
    }).join('') + '</div></div>';
  }
  function jgBaixa(d) { return d.estado === 'fila' ? 'Na fila' : d.estado === 'instalando' ? 'Instalando…' : d.estado === 'erro' ? 'Parou. Veja no ' + jgNome : d.estado === 'pausado' ? 'Pausado em ' + Math.floor(d.porcento) + '%' : Math.floor(d.porcento) + '%' + (d.velocidade > 1e5 ? ', ' + (d.velocidade / 1048576).toFixed(d.velocidade < 1e7 ? 1 : 0).replace('.', ',') + ' MB/s' : ''); }
  function jgFocar(id) {
    if (jgFoco === id && jgEscolhido().id === id) return; jgFoco = id; var j = jgEscolhido();
    document.querySelectorAll('.jg-capa').forEach(function (b) { b.classList.toggle('on', b.dataset.id === j.id); b.setAttribute('aria-pressed', b.dataset.id === j.id); });
    var h = $('#jg-heroi'); if (h) { h.style.backgroundImage = jgFundo(j); $('#jg-destaque').innerHTML = jgDestaque(); } jgCor();
  }
  // A peça da pílula (Ajustes > Ilha > Peças): só existe com um jogo aberto ou baixando agora
  function jgPilula() {
    var g = $('#pilula-jogo'), j = jg && jg.jogando, d = !j && jg && jg.downloads.filter(function (y) { return y.estado === 'baixando' || y.estado === 'instalando'; })[0], x = j || d, antes = g.hidden + g.className + g.textContent.length;
    g.hidden = !x;
    if (x) {
      var ch = (j ? 'j' : 'd') + x.id + (x.capa ? 1 : 0); if (g.dataset.ch !== ch) { g.dataset.ch = ch; g.innerHTML = '<span class="pj-anel"><i style="background-image:' + jgUrl(x.capa) + '">' + (x.capa ? '' : svg('jogos', 17, true)) + '</i></span><b></b>'; g.dataset.dica = x.nome; g.setAttribute('aria-label', (j ? 'Voltar ao jogo ' : 'Baixando ') + x.nome); }
      g.classList.toggle('baixando', !j); g.style.setProperty('--p', j ? 0 : d.porcento); g.querySelector('b').textContent = j ? jgHa() : Math.floor(d.porcento) + '%';
    }
    if (antes !== g.hidden + g.className + g.textContent.length) ajustarPilula();
  }
  $('#pilula-jogo').addEventListener('click', function (e) { e.stopPropagation(); if (jg && jg.jogando) jgPedir('voltar'); else if (aberta && config.aba === 'jogos') fechar(); else if (aberta) $('[data-aba="jogos"]') && $('[data-aba="jogos"]').click(); else abrir('jogos'); });
  conteudo.addEventListener('click', function (e) {
    var b = e.target.closest('[data-jg]'); if (jgCerteza && (!b || b.dataset.jg !== 'parar')) { jgCerteza = false; if (jg && $('#jg-destaque')) $('#jg-destaque').innerHTML = jgDestaque(); }
    if (!b || b.disabled) return; var a = b.dataset.jg, id = b.dataset.id;
    if (a === 'capa') return jgFocar(id); // clicar só mostra; quem abre é o botão Jogar
    if (a === 'entrar') { jgEntrar(); return desenharConteudo(); }
    if (a === 'tela') return jgPedir('abrir', { tela: b.dataset.tela });
    if (a === 'voltar') return jgPedir('voltar');
    if (a === 'pausa') { var d = jg.downloads.filter(function (x) { return x.id === id; })[0]; b.disabled = true; return jgPedir('download', { jogo: id, acao: d && d.estado === 'pausado' ? 'continuar' : 'pausar' }); }
    if (a === 'parar' && !jgCerteza) { jgCerteza = true; $('#jg-destaque').innerHTML = jgDestaque(); return; }
    jgCerteza = false; jgAbrir(a, id); $('#jg-destaque').innerHTML = jgDestaque();
  });
  // Jogar, instalar ou fechar: o botão responde na hora e se solta sozinho se nada acontecer
  function jgAbrir(tipo, id) { jgAbrindo = id; clearTimeout(jgAbrindoTimer); jgAbrindoTimer = setTimeout(jgSoltar, tipo === 'jogar' ? 120000 : 15000); jgPedir(tipo, { jogo: id }); }
  function jgReceber(e) {
    var tinha = jgTem, antes = jg, r = e.resumo; jgTem = !!e.instalado; jgNome = e.nome || 'Covil'; jg = r ? Object.assign({ recentes: [], downloads: [], gratisNovos: 0, desejosNoPreco: 0 }, r) : null;
    if (jg) { jgErro = ''; Object.keys(jgPediuArte).forEach(function (k) { if (!jgArtes[k]) delete jgPediuArte[k]; }); } else { jgAbrindo = ''; if (antes) jgErro = 'O ' + jgNome + ' foi fechado'; }
    if (tinha !== jgTem) { if (aberta) { if (!jgTem && config.aba === 'jogos') { config.aba = 'inicio'; desenharConteudo(); } desenharAbas(); } }
    jgPilula(); var abriu = jg && jg.jogando && !(antes && antes.jogando && antes.jogando.id === jg.jogando.id);
    if (jg && jgAbrindo && (abriu || antes && antes.jogando && !jg.jogando)) { jgSoltar(); if (abriu && aberta) return fechar(); } // abriu daqui: a ilha sai da frente
    if (!(aberta && config.aba === 'jogos')) return;
    var cara = function (x) { return x && JSON.stringify([x.jogando && x.jogando.id, x.gratisNovos, x.desejosNoPreco, x.downloads.map(function (y) { return [y.id, y.estado, !!y.capa]; }), x.recentes.map(function (y) { return [y.id, y.instalado, y.horas, !!y.capa]; })]); };
    if (antes && jg && cara(antes) === cara(jg)) { jgNumeros(); jgFundoNovo(); } else desenharConteudo();
  }
  function jgFundoNovo() { var h = $('#jg-heroi'), j = jgEscolhido(); if (h && j) h.style.backgroundImage = jgFundo(j); }
  function jgNumeros() { // só os números andam: a tela não é refeita
    jg.downloads.forEach(function (d) { conteudo.querySelectorAll('[data-jg-barra]').forEach(function (b) { if (b.dataset.jgBarra === d.id) b.style.width = d.porcento + '%'; }); conteudo.querySelectorAll('[data-jg-baixa]').forEach(function (t) { if (t.dataset.jgBaixa === d.id) t.textContent = jgBaixa(d); }); });
  }
  function jgBaixando(l) { // a cada segundo, sem as capas
    if (!jg || !Array.isArray(l)) return; var capas = {}, antes = jg.downloads.map(function (x) { capas[x.id] = x.capa; return x.id + x.estado; }).join();
    jg.downloads = l.map(function (x) { return Object.assign({}, x, { capa: capas[x.id] || '' }); }); jgPilula(); if (!(aberta && config.aba === 'jogos')) return;
    if (antes === jg.downloads.map(function (x) { return x.id + x.estado; }).join()) jgNumeros(); else desenharConteudo();
  }
  function jgFalhou(e) {
    jgSoltar(); if (e.pedido === 'entrar') { if (!jg) { jgErro = e.texto; if (aberta && config.aba === 'jogos') desenharConteudo(); } return; }
    if (!aberta) abrir('jogos'); aviso(e.texto); if (e.pedido === 'download' && config.aba === 'jogos') desenharConteudo();
  }
  // Pesquisa (tecla Windows): os recentes na hora, a biblioteca inteira logo depois. Não abre o Covil por causa de uma pesquisa
  function jgProcurar(b) {
    if (!b || !jgTem || !jg) return []; var l = jg.recentes.slice(); if (jgAchados.q === b) jgAchados.l.forEach(function (x) { if (!l.some(function (y) { return y.id === x.id; })) l.push(x); });
    return l.map(function (j) { return { j: j, p: pontos(j.nome, b) }; }).filter(function (x) { return x.p; }).sort(function (x, y) { return y.p - x.p || y.j.instalado - x.j.instalado; }).slice(0, 3);
  }
  setInterval(function () { if (jg && jg.jogando) { jgPilula(); var m = $('.jg-meta'); if (m && jgEscolhido().id === jg.jogando.id) m.textContent = 'Jogando há ' + jgHa(); } }, 20000);

  // ---------- chamadas do programa

  // Assistentes: estados separados por provedor. Cartões vêm do processo nativo,
  // nunca de texto interpretado como uma permissão; são sincronizados em todas as ilhas.
  function astVazio() { return { estado: null, msgs: [], ocupado: false, aberta: null, texto: '', uso: null, usoPedido: 0, erroLogin: '', esperando: false, externoTexto: '', externa: null, externaPedida: false, externaOcupada: false, progressoInstalacao: '' }; }
  var asts = { claude: astVazio(), chatgpt: astVazio() }, astIa = 'claude', ast = asts.claude;
  var interacoesCartoes = [], interacoesRev = -1, interacoesRascunhos = Object.create(null), interacoesOcultos = Object.create(null);
  function astNome(ia) { return ia === 'chatgpt' ? 'ChatGPT' : 'Claude'; }
  function astHtmlMsg(m) {
    if (m.q === 'eu') return '<div class="as-msg as-eu">' + esc(m.t) + '</div>';
    if (m.q === 'ele') return '<div class="as-msg as-ele">' + astFormatar(m.t) + '</div>';
    if (m.q === 'passo') return '<div class="as-passo' + (m.feito ? ' feito' : '') + (m.erro ? ' erro' : '') + '">' + svg(m.feito ? (m.erro ? 'x' : 'ok') : 'girar', 13) + '<span>' + esc(m.t) + '</span></div>';
    if (m.q === 'erro') return '<div class="as-erro">' + esc(m.t) + '</div>';
    if (m.q === 'desfazer') return '<div class="as-desfazer">' + svg('ok', 13) + '<span>' + esc(m.t) + '</span>' + (m.feito ? '<span class="fraco">' + esc(m.feito) + '</span>' : '<button class="botao" data-as-desfazer="' + esc(m.id) + '">' + svg('girar', 14) + 'Desfazer</button>') + '</div>';
    return '';
  }
  // Só aparece cartão com botões quando há algo vivo para responder ou permitir; terminou ou expirou, some.
  function interacoesPendentes() { return (interacoesCartoes || []).filter(function(c) { return c.estado === 'pendente' && c.origem !== 'externa'; }); }
  function interacaoRascunho(c, q) {
    var cR = interacoesRascunhos[c.id] || (interacoesRascunhos[c.id] = Object.create(null));
    return cR[q.id] || (cR[q.id] = { escolhas: [], texto: '' });
  }
  // pergunta única de uma escolha: um clique na opção já responde
  function interacaoDireta(c) { var qs = c.perguntas || []; return qs.length === 1 && !qs[0].multipla; }
  // Pedido de fora (Claude Code/Codex): mostra o comando e a pasta em vez do texto cru. Se houver qualquer
  // campo que a gente não conhece, mostra tudo como veio: nada pode ficar escondido de quem vai permitir.
  function interacaoDetalhe(c) {
    var d = c.detalhe || ''; if (c.origem !== 'integracao') return { texto: d, codigo: '' };
    var ls = d.split('\n').filter(function (x) { return !/^Sessão: /.test(x); });
    var pasta = ls.filter(function (x) { return /^Projeto: /.test(x); })[0], resto = ls.filter(function (x) { return x !== pasta; }).join('\n');
    pasta = pasta && pasta !== 'Projeto: ' ? 'Pasta: ' + pasta.slice(9) : '';
    try {
      var j = JSON.parse(resto);
      if (typeof j.command === 'string' && Object.keys(j).every(function (k) { return ['command', 'description', 'timeout'].indexOf(k) >= 0; }))
        return { texto: [typeof j.description === 'string' ? j.description : '', pasta].filter(Boolean).join('\n'), codigo: j.command, comando: true };
    } catch (x) { }
    return { texto: pasta, codigo: resto };
  }
  function interacaoHtml(c, cabe) {
    var qs = c.perguntas || [], direta = interacaoDireta(c), b = '', nome = astNome(c.ia), d = interacaoDetalhe(c);
    if (cabe) {
      var oque = qs.length ? (qs.length === 1 ? qs[0].texto : 'São ' + qs.length + ' perguntas.') : c.origem === 'integracao' ? (d.comando ? 'Rodar um comando no PC' : 'Quer usar: ' + c.titulo.split(' · ').slice(1).join(' · ')) : c.titulo;
      b += '<div class="inter-cab toast-corpo"><span class="n-ic app inter-ic ia-' + esc(c.ia) + '">' + svg(c.ia === 'chatgpt' ? 'msg' : 'claude', 23, true) + '</span><span class="n-txt"><b>' + esc(nome) + (qs.length ? ' quer saber' : ' pede permissão') + '</b><span class="inter-oque">' + esc(oque) + '</span></span></div>';
    } else b += '<b class="as-pede-t">' + svg(c.perigo ? 'cadeado' : qs.length ? 'msg' : 'claude', 16) + esc(c.titulo) + '</b>';
    if (d.texto) b += '<span class="as-pede-d">' + esc(d.texto) + '</span>';
    if (d.codigo) b += '<code class="inter-cod">' + esc(d.codigo) + '</code>';
    b += (c.itens || []).map(function(x) { return '<div class="as-item"><b>' + esc(x.texto) + '</b>' + (x.sub ? '<small>' + esc(x.sub) + '</small>' : '') + (x.nomes ? '<span>' + esc(x.nomes) + '</span>' : '') + '</div>'; }).join('');
    if (c.estado !== 'pendente') return b; // encerrado: nunca mostra botão de permitir
    qs.forEach(function(q) {
      var r = interacaoRascunho(c, q);
      b += '<div class="inter-q" role="group" aria-label="' + esc(q.texto) + '" data-inter-q="' + esc(q.id) + '">' + (cabe && qs.length === 1 ? '' : '<b class="inter-t">' + esc(q.texto) + '</b>');
      (q.opcoes || []).forEach(function(op) {
        b += '<button type="button" class="inter-op" data-inter-op="' + esc(op.label) + '"' + (direta ? '' : ' aria-pressed="' + (r.escolhas.indexOf(op.label) >= 0) + '"') + '><b>' + esc(op.label) + '</b>' + (op.description ? '<small>' + esc(op.description) + '</small>' : '') + '</button>';
      });
      if (q.livre) b += '<div class="inter-esc"><textarea rows="1" maxlength="4000" data-inter-texto aria-label="Sua resposta" placeholder="' + ((q.opcoes || []).length ? 'Ou escreva outra resposta' : 'Escreva sua resposta') + '">' + esc(r.texto) + '</textarea>' + (direta ? '<button class="botao principal" data-inter-sim>Enviar</button>' : '') + '</div>';
      b += '</div>';
    });
    if (direta) return b + '<button class="inter-nao" data-inter-nao>Não responder</button>';
    return b + '<div class="as-botoes"><button class="botao principal" data-inter-sim>' + (qs.length ? 'Responder' : 'Permitir') + '</button><button class="botao" data-inter-nao>' + (qs.length ? 'Não responder' : 'Negar') + '</button></div>';
  }
  function interacaoCard(c, cabe) { return '<div class="' + (cabe ? 'notif inter-card' : 'as-pede inter-card') + (c.perigo ? ' perigo' : '') + '" data-inter-id="' + esc(c.id) + '">' + interacaoHtml(c, cabe) + '</div>'; }
  function interacoesDesenharSino() {
    var el = $('#notifs-interacoes'); if (!el) return;
    var lista = interacoesPendentes(), assinatura = lista.map(function(c){return c.id + ':' + c.estado;}).join('|');
    if (el.dataset.assinatura === assinatura) return;
    el.dataset.assinatura = assinatura;
    el.innerHTML = lista.map(function(c){return interacaoCard(c, true);}).join('');
    el.hidden = !lista.length;
    if (notificando) { notifsDesenhadas = ''; desenharNotifs(); alturaNotifs(); medirEnviar(); }
  }
  function interacoesReceber(d) {
    if (!d || d.revisao < interacoesRev) return;
    interacoesRev = d.revisao; interacoesCartoes = d.cartoes || [];
    Object.keys(interacoesRascunhos).forEach(function(id) { if (!interacoesCartoes.some(function(c){return c.id === id;})) delete interacoesRascunhos[id]; });
    interacoesDesenharSino(); desenharSino(); astAtualizarFixa(); astDesenharCartoes();
  }
  function astDesenharCartoes() {
    var el = $('#as-interacoes'); if (!el) return;
    var lista = interacoesPendentes().filter(function(c){return c.ia === astIa && c.origem === 'ilhota';});
    var assinatura = lista.map(function(c){return c.id + ':' + c.estado;}).join('|');
    if (el.dataset.assinatura === assinatura) return;
    el.dataset.assinatura = assinatura;
    el.innerHTML = lista.map(function(c){return interacaoCard(c, false);}).join('');
  }
  function astTirarFixa() {
    var p = $('#pede-fixa'); if (p.hidden) return; // quem estava embaixo dele sobe junto (posicionarCaixaBarra)
    p.hidden = true; p.classList.remove('on'); p.dataset.id = ''; medirEnviar();
  }
  function astAtualizarFixa() {
    // Fechar o balão só recolhe a apresentação; a solicitação continua no sino.
    if (aberta || buscando || notificando || bandejando || calendariando || autoEscondida || ilha.classList.contains('escondida') || ilha.classList.contains('barra-recolhendo')) { astTirarFixa(); return; }
    // Apenas pedidos vivos da ponte/MCP ou da própria Ilhota ficam flutuando.
    // Um aviso observado no Windows nunca monopoliza os próximos balões.
    var c = interacoesPendentes().find(function(x) { return !interacoesOcultos[x.id]; });
    if (!c) { astTirarFixa(); if (typeof retomarToastGuardado === 'function') retomarToastGuardado(); return; }
    var p = $('#pede-fixa');
    if (p.dataset.id !== c.id || p.hidden) {
      p.dataset.id = c.id;
      p.innerHTML = '<div data-inter-id="' + esc(c.id) + '" class="inter-fixa-corpo"><button class="toast-x inter-fechar" data-inter-recolher title="Ver depois no sino" aria-label="Ver depois no sino">' + svg('x', 14) + '</button>' + interacaoHtml(c, true) + (c.origem === 'ilhota' ? '<button class="pf-abrir" data-inter-conversa>Abrir conversa ' + svg('dir', 12) + '</button>' : '') + '</div>';
      p.classList.toggle('perigo', !!c.perigo); p.hidden = false; p.classList.add('on');
    }
    // A mesma largura e raio do aviso comum, com rolagem para pedidos longos.
    var barra = formato() === 'barra';
    if (avisando && !barra) tirarToast(true);
    var i = ilha.getBoundingClientRect(), cima = paraCima();
    var espaco = cima ? i.top - 16 : window.innerHeight - i.bottom - 16;
    p.style.maxHeight = Math.max(80, Math.min(650, espaco)) + 'px';
    var w = p.offsetWidth, h = p.offsetHeight, meio = i.left + i.width/2;
    // Barra completa: embaixo do sino, como os outros avisos
    var s = barra && $('#sino'); if (s && !s.classList.contains('peca-off') && s.offsetWidth) { var rs = s.getBoundingClientRect(); meio = rs.left + rs.width/2; }
    var cx = Math.max(w/2 + 8, Math.min(window.innerWidth - w/2 - 8, meio));
    p.style.left = cx + 'px';
    p.style.top = Math.max(8, Math.min(window.innerHeight - h - 8, cima ? i.top - h - 8 : i.bottom + 8)) + 'px';
    enviar({ tipo: 'topo' }); requestAnimationFrame(function(){ if (!p.hidden) medirEnviar(); });
  }
  function astFormatar(t) { return esc(t).replace(/\*\*([^*]+)\*\*/g, '<b>$1</b>').replace(/\n/g, '<br>'); }
  function telaAssistente() {
    var e = ast.estado, nome = astNome(astIa), programa = astIa === 'claude' ? 'Claude Code' : 'Codex';
    var u = ast.uso, barra = function(rot, w) {
      if (!w || w.usado == null || !Number.isFinite(Number(w.usado))) return '';
      var p = Math.round(Math.min(100, Math.max(0, +w.usado))), v = w.volta ? new Date(w.volta) : null;
      if (w.minutos) rot = w.minutos >= 10080 && w.minutos % 10080 === 0 ? (w.minutos === 10080 ? 'Semana' : w.minutos/10080 + ' semanas') : w.minutos >= 60 && w.minutos % 60 === 0 ? w.minutos/60 + ' horas' : w.minutos + ' min';
      var volta = v && !isNaN(+v) ? (v.toDateString() === new Date().toDateString() ? 'volta às ' + hhmm(v) : 'volta ' + v.toLocaleDateString('pt-BR', {weekday:'short'}).replace('.', '') + ' ' + hhmm(v)) : '';
      return '<div class="as-uso"><span>' + rot + '</span><i><b style="width:' + p + '%"' + (p >= 90 ? ' class="alto"' : '') + '></b></i><span>' + p + '%</span><small>' + esc(volta) + '</small></div>';
    };
    var barras = u ? barra('5 horas', u.cinco) + barra('Semana', u.semana) : '';
    var topo = '<div class="as-topo"><div class="segs as-ia">' + ['claude','chatgpt'].map(function(ia){return '<button data-as-ia="' + ia + '"' + (ia === astIa ? ' class="ativa"' : '') + '>' + esc(astNome(ia)) + (asts[ia].ocupado ? ' ·' : '') + '</button>';}).join('') + '</div><span style="flex:1"></span>' +
      (e && e.logado && ast.msgs.length ? '<button class="cal-btn texto" data-as-nova>' + svg('mais',14) + 'Nova conversa</button>' : '') + '</div>' +
      (e && e.logado ? (barras ? '<div class="as-usos">' + barras + '</div>' : '<small class="fraco">Limites de uso indisponíveis por enquanto</small>') : '');
    var erro = ast.erroLogin || (e && e.erro) || '';
    if (erro) topo += '<div class="as-erro">' + esc(erro) + '</div>';
    if (!e) return topo + '<div class="as-vazio"><b>Conferindo ' + nome + '…</b></div>';
    if (e.instalando) return topo + '<div class="as-vazio">' + svg('girar',30) + '<b>' + esc(ast.progressoInstalacao || ('Instalando ' + programa + '…')) + '</b><span class="fraco">A instalação oficial está rodando em segundo plano.</span></div>';
    if (!e.instalado) return topo + '<div class="as-vazio"><b>Falta o ' + programa + ' no PC</b><span class="fraco">Instale o programa oficial para usar sua conta na Ilhota.' + (astIa === 'chatgpt' ? ' Download de aproximadamente 207 MB.' : '') + '</span><button class="botao principal" data-as-instalar>Instalar agora</button></div>';
    if (e.entrando) return topo + '<div class="as-vazio"><b>Termine de entrar no navegador</b><span class="fraco">Autorize na página oficial. A Ilhota não recebe sua senha.</span>' + (astIa === 'claude' ? '<button class="botao" data-as-reabrir-login>Reabrir página de login</button><form id="as-login-codigo" class="as-caixa"><input type="password" id="as-codigo" autocomplete="off" placeholder="Código, se a página solicitar" aria-label="Código de login exibido pelo Claude"><button class="botao">Enviar código</button></form>' : '') + '<button class="botao" data-as-cancelar-login>Cancelar</button>' + '</div>';
    if (!e.logado) return topo + '<div class="as-vazio"><b>Entre na sua conta ' + nome + '</b><span class="fraco">Inicie o login aqui e autorize na página oficial, sem abrir o terminal.</span><button class="botao principal" data-as-entrar>' + svg('pessoa',15) + 'Entrar</button><button class="botao" data-as-rever>Conferir login</button>' + (e.erro ? '<button class="botao" data-as-instalar>Reparar instalação</button>' : '') + '</div>';
    var lista = ast.msgs.length ? ast.msgs.map(astHtmlMsg).join('') :
      '<div class="as-vazio pequeno"><b>Oi!</b><span class="fraco">Posso achar e organizar arquivos, abrir apps, guardar na Prateleira, ver sua agenda e a música.</span><div class="as-ideias">' + ['Organize minha área de trabalho','O que eu tenho hoje?','Ache meus PDFs mais recentes'].map(function(t){return '<button class="as-ideia" data-as-ideia="' + esc(t) + '">' + esc(t) + '</button>';}).join('') + '</div></div>';
    return topo + '<div class="as-conversa rolagem" id="as-conversa">' + lista + '<div id="as-interacoes"></div>' + (ast.ocupado && !ast.aberta ? '<div class="as-pensando"><i></i><i></i><i></i></div>' : '') + '</div>' +
      '<form class="as-caixa" id="as-form"><input id="as-texto" autocomplete="off" placeholder="Peça qualquer coisa: organize, ache, abra…" value="' + esc(ast.texto) + '"' + (ast.ocupado || ast.esperando ? ' disabled' : '') + '>' +
      (ast.ocupado || ast.esperando ? '<button type="button" class="as-enviar parar" data-as-parar aria-label="Parar">' + svg('pausar',16,true) + '</button>' : '<button class="as-enviar" aria-label="Enviar">' + svg('cima',16) + '</button>') + '</form>';
  }
  function astIntegracoesHtml() {
    return ['claude','chatgpt'].map(function(ia) {
      var a = asts[ia], e = a.externa, ligada = !!(e && e.ligada), disponivel = e && (e.instalada || ligada);
      var status = a.externaOcupada ? 'Configurando…' : !e ? 'Conferindo…' : !disponivel ? 'Instale em Assistente' : '';
      return '<div class="as-config-linha"><button class="linha-chave" role="switch" aria-checked="' + ligada + '" data-as-externo="' + (ligada ? '0' : '1') + '" data-as-provedor="' + ia + '"' + (!disponivel || a.externaOcupada ? ' disabled' : '') + '><span class="lc-rotulo"><span>' + astNome(ia) + '</span>' + (status ? '<small class="fraco">' + status + '</small>' : '') + '</span><i class="chave' + (ligada ? ' ligada' : '') + '"></i></button>' + (a.externoTexto ? '<small class="fraco as-config-msg">' + esc(a.externoTexto) + '</small>' : '') + '</div>';
    }).join('');
  }
  function astAtualizarAjustes() {
    var el = $('#as-integracoes-ajustes'); if (el) el.innerHTML = astIntegracoesHtml();
  }
  function astLigarAjustes() {
    if (!$('#as-integracoes-ajustes')) return;
    ['claude','chatgpt'].forEach(function(ia) {
      var a = asts[ia]; if (a.externaPedida) return;
      a.externaPedida = true; astComando('assistenteExternoEstado', null, ia);
    });
  }
  function astComando(tipo, dados, ia) { enviar(Object.assign({tipo: tipo, ia: ia || astIa}, dados || {})); }
  function astPedirUso(ia) {
    var a = asts[ia]; if (!a.estado || !a.estado.logado || Date.now() - a.usoPedido < 60000) return;
    a.usoPedido = Date.now(); astComando('assistenteUso', null, ia);
  }
  function ligarAssistente() {
    if (ast.estado && ast.estado.logado) astPedirUso(astIa);
    if (!ast.estado) astComando('assistenteEstado');
    astDesenharCartoes();
    var c = $('#as-conversa'); if (c) c.scrollTop = c.scrollHeight;
    var f = $('#as-form'), i = $('#as-texto');
    if (i) i.addEventListener('input', function(){ ast.texto = i.value; });
    if (f) f.addEventListener('submit', function(e){ e.preventDefault(); astEnviar(i.value); });
    var fc = $('#as-login-codigo'); if(fc)fc.addEventListener('submit', function(e){e.preventDefault();var codigo=$('#as-codigo');if(codigo.value.trim())astComando('assistenteCodigoLogin',{codigo:codigo.value});codigo.value='';});
  }
  function astEnviar(t) {
    t = (t || '').trim(); if (!t || ast.ocupado || ast.esperando) return;
    ast.esperando = true; ast.texto = ''; astComando('assistenteEnviar', {texto: t}); astRedesenhar();
  }
  function astRedesenhar() {
    if (aberta && config.aba === 'claude') {
      // Quando uma pergunta está sendo preenchida, não destrua o controle em foco.
      if (document.activeElement && document.activeElement.closest('[data-inter-id]') && ast.ocupado) return;
      var i = $('#as-texto'), foco = i && document.activeElement === i;
      conteudo.innerHTML = '<div class="as-tela">' + telaAssistente() + '</div>'; ligarAssistente();
      if (foco && $('#as-texto')) $('#as-texto').focus();
    }
  }
  function astRosto() { ilha.classList.toggle('ia-pensa', asts.claude.ocupado || asts.chatgpt.ocupado); }
  function astSelecionar(ia) { if (!asts[ia]) return; astIa = ia; ast = asts[ia]; astRedesenhar(); }
  function interacaoDados(alvo) {
    var el = alvo.closest('[data-inter-id]'); if (!el) return null;
    var c = interacoesCartoes.find(function(x){return x.id === el.dataset.interId;});
    return c ? {c:c, el:el} : null;
  }
  document.addEventListener('input', function(e) {
    var t = e.target, d = interacaoDados(t), qEl = t.closest('[data-inter-q]'); if (!d || !qEl) return;
    var q = (d.c.perguntas || []).find(function(x){return x.id === qEl.dataset.interQ;}); if (!q) return;
    var r = interacaoRascunho(d.c, q);
    if (t.matches('[data-inter-texto]')) {r.texto=t.value; if(t.value.trim() && !q.multipla) {r.escolhas=[];qEl.querySelectorAll('[aria-pressed]').forEach(function(x){x.setAttribute('aria-pressed','false');});}}
  });
  // Enter envia a resposta escrita (Shift+Enter pula linha)
  document.addEventListener('keydown', function(e) {
    if (e.key !== 'Enter' || e.shiftKey || e.isComposing || !e.target.matches || !e.target.matches('[data-inter-texto]')) return;
    var d = interacaoDados(e.target); if (!d || !interacaoDireta(d.c)) return;
    e.preventDefault(); if (e.target.value.trim()) interacaoResponder(d, true);
  });
  function interacaoEscolher(d, b) {
    var qEl = b.closest('[data-inter-q]'), q = (d.c.perguntas || []).find(function(x){return x.id === qEl.dataset.interQ;}); if (!q) return;
    var r = interacaoRascunho(d.c, q), v = b.dataset.interOp, tinha = r.escolhas.indexOf(v) >= 0;
    if (interacaoDireta(d.c)) { r.escolhas = [v]; r.texto = ''; interacaoResponder(d, true); return; }
    if (q.multipla) r.escolhas = tinha ? r.escolhas.filter(function(x){return x !== v;}) : r.escolhas.concat(v);
    else { r.escolhas = tinha ? [] : [v]; r.texto = ''; var txt = qEl.querySelector('[data-inter-texto]'); if (txt) txt.value = ''; }
    qEl.querySelectorAll('[data-inter-op]').forEach(function(x){x.setAttribute('aria-pressed', String(r.escolhas.indexOf(x.dataset.interOp) >= 0));});
  }
  function interacaoResponder(d, sim) {
    var c = d.c, respostas = Object.create(null);
    if (sim && (c.perguntas || []).some(function(q){
      var r=interacaoRascunho(c,q), a=r.escolhas.slice(); if(r.texto.trim()) a.push(r.texto.trim());
      respostas[q.id]=a; return !a.length || (!q.multipla && a.length !== 1);
    })) { aviso('Responda a todas as perguntas.'); return; }
    // Não retire nem marque como concedido até a resposta do processo nativo. Só evita o clique em dobro.
    d.el.classList.add('respondendo'); setTimeout(function(){ d.el.classList.remove('respondendo'); }, 1500);
    enviar({tipo:'interacaoResposta',id:c.id,sim:sim,respostas:respostas});
  }
  document.addEventListener('click', function(e) {
    var t = e.target;
    var ib = t.closest('[data-inter-op],[data-inter-sim],[data-inter-nao],[data-inter-recolher],[data-inter-conversa]');
    if (ib) {
      e.stopPropagation(); e.preventDefault();
      var d = interacaoDados(ib); if(!d)return; var c=d.c;
      if (ib.hasAttribute('data-inter-recolher')) { interacoesOcultos[c.id] = true; astAtualizarFixa(); return; }
      if (ib.hasAttribute('data-inter-conversa')) { astSelecionar(c.ia); astTirarFixa(); abrir('claude'); return; }
      if (ib.hasAttribute('data-inter-op')) { interacaoEscolher(d, ib); return; }
      interacaoResponder(d, ib.hasAttribute('data-inter-sim')); return;
    }
    var ext=t.closest('[data-as-externo]');if(ext){
      var provedor=ext.dataset.asProvedor, a=asts[provedor];
      if(!a || ext.disabled || a.externaOcupada)return;
      a.externaOcupada=true; a.externoTexto=''; astAtualizarAjustes();
      astComando('assistenteExterno',{ligar:ext.dataset.asExterno==='1'},provedor);return;
    }
    var sel = t.closest('[data-as-ia]'); if(sel){astSelecionar(sel.dataset.asIa);return;}
    if(t.closest('[data-as-instalar]')) { ast.erroLogin='';ast.progressoInstalacao='';ast.estado={instalando:true}; astRedesenhar(); astComando('assistenteInstalar');return; }
    if(t.closest('[data-as-entrar]')) { ast.erroLogin='';ast.estado={instalado:true,entrando:true}; astRedesenhar(); astComando('assistenteEntrar');return; }
    if(t.closest('[data-as-reabrir-login]')) { astComando('assistenteReabrirLogin');return; }
    if(t.closest('[data-as-cancelar-login]')) { astComando('assistenteCancelarLogin');return; }
    if(t.closest('[data-as-rever]')) { ast.erroLogin='';astComando('assistenteEstado');return; }
    if(t.closest('[data-as-nova]')) { astComando('assistenteNovo');return; }
    if(t.closest('[data-as-parar]')) { astComando('assistenteParar');return; }
    var dz=t.closest('[data-as-desfazer]');if(dz){dz.disabled=true;astComando('assistenteDesfazer',{id:dz.dataset.asDesfazer});return;}
    var ide=t.closest('[data-as-ideia]');if(ide){astEnviar(ide.dataset.asIdeia);return;}
  }, true);
  function astReceber(ia, d, repor) {
    var a = asts[ia];if(!a || !d)return;
    var ult=a.msgs[a.msgs.length-1];
    switch(d.tipo){
      case 'estado': a.estado=d; a.ocupado=!!d.ocupado; a.externa={ligada:!!d.externa, instalada:!!d.instalado}; if(!d.instalando)a.progressoInstalacao=''; if(d.instalado && !d.erro)a.erroLogin=''; if(!repor && d.logado){a.erroLogin='';astPedirUso(ia);}break;
      case 'uso': a.uso=d.uso;break;
      case 'instalando':a.estado={instalando:true};a.progressoInstalacao=d.texto || '';break;
      case 'entrando':a.estado={instalado:true,entrando:true};break;
      case 'erroLogin':a.erroLogin=d.texto;break;
      case 'externaEstado':a.externa={ligada:!!d.ligada,instalada:!!d.instalada};a.externaPedida=true;break;
      case 'externa':if(a.estado)a.estado.externa=d.ligada; a.externa={ligada:!!d.ligada,instalada:!!(a.externa && a.externa.instalada)};a.externoTexto=d.texto;a.externaOcupada=false;break;
      case 'nova':a.msgs=[];a.ocupado=false;a.esperando=false;a.aberta=null;break;
      case 'eu':a.msgs.push({q:'eu',t:d.texto});a.ocupado=true;a.esperando=false;a.aberta=null;break;
      case 'pensando':a.ocupado=true;break;
      case 'delta':
        if(a.aberta && ult===a.aberta)a.aberta.t+=d.texto;else{a.aberta={q:'ele',t:d.texto};a.msgs.push(a.aberta);}break;
      case 'mensagemFim': if(!a.aberta && d.texto)a.msgs.push({q:'ele',t:d.texto}); a.aberta=null;break;
      case 'texto':a.msgs.push({q:'ele',t:d.texto});a.aberta=null;break;
      case 'passo':a.aberta=null;a.msgs.push({q:'passo',id:d.id,t:d.texto});break;
      case 'passoFeito':a.msgs.forEach(function(m){if(m.q==='passo'&&m.id===d.id){m.feito=true;m.erro=d.erro;}});break;
      case 'desfazer':a.msgs.push({q:'desfazer',id:d.id,t:d.texto});break;
      case 'desfeito':a.msgs.forEach(function(m){if(m.q==='desfazer'&&m.id===d.id)m.feito=d.texto;});break;
      case 'erro':a.msgs.push({q:'erro',t:d.texto});a.ocupado=false;a.esperando=false;a.aberta=null;break;
      case 'fim':a.ocupado=false;a.esperando=false;a.aberta=null;a.usoPedido=0;if(!repor)astPedirUso(ia);break;
    }
    if(repor)return;
    if(d.tipo==='externaEstado' || d.tipo==='externa' || d.tipo==='estado')astAtualizarAjustes();
    if(d.tipo==='externaEstado' || d.tipo==='externa')return;
    astRosto();
    if(ia===astIa && aberta && config.aba==='claude'){
      if(d.tipo==='delta'&&a.aberta&&a.aberta.t!==d.texto){
        var bs=document.querySelectorAll('#as-conversa .as-ele'), b=bs[bs.length-1];if(b){b.innerHTML=astFormatar(a.aberta.t);return;}
      }
      astRedesenhar();
    }
  }
  function astRepor(eventos) {
    Object.keys(asts).forEach(function(ia){asts[ia]=astVazio();(eventos[ia]||[]).forEach(function(d){astReceber(ia,d,true);});});
    ast=asts[astIa];astRosto();astRedesenhar();astAtualizarAjustes();astLigarAjustes();
  }
  // agenda e clima para o assistente (o C# pergunta à página)
  function astResumo() {
    var hoje = agendaPorDia[chaveDia(new Date())] || [];
    return {
      compromissos_hoje: hoje.map(function (e) { return { titulo: e.titulo, quando: e.dia ? 'dia todo' : hhmm(e.ini) + '–' + hhmm(e.fim), local: e.local || '' }; }),
      clima: tempo ? { cidade: tempo.cidade, agora: tempo.temp + '°, ' + infoTempo(tempo.c, tempo.dia)[1], min: tempo.min, max: tempo.max, chuva: tempo.chuva ? tempo.chuva.p + '% às ' + tempo.chuva.h + 'h' : 'sem chuva prevista nas próximas horas',
        proximos_dias: (tempo.dias || []).slice(0, 5).map(function (x) { return x.d.toLocaleDateString('pt-BR', { weekday: 'short', day: 'numeric' }) + ': ' + x.min + '–' + x.max + '°, chuva ' + x.p + '%'; }) } : null
    };
  }
  window.ilhota = {
    assistente: astReceber,
    assistenteRepor: astRepor,
    interacoes: interacoesReceber,
    saltos: receberSaltos,
    resumoParaAssistente: astResumo,
    flutuantes: function (l) { flutuantes = l || []; desenharFlut(); if (aberta && (config.aba === 'musica' || config.aba === 'whatsapp')) { desenharConteudo(); areaSite(); } },
    letraAberta: function (sim) { var b = $('#mp-letra'); if (b) b.classList.toggle('ligada', !!sim); },
    irPara: function (aba, site) {
      if (aba === 'musica' && site) config.fonteMusica = site; else if (site) config.fonteConversa = site;
      if (aberta) { config.aba = aba; desenharAbas(); desenharConteudo(); pedirDados(); marcarConversaAtualVista(); } else abrir(aba);
    },
    iniciar: function (cfg, i) {
      if (cfg && typeof cfg === 'object') for (var k in cfg) config[k] = cfg[k];
      configCarregada = true;
      info = i || info;
      aplicarVisual();
      if (!relogioLigado) { relogioLigado = true; relogio(); }
      // Reserva o topo: janelas maximizadas começam abaixo da ilha (10 em cima + 44 da pílula + 10 embaixo).
      setTimeout(medirEnviar, 50);
      aplicarModo();
      if (config.teclaWin === false) enviar({ tipo: 'teclaWin', ligada: false });
      if (config.altTab === false) enviar({ tipo: 'altTab', ligada: false });
      enviar({ tipo: 'baloes', so: config.baloes !== 'windows' });
      atualizarVisibilidadeBandeja();
      desenharSino();
    },
    foraDeFoco: function () { if (window.trocas) window.trocas.fora(); dockFecharVol(); fecharMenu(); fecharMiniaturas(); fechar(); },
    janelas: function (l) { janelasAbertas = l || []; desenharApps(); if (aberta && config.aba === 'inicio') desenharAppsInicio(); },
    indice: function (l) { indiceApps = l || []; desenharApps(); /* ícones dos fixados na ilha fechada chegam com o índice */ if (buscando) desenharBusca(); if (aberta && config.aba === 'inicio') { if (escolhendoFixado) desenharConteudo(); else desenharAppsInicio(); } },
    recentes: function (l) { recentes = l || []; if (buscando) desenharBusca(); },
    busca: function () { if (buscando) fecharBusca(); else abrirBusca(); },
    avisos: function (l) { recebeuAvisos(l || []); },
    notificacao: function (a) { mostrarToast(a); },
    wifiResultado: function (r) {
      delete wifiEsperando[r.id];
      if (r.resultado === 'falhou') wifiFalhou[r.id] = 1; else if (r.resultado === 'senha') wifiSenha[r.id] = 1;
      if (aberta && config.aba === 'controles' && wifiAberto) desenharConteudo();
    },
    wifiLista: function (l) { wifiLista = l || { ok: false }; wifiEsperando = {}; if (aberta && config.aba === 'controles' && wifiAberto) desenharConteudo(); },
    btLista: function (l) {
      btLista = l || []; btEsperando = {};
      // aparelho recém-pareado: continua "conectando" enquanto a ilha tenta conectar (até 15 s)
      Object.keys(btAuto).forEach(function (id) {
        var d = btLista.filter(function (x) { return x.id === id; })[0];
        if (Date.now() - btAuto[id] < 15000 && !(d && d.conectado)) btEsperando[id] = 1;
        else { if (d && !d.conectado) btNaoConectou[id] = 1; delete btAuto[id]; }
      }); if (aberta && config.aba === 'controles' && btAberto && btTela === 'lista') desenharConteudo(); },
    btCodigo: function (c) { btCodigoAtual = c; if (aberta && config.aba === 'controles' && btAberto && btTela === 'parear') desenharConteudo(); },
    btNovos: function (r) { var l = Array.isArray(r) ? r : (r && r.lista) || []; btProcurando = !!(r && r.procurando); btNovos = l; if (aberta && config.aba === 'controles' && btAberto && btTela === 'parear') desenharConteudo(); },
    btPareou: function (r) {
      delete btPareando[r.id];
      if (r.ok) {
        // já mostra o aparelho novo na lista, "conectando", sem esperar o Windows
        var novo = (btNovos || []).filter(function (d) { return d.id === r.id; })[0];
        btNovos = (btNovos || []).filter(function (d) { return d.id !== r.id; });
        if (novo) { btLista = (btLista || []).filter(function (d) { return d.nome !== novo.nome; }); btLista.push({ id: novo.id, nome: novo.nome, tipo: novo.tipo, conectado: false }); btEsperando[novo.id] = 1; btAuto[novo.id] = Date.now(); }
        setTimeout(function () { if (btAberto) enviar({ tipo: 'btLista' }); }, 16000);
        trocarCartao(function () { btTela = 'lista'; });
      }
      else { btFalhou[r.id] = 1; if (aberta && config.aba === 'controles' && btAberto && btTela === 'parear') desenharConteudo(); }
    },
    // algum app chega no topo deste monitor (onde a ilha fica)? Só então o "esconder sozinha" esconde
    faixaFalhou: function () { faixaSem = true; if (aberta && config.aba === 'personalizar') manterRolagem(desenharConteudo); },
    coberta: function (b, embaixo) { if (embaixo !== undefined) dockCobrir(!!embaixo); coberta = !!b; if (!modoEsconder()) return; if (coberta) { if (!mouseNaIlha) agendarAutoEsconder(800); } else mostrarAuto(); },
    bandeja: receberBandeja,
    esconder: function (sim) {
      dockFecharVol(); dockEl.classList.toggle('cheia', !!sim); if (!sim) setTimeout(medirDock, 50);
      if (sim) { fechar(); tirarToast(true); astTirarFixa(); ilha.classList.remove('voltando'); ilha.classList.add('escondida'); }
      else {
        ilha.classList.add('voltando'); ilha.classList.remove('escondida');
        setTimeout(function () {
          ilha.classList.remove('voltando'); astAtualizarFixa(); medirEnviar();
          retomarToastGuardado();
        }, 480);
      }
    },
    controles: function (d) { ctrl = d; dockControles(); if (aberta && config.aba === 'inicio') desenharRapidos9(); if (aberta && config.aba === 'controles' && !arrastando) { var y = conteudo.querySelector('.rola') ? conteudo.querySelector('.rola').scrollTop : 0; desenharConteudo(); var r = conteudo.querySelector('.rola'); if (r) r.scrollTop = y; } },
    som: function (s) { if (ctrl && s) { ctrl.som = s; window.ilhota.controles(ctrl); } },
    somApps: function (a) { if (ctrl) { ctrl.apps = a; window.ilhota.controles(ctrl); } },
    pc: function (d) { pcDados = d; if (aberta && config.aba === 'pc' && lzSub() === 'uso') desenharConteudo(); },
    pcPartes: function (l) { pcPartes = l || []; },
    limpeza: lzReceber,
    trocar: function (l, i) { trocaMouse = null; trocar(l, i); }, trocaSel: trocaSel, trocaLinha: trocaLinha,
    traducao: function (r) { if (!r || r.q !== tradPedida) return; trad = r; if (buscando) desenharBusca(); },
    // ---------- 0.9
    copiados: receberCopiados,
    lixeira: function (n) { lixo = +n || 0; dockLixeiraIcone(); if (menuAlvo && menuAlvo.lixo && !$('#menu-ctx').hidden && !lixo) fecharMenu(); },
    arrastando: function (x, y) { $('#dock-lixeira').classList.toggle('alvo', x !== null && sobreLixeira(x, y)); },
    agenda: function (l) {
      agendaBuscando = false; agendaErro = ''; var ev = [];
      (l || []).forEach(function (a, i) { if (a.erro) { agendaErro = a.erro; return; } try { ev = ev.concat(lerIcs(a.texto, CORES_AGENDA[i % CORES_AGENDA.length])); } catch (x) { agendaErro = 'Não consegui ler essa agenda.'; } });
      agendaEventos = ev; indexarAgenda(); if (calendariando) desenharCalendarioCaixa();
      if (aberta && (config.aba === 'inicio' || (config.aba === 'personalizar' && config.secaoAjustes === 'agenda'))) desenharConteudo();
    },
    recebendo: function (sim) {
      recebendo = !!sim; ilha.classList.toggle('recebendo', recebendo);
      if (aberta && config.aba === 'prateleira') { var z = document.querySelector('.solta9'); if (z) z.classList.toggle('recebendo', recebendo); }
    },
    arquivosSoltos: function (l, x, y) {
      $('#dock-lixeira').classList.remove('alvo');
      if (!l || !l.length) return;
      if (x !== undefined && sobreLixeira(x, y)) { enviar({ tipo: 'lixeiraJogar' }); return; }
      // em Ajustes > Lembrete, uma imagem solta vira a imagem do lembrete
      if (aberta && config.aba === 'personalizar' && config.secaoAjustes === 'lembrete' && /\.(png|jpe?g|gif|bmp|webp)$/i.test(l[0].nome)) { enviar({ tipo: 'imagemDoArquivo', caminho: l[0].caminho }); return; }
      if (noDrive()) { copiandoDrive = true; enviar({ tipo: 'pratGuardar', caminhos: l.map(function (a) { return a.caminho; }) }); }
      else { guardarArquivos(l); l.forEach(function (a) { delete arquivosSumiram[a.caminho]; }); }
      config.pratSub = 'arquivos';
      if (aberta) { config.aba = 'prateleira'; desenharAbas(); desenharConteudo(); } else abrir('prateleira');
    },
    prateleira: function (st) {
      prat = st; copiandoDrive = false;
      // primeira vez com o Drive: o que já estava na Prateleira (só o caminho) é copiado para lá
      if (noDrive() && !config.pratMigrou) {
        config.pratMigrou = true;
        var velhos = (config.prateleira || []).map(function (a) { return a.caminho; });
        if (velhos.length) { copiandoDrive = true; enviar({ tipo: 'pratGuardar', caminhos: velhos }); config.prateleira = []; }
        salvar();
      }
      if (aberta && ((config.aba === 'prateleira' && config.pratSub === 'arquivos') || (config.aba === 'personalizar' && config.secaoAjustes === 'prateleira'))) desenharConteudo();
    },
    arquivosExistem: function (ok) {
      arquivosSumiram = {}; (config.prateleira || []).forEach(function (a) { if ((ok || []).indexOf(a.caminho) < 0) arquivosSumiram[a.caminho] = true; });
      if (aberta && config.aba === 'prateleira' && config.pratSub === 'arquivos') desenharConteudo();
    },
    imagemEscolhida: function (u) { var c = lembreteCfg(); c.imagem = u; config.lembrete = c; salvar(); if (aberta && config.aba === 'personalizar') desenharConteudo(); },
    midia: receberMidia,
    spotify: function (d) {
      var antes = sp && sp.conectado;
      var chave = function (x) { return x ? [x.conectado, x.tem, x.titulo, x.artista, x.tocando, x.capa].join('|') : ''; };
      var trocouMusica = !sp || sp.titulo !== d.titulo || sp.artista !== d.artista, mudou = chave(d) !== chave(sp);
      d.recebido = Date.now(); sp = d;
      if (trocouMusica && d.tem) { spFila = null; linhaAntes = -1; if (spAbaDir === 'fila') enviar({ tipo: 'spotifyFila' }); if (spAbaDir === 'letra') pedirLetra(); }
      if (!mudou && aberta && config.aba === 'musica') { tiqueTempo(); return; }
      if (d.conectado && !antes && spListas === null) enviar({ tipo: 'spotifyListas' });
      if (!d.conectado) { spListas = null; spBusca = null; }
      if (aberta && config.aba === 'musica') desenharMantendoBusca();
    },
    spotifyFila: function (l) { spFila = l || []; if (aberta && config.aba === 'musica' && spAbaDir === 'fila') desenharMantendoBusca(); },
    spotifyLetra: function (l) { spLetra = l; linhaAntes = -1; if (aberta && config.aba === 'musica' && spAbaDir === 'letra') { desenharMantendoBusca(); if (sp) marcarLetra(posAgora(sp)); } },
    spotifyListas: function (l) { spListas = l || []; if (aberta && config.aba === 'musica') desenharMantendoBusca(); },
    spotifyBusca: function (r) { if (spTexto.trim() !== r.q) return; spBusca = r; if (aberta && config.aba === 'musica') desenharMantendoBusca(); },
    spotifyConectou: function (ok) { spConectando = false; if (!ok) aviso('Não deu certo. Tente de novo.'); enviar({ tipo: 'spotify' }); },
    aviso: function (t) { aviso(t); },
    ajustes: function (sec) { config.secaoAjustes = sec; abrir('personalizar'); },
    jogos: jgReceber, jogosBaixando: jgBaixando, jogosErro: jgFalhou,
    jogosArte: function (d) { if (!d || !d.jogo || !d.arte) return; jgArtes[d.jogo] = d.arte; var j = jgEscolhido(); if (j && j.id === d.jogo) jgFundoNovo(); },
    jogosBusca: function (b, d) { jgAchados = { q: norm(b), l: d && d.jogos || [] }; if (buscando && norm(q.value.trim()) === jgAchados.q) desenharBusca(); },
    fundoAtras: function (v, pedido) { receberFundo(v, pedido); },
    vidroPronto: function () { if (vidroLigado) document.documentElement.classList.add('vidro-ok'); },
    blurFalhou: function () {
      document.documentElement.classList.remove('vidro-ok');
      info.blurDisponivel = false; atualizarBlurBarra();
      if (aberta && config.aba === 'personalizar') desenharConteudo();
    },
    barraWindows: function (cima, baixo) {
      var k = window.devicePixelRatio || 1; barraWin = { cima: (+cima || 0) / k, baixo: (+baixo || 0) / k };
      aplicarLugar(); aplicarDock(); if (fechadaParada()) setTimeout(medirEnviar, 480);
      if (aberta && config.aba === 'personalizar') atualizarPrevia();
    },
    // a outra ilha (outro monitor) mudou algo: as duas são uma só nos ajustes
    // inteira: veio de outra tela com tudo (o que sumiu de lá some aqui); viva: alguém está arrastando um tamanho lá
    config: function (cfg, inteira, viva) {
      if (viva) { config.dock = cfg.dock; config.modelos = cfg.modelos; aplicarDock(); aplicarPecas(); ajustarPilula(); return; }
      if (inteira && cfg) for (var v in config) if (!(v in cfg)) delete config[v];
      if (cfg && typeof cfg === 'object') for (var k in cfg) config[k] = cfg[k]; atualizarVisibilidadeBandeja(); aplicarVisual(); aplicarModo(); desenharSino(); desenharApps(); /* fixados mudaram em outra ilha */ if (notificando) desenharNotifs(); if (calendariando) { if (formato() !== 'barra' && !dockTem('relogio')) fecharCalendario(); else desenharCalendarioCaixa(); } if (aberta) { desenharAbas(); desenharConteudo(); } },
    ponteiro: function (x, y) { if (x === null || x === undefined) { ultimoPonteiro = null; dockPonteiro(null); soltarOlhos(); if (ilha.classList.contains('sob-mouse')) saiuDaIlha(); return; } var k = window.devicePixelRatio || 1; ultimoPonteiro = { x: x / k, y: y / k }; dockPonteiro(ultimoPonteiro); autoPonteiro(ultimoPonteiro); olharPara(x / k, y / k); if (!aberta) conferirMouseNaIlha();
      // Esconder sozinha: o mouse encostou no topo, perto da ilha → aparece. Vem do programa (posição real do mouse),
      // então funciona mesmo quando um app por cima "rouba" a faixa fina do topo (aconteceu com o ChatGPT)
      if (autoEscondida && (paraCima() ? y / k > window.innerHeight - 4 : y / k < 4) && Math.abs(x / k - window.innerWidth / 2) < Math.max(ilha.getBoundingClientRect().width + 160, 480) / 2) { mostrarAuto(); enviar({ tipo: 'topo' }); } },
    atualizacao: function (e) { estadoAtualizacao = e || {}; if (aberta) { desenharAbas(); if (config.aba === 'personalizar') desenharConteudo(); } }
  };

  // o que as outras peças usam daqui (trocas.js)
  window.pecasIlha = {
    enviar: enviar, svg: svg, esc: esc, norm: norm, parteDe: parteDe, reenviar: reenviarForma, lugar: baseLugar, alturaIlha: alturaPilula,
    vao: function () { return ((config.trocas || {}).vao === undefined ? 8 : config.trocas.vao) / (window.devicePixelRatio || 1); },
    fechar: function () { esconderDica(); esconderPop(); fecharMenu(); if (miniAberta) fecharMiniaturas(true); dockFecharVol(); fechar(); if (window.trocas) { var c = document.getElementById('colar'); if (c) c.hidden = true; } },
    guardar: function (k, v) { config[k] = v; salvar(); if (aberta && config.aba === 'personalizar') desenharConteudo(); }
  };

  // Aberta direto no navegador (para testar o visual sem o programa)
  if (!dentroDoApp) {
    window.ilhota.iniciar({}, { versao: 'teste' });
    document.addEventListener('keydown', function (e) { if (e.key === 'F2') window.ilhota.busca(); });
    document.addEventListener('mousemove', function (e) { var k = window.devicePixelRatio || 1; window.ilhota.ponteiro(e.clientX * k, e.clientY * k); });
  }
})();
