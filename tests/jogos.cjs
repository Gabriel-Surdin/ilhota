// Aperta a aba Jogos na Ilhota aberta de verdade. Usado por tests/jogos.ps1.
const pw = require('playwright-core'), parte = process.argv[2];
const ok = (c, t) => { console.log((c ? '[teste] ok: ' : '[teste] FALHOU: ') + t); if (!c) process.exit(1); };
(async () => {
  let nav; for (let i = 0; i < 30 && !nav; i++) try { nav = await pw.chromium.connectOverCDP('http://127.0.0.1:9334'); } catch { await new Promise((r) => setTimeout(r, 1000)); }
  ok(nav, 'a Ilhota abriu'); let p; for (let i = 0; i < 30 && !p; i++) { p = nav.contexts().flatMap((c) => c.pages()).find((x) => x.url().startsWith('https://ilhota.app/index')); if (!p) await new Promise((r) => setTimeout(r, 1000)); }
  const espera = async (f, seg, t) => { for (let i = 0; i < seg * 2; i++) { if (await p.evaluate(f)) return ok(true, t); await p.waitForTimeout(500); } console.log(await p.evaluate(() => document.querySelector('#conteudo').textContent.slice(0, 300))); ok(false, t); };
  const clica = (s) => p.evaluate((x) => { const e = document.querySelector(x); if (!e) return false; e.click(); return true; }, s);
  const abre = async () => { if (await p.evaluate(() => document.querySelector('#painel').hidden)) { await clica('#pilula'); await p.waitForTimeout(1200); } await espera(() => !!document.querySelector('[data-aba=jogos]'), 10, 'a aba Jogos existe'); await clica('[data-aba=jogos]'); };
  if (parte === 'sem') { await p.waitForTimeout(3000); await clica('#pilula'); await p.waitForTimeout(1500); ok(await p.evaluate(() => !document.querySelector('[data-aba=jogos]') && !!document.querySelector('[data-aba=inicio]')), 'sem o Covil, a Ilhota abre inteira e sem aba Jogos'); }
  if (parte === 'abre') { await abre(); await espera(() => [...document.querySelectorAll('.jg-capa')].some((b) => /Jogo de Teste/.test(b.getAttribute('aria-label'))), 45, 'chamou o Covil fechado e mostrou o jogo'); await p.evaluate(() => [...document.querySelectorAll('.jg-capa')].find((b) => /Jogo de Teste/.test(b.getAttribute('aria-label'))).click()); }
  if (parte === 'joga') { ok(await clica('[data-jg=jogar]'), 'apertou Jogar'); await espera(() => { const g = document.querySelector('#pilula-jogo'); return !g.hidden && g.offsetWidth > 20 && / min/.test(g.textContent); }, 30, 'o jogo abriu e a pílula mostra o tempo'); }
  if (parte === 'fecha') { await clica('#pilula-jogo'); await p.waitForTimeout(1500); await abre(); await espera(() => !!document.querySelector('[data-jg=voltar]'), 10, 'a aba oferece voltar ao jogo'); await clica('[data-jg=parar]'); await p.waitForTimeout(400); await clica('[data-jg=parar]'); await espera(() => document.querySelector('#pilula-jogo').hidden, 40, 'fechou o jogo daqui'); }
  process.exit(0);
})().catch((e) => { console.log('[teste] FALHOU: ' + e.message); process.exit(1); });
