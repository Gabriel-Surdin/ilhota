// 0.31: o que muda com o tema, igual na ilha, no Explorador e nos widgets.
(function () {
  var DE_COR = ['grafite', 'areia', 'oceano', 'floresta', 'vinho'];
  // cor de destaque de cada tema enquanto a pessoa não escolhe outra (branco é o padrão)
  var DESTAQUE = { clara: '#1F4FE0', areia: '#8A4B2A', ilha: '#FFE3AE', grafite: '#E3E6EC', oceano: '#6FD6FF', floresta: '#A9E27F', vinho: '#FFB3C4' };
  function luz(h) { var n = parseInt(String(h).slice(1), 16); return (0.2126 * (n >> 16) + 0.7152 * (n >> 8 & 255) + 0.0722 * (n & 255)) / 255; }
  window.TEMAS = {
    claro: function (v) { return v === 'clara' || v === 'areia'; },
    destaque: function (v, cor) {
      cor = /^#[0-9a-f]{6}$/i.test(cor || '') ? cor : '#FFFFFF';
      if (!DESTAQUE[v]) return cor;
      if (DE_COR.indexOf(v) >= 0 && cor.toUpperCase() === '#FFFFFF') return DESTAQUE[v];
      return (this.claro(v) || v === 'ilha') && luz(cor) > .7 ? DESTAQUE[v] : cor; // cor clara some no fundo claro
    },
    classes: function (h, v) { var c = DE_COR.indexOf(v) >= 0; h.classList.toggle('tema-cor', c); DE_COR.forEach(function (x) { h.classList.toggle('t-' + x, x === v); }); }
  };
})();
