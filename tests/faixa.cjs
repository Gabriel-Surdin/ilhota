// Liga a faixa borrada na Ilhota aberta, com a ilha em cima e a dock embaixo. Chamado por tests/faixa.ps1.
const pw = require('playwright-core'), dorme = (ms) => new Promise((r) => setTimeout(r, ms));
(async () => {
  let nav, p; for (let i = 0; i < 40 && !p; i++) { try { nav = nav || await pw.chromium.connectOverCDP('http://127.0.0.1:9334', { timeout: 8000 }); p = nav.contexts().flatMap((c) => c.pages()).find((x) => x.url().endsWith('ilhota.app/index.html')); } catch (e) { if (i % 10 === 0) console.log('conexão: ' + e.message.split('\n')[0]); } if (!p) await dorme(1000); }
  if (!p) throw new Error('a ilha não abriu'); await dorme(3000);
  await p.evaluate(() => ilhota.config({ formato: 'ilha', modoIlha: 'reservar', dock: { on: true, modo: 'reservar', alt: 48 }, faixaOn: true, faixaBlur: 70 })); await dorme(2500);
  await p.evaluate(() => ilhota.ajustes('dock')); await dorme(1200); const tem = await p.evaluate(() => /Borrar o fundo/.test(document.querySelector('#conteudo').textContent)); console.log('[teste] ' + (tem ? 'ok' : 'FALHOU') + ': a opção aparece neste Windows'); await p.evaluate(() => ilhota.foraDeFoco()); process.exit(tem ? 0 : 1);
})().catch((e) => { console.log('[teste] FALHOU: ' + e.message); process.exit(1); });
