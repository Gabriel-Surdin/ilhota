// Usa a Ilhota aberta de verdade. Chamado por tests/real.ps1, uma parte por vez.
const pw = require('playwright-core'), cp = require('child_process'), parte = process.argv[2];
const ok = (c, t) => { console.log((c ? '[teste] ok: ' : '[teste] FALHOU: ') + t); if (!c) process.exit(1); };
const dorme = (ms) => new Promise((r) => setTimeout(r, ms));
const reg = (c, v) => { try { return cp.execSync(`reg query "${c}" /v "${v}"`, { stdio: ['ignore', 'pipe', 'ignore'] }).toString(); } catch { return ''; } };
(async () => {
  let nav; for (let i = 0; i < 60 && !nav; i++) try { nav = await pw.chromium.connectOverCDP('http://127.0.0.1:9334'); } catch { await dorme(1000); }
  ok(nav, 'a Ilhota abriu'); let p; for (let i = 0; i < 30 && !p; i++) { p = nav.contexts().flatMap((c) => c.pages()).find((x) => x.url().startsWith('https://ilhota.app/')); if (!p) await dorme(1000); }
  const ver = (f, a) => p.evaluate(f, a), texto = () => ver(() => document.querySelector('#conteudo').innerText);
  const espera = async (f, seg, t) => { for (let i = 0; i < seg * 4; i++) { if (await ver(f)) return ok(true, t); await dorme(250); } console.log((await texto()).slice(0, 900)); ok(false, t); };
  const clica = (s) => ver((x) => { const e = document.querySelector(x); if (!e) return false; e.click(); return true; }, s);
  const lz = async (k) => ok(await clica(`[data-lz="${k}"]`), 'clicou em ' + k);
  const pc = async (sub) => { if (await ver(() => document.querySelector('#painel').hidden)) { await clica('[data-peca=hora]'); await dorme(1200); } await clica('[data-aba=pc]'); await dorme(500); await lz('sub:' + sub); };
  if (parte === 'limpeza') {
    await dorme(3000); await pc('limpeza'); await espera(() => !!document.querySelector('[data-lz="item:temp"]'), 60, 'achou os temporários');
    await espera(() => !!document.querySelector('.lz-num'), 420, 'mediu o disco'); console.log((await texto()).replace(/\n+/g, ' | ').slice(0, 900));
    ok(await ver(() => { const l = [...document.querySelectorAll('.lz-parte em')].length; return l >= 3; }), 'mostra as partes do disco');
    // só os temporários
    await ver(() => document.querySelectorAll('.lz-item[aria-checked=true]').forEach((b) => { if (b.dataset.lz !== 'item:temp') document.querySelector(`[data-lz="${b.dataset.lz}"]`).click(); }));
    await lz('limpar'); await dorme(300); await lz('apagar'); await espera(() => / liberados/.test((document.querySelector('.lz-ok') || {}).textContent || ''), 60, 'limpou e disse quanto');
  }
  if (parte === 'programas') {
    await pc('programas'); await espera(() => /Alfa Teste/.test(document.querySelector('#lz-progs').textContent), 90, 'o programa de teste está na lista'); console.log('programas: ' + await ver(() => document.querySelectorAll('.lz-prog').length));
    await lz('prog:u:AlfaTeste'); await dorme(300); await lz('progSim'); await espera(() => /Ficou isto para trás/.test(document.querySelector('#lz-progs').textContent), 40, 'desinstalou e achou o que ficou');
    const r = await ver(() => [...document.querySelectorAll('.lz-restos .lz-item')].map((x) => x.textContent)); console.log(JSON.stringify(r)); ok(r.length === 1 && /Alfa Teste/.test(r[0]), 'só o que é dele');
    await lz('apagarRestos'); await dorme(3000);
  }
  if (parte === 'windows') {
    const K = 'HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\AdvertisingInfo'; const antes = reg(K, 'Enabled');
    await pc('windows'); await espera(() => /App.*Teste|Bloco|Notepad/i.test(document.querySelector('.lz-win, .lz-dois').textContent), 20, 'mostra o app que abre sozinho'); console.log((await texto()).replace(/\n+/g, ' | ').slice(0, 900));
    await lz('winTudo'); await dorme(1500); ok(/0x0/.test(reg(K, 'Enabled')), 'desligou no Windows');
    const n = await ver(() => document.querySelectorAll('.lz-grupo .linha-chave[aria-checked=true]').length), m = await ver(() => document.querySelectorAll('.lz-grupo .linha-chave[data-lz^="win:ini"]').length); console.log('ligados depois:', n, 'de início:', m); ok(n <= m, 'todas as recomendadas desligaram de verdade');
    await lz('win:ini:Run|AppDeTeste'); await dorme(1200); ok(/ 03/.test(reg('HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run', 'AppDeTeste')), 'o app não abre mais com o Windows');
    await lz('winPadrao'); await dorme(1500); ok(reg(K, 'Enabled') === antes, 'voltou como estava');
  }
  process.exit(0);
})().catch((e) => { console.log('[teste] FALHOU: ' + e.message); process.exit(1); });
