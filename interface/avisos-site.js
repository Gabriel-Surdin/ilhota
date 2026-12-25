// Avisos dos mensageiros (0.22). Entra nos sites da aba Conversas e só LÊ o que já está na tela do próprio usuário:
//  1. o aviso "persistente" (feito pelo service worker), que o navegador embutido não entrega à Ilhota;
//  2. no WhatsApp, a lista de conversas: quem tem mensagem não lida, quantas e a última. Serve para avisar com o nome
//     certo quando o site não avisa, e para tirar do sino o que já foi lido (aqui ou no celular).
// Nada é enviado para fora: vai só para a Ilhota, por postMessage.
(function () {
  if (window.top !== window || window.__ilhotaAvisos) return;
  window.__ilhotaAvisos = true;
  function falar(o) { try { window.chrome.webview.postMessage(o); } catch (e) { } }
  function limpo(s) { return String(s || '').replace(/[\u200e\u200f\u202a-\u202e\u2066-\u2069]/g, '').replace(/\s+/g, ' ').trim(); }

  function icone(src) {
    if (!src || !/^blob:/.test(src)) return Promise.resolve(/^(https:|data:image)/.test(src || '') ? src : '');
    return fetch(src).then(function (r) { return r.blob(); }).then(function (b) {
      if (b.size > 300000) return '';
      return new Promise(function (ok) { var l = new FileReader(); l.onload = function () { ok(String(l.result)); }; l.onerror = function () { ok(''); }; l.readAsDataURL(b); });
    }).catch(function () { return ''; });
  }
  try {
    var P = window.ServiceWorkerRegistration && ServiceWorkerRegistration.prototype;
    if (P && P.showNotification) P.showNotification = function (titulo, o) {
      o = o || {};
      icone(o.icon).then(function (i) { falar({ ilhotaAviso: 'persistente', titulo: limpo(titulo), texto: String(o.body || ''), icone: i }); });
      return Promise.resolve();
    };
  } catch (e) { }

  if (!/(^|\.)web\.whatsapp\.com$/.test(location.hostname)) return;
  var NAO_LIDA = /(não lid|nao lid|unread|no leíd)/i, MUDO = '[data-icon*="mute" i], [data-icon*="notifications-off" i], [aria-label*="silenciad" i], [aria-label*="muted" i]';
  function lista() {
    var p = document.querySelector('#pane-side'); if (!p) return null;
    var r = {}, n = 0;
    p.querySelectorAll('[role="listitem"], [role="row"]').forEach(function (l) {
      var t = Array.prototype.filter.call(l.querySelectorAll('span[title]'), function (x) { return limpo(x.title); }); if (!t.length) return;
      var nome = limpo(t[0].title); if (r[nome]) return;
      var b = Array.prototype.filter.call(l.querySelectorAll('[aria-label]'), function (x) { return NAO_LIDA.test(x.getAttribute('aria-label')); })[0];
      var qtd = b ? parseInt((/\d+/.exec(b.getAttribute('aria-label')) || /\d+/.exec(b.textContent) || ['0'])[0], 10) : 0;
      var previa = t[1] ? limpo(t[1].title) : ''; if (/(digitando|gravando|typing|recording)[.…]*$/i.test(previa)) previa = '';
      r[nome] = { n: qtd, previa: previa, mudo: !!l.querySelector(MUDO), el: l }; n++;
    });
    return n ? r : null;
  }
  var antes = null, primeira = 0, marcado = null;
  function conferir() {
    marcado = null;
    var a = lista(); if (!a) return;
    if (!antes) { // o que já estava lá quando abriu não é novidade; espera a lista assentar
      if (!primeira) primeira = Date.now();
      if (Date.now() - primeira < 3000) { marcar(1000); return; }
      antes = a; falar({ ilhotaAviso: 'whats', pronto: true, novas: [], lidas: [], conversas: Object.keys(a).length }); return;
    }
    var novas = [], lidas = [];
    Object.keys(a).forEach(function (k) {
      var x = a[k], v = antes[k];
      if (x.n > (v ? v.n : 0) && !x.mudo) novas.push({ nome: k, n: x.n, previa: x.previa });
      if (v && v.n > 0 && x.n === 0) lidas.push(k);
    });
    // conversa que saiu da parte visível da lista continua como estava
    Object.keys(antes).forEach(function (k) { if (!a[k]) a[k] = antes[k]; });
    antes = a;
    if (novas.length || lidas.length) falar({ ilhotaAviso: 'whats', novas: novas, lidas: lidas });
  }
  function marcar(ms) { if (!marcado) marcado = setTimeout(conferir, ms || 350); }
  function ligar() { if (!document.body) { setTimeout(ligar, 300); return; } new MutationObserver(function () { marcar(); }).observe(document.body, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['aria-label', 'title'] }); marcar(); }
  ligar();

  // clicar no aviso abre a conversa certa
  window.__ilhotaAbrir = function (nome) {
    nome = limpo(nome);
    var cab = document.querySelector('#main header'); if (cab && Array.prototype.some.call(cab.querySelectorAll('span'), function (s) { return limpo(s.title || s.textContent) === nome; })) return 'aberta';
    var a = lista(); if (!a || !a[nome]) return 'nao achei';
    var alvo = a[nome].el.querySelector('span[title]');
    ['mousedown', 'mouseup', 'click'].forEach(function (t) { alvo.dispatchEvent(new MouseEvent(t, { bubbles: true, cancelable: true, view: window, button: 0 })); });
    return 'cliquei';
  };
})();
