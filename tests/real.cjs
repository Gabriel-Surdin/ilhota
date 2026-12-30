// Usa a Ilhota aberta de verdade. Chamado por tests/real.ps1, uma parte por vez.
const pw = require('playwright-core'), cp = require('child_process'), parte = process.argv[2];
const ok = (c, t) => { console.log((c ? '[teste] ok: ' : '[teste] FALHOU: ') + t); if (!c) process.exit(1); };
const dorme = (ms) => new Promise((r) => setTimeout(r, ms));
const reg = (c, v) => { try { return cp.execSync(`reg query "${c}" /v "${v}"`, { stdio: ['ignore', 'pipe', 'ignore'] }).toString(); } catch { return ''; } };
(async () => {
  let nav; for (let i = 0; i < 60 && !nav; i++) try { nav = await pw.chromium.connectOverCDP('http://127.0.0.1:9334'); } catch { await dorme(1000); }
  ok(nav, 'a Ilhota abriu'); let p; for (let i = 0; i < 30 && !p; i++) { p = nav.contexts().flatMap((c) => c.pages()).find((x) => x.url().startsWith('https://ilhota.app/index')); if (!p) await dorme(1000); }
  const ver = (f, a) => p.evaluate(f, a), texto = () => ver(() => document.querySelector('#conteudo').innerText);
  const espera = async (f, seg, t) => { for (let i = 0; i < seg * 4; i++) { if (await ver(f)) return ok(true, t); await dorme(250); } console.log((await texto()).slice(0, 900)); ok(false, t); };
  const clica = (s) => ver((x) => { const e = document.querySelector(x); if (!e) return false; e.click(); return true; }, s);
  const lz = async (k) => ok(await clica(`[data-lz="${k}"]`), 'clicou em ' + k);
  const pc = async (sub) => { if (await ver(() => document.querySelector('#painel').hidden)) { await clica('[data-peca=hora]'); await dorme(1200); } await clica('[data-aba=pc]'); await dorme(500); await lz('sub:' + sub); };
  if (parte === 'primeira') {
    await espera(() => !!document.querySelector('.abertura') && !document.querySelector('#painel').hidden, 30, 'a configuração inicial abriu sozinha');
    ok(await ver(() => document.querySelector('.perfil[aria-pressed=true]').dataset.perfil === 'essencial'), 'começa no Essencial'); await dorme(1500);
  }
  if (parte === 'primeirailha') { ok(await clica('[data-perfil=ilha]'), 'escolheu Só a ilha'); await dorme(3000); ok(await ver(() => document.querySelector('.perfil[aria-pressed=true]').dataset.perfil === 'ilha'), 'o perfil valeu'); }
  if (parte === 'primeiratema') { await clica('[data-perfil=essencial]'); await dorme(2500); await clica('[data-abertura=avancar]'); await dorme(1200); ok(await ver(() => document.querySelectorAll('.visual').length === 10), 'os dez temas'); }
  if (parte === 'primeirafim') {
    await dorme(300); await clica('[data-visual=oceano]'); await dorme(400); await clica('[data-abertura=avancar]'); await dorme(400);
    ok(await ver(() => !!document.querySelector('#campo-cidade')), 'chegou nas preferências'); await clica('[data-abertura=avancar]'); await dorme(1500); ok(await ver(() => !document.querySelector('.abertura') && !!document.querySelector('.inicio9')), 'terminou no Início');
  }
  if (parte === 'notas') {
    const notasArq = require('path').join(process.env.APPDATA, 'Ilhota', 'notas.json'), le = () => { try { return JSON.parse(require('fs').readFileSync(notasArq, 'utf8')).notas; } catch { return []; } };
    await dorme(5000); await ver(() => window.ilhota.abrirNota('')); await dorme(1500); ok(await clica('.nt-nova'), 'nova nota'); await p.keyboard.type('Mercado'); await p.keyboard.press('Enter'); await clica('[data-f=ck]'); await p.keyboard.type('Leite'); await dorme(1200);
    ok(le().length === 1 && le()[0].t === 'Mercado' && /class=.ck/.test(le()[0].h) && /Leite/.test(le()[0].h), 'guardou no arquivo: ' + JSON.stringify(le()));
    await clica('.nt-ed [data-nt=adesiva]'); await dorme(6000); const f = nav.contexts().flatMap((c) => c.pages()).find((x) => /mesa\.html\?frente/.test(x.url())); ok(f, 'abriu a camada das notas');
    ok(await f.evaluate(() => /Leite/.test(document.querySelector('.nt-ades').textContent)), 'a adesiva tem o texto');
    await f.evaluate(() => { const t = document.querySelector('.nt-ades .nt-tx'); t.focus(); getSelection().selectAllChildren(t); getSelection().collapseToEnd(); document.execCommand('insertText', false, ' e ovos'); }); await dorme(1200);
    ok(/e ovos/.test(le()[0].h) && await ver(() => /e ovos/.test(Notas.lista()[0].h)), 'escrever na adesiva muda a nota na ilha');
  }
  if (parte === 'notasfim') {
    const f = nav.contexts().flatMap((c) => c.pages()).find((x) => /mesa\.html\?frente/.test(x.url())); await f.evaluate(() => document.querySelector('[data-nt=fecharAdesiva]').click()); await dorme(3000);
    ok(!nav.contexts().flatMap((c) => c.pages()).some((x) => /mesa\.html/.test(x.url())), 'sem notas fora, a camada fecha'); ok(await ver(() => Notas.lista().length === 1 && !Notas.lista()[0].ad), 'e a nota continua');
  }
  if (parte === 'limpeza') {
    await dorme(3000); await pc('limpeza'); await espera(() => !!document.querySelector('[data-lz="item:temp"]'), 120, 'achou os temporários');
    await espera(() => !!document.querySelector('.lz-num'), 420, 'mediu o disco'); console.log((await texto()).replace(/\n+/g, ' | ').slice(0, 900));
    await espera(() => document.querySelectorAll('.lz-parte').length > 0, 240, 'mostra as partes do disco');
    ok(await ver(() => [...document.querySelectorAll('.lz-parte')].every((x) => x.querySelector('.barrinha').offsetWidth > 100)), 'todas as partes têm a barra');
    // só os temporários
    await ver(() => document.querySelectorAll('.lz-item[aria-checked=true]').forEach((b) => { if (b.dataset.lz !== 'item:temp') document.querySelector(`[data-lz="${b.dataset.lz}"]`).click(); }));
    await lz('limpar'); await dorme(300); await lz('apagar'); await espera(() => / liberados/.test((document.querySelector('.lz-ok') || {}).textContent || ''), 60, 'limpou e disse quanto');
  }
  if (parte === 'ajudante') {
    await pc('limpeza'); await espera(() => !!document.querySelector('[data-lz=ajudante]:not(:disabled)'), 60, 'oferece limpar também o Windows'); await lz('ajudante');
    await espera(() => !document.querySelector('[data-lz=ajudante]') && !!document.querySelector('[data-lz="item:wintemp"]'), 60, 'ligou e mostra as pastas do Windows'); console.log((await texto()).replace(/\n+/g, ' | ').slice(0, 900));
    for (let i = 0; i < 40; i++) { const m = await ver(() => { const b = [...document.querySelectorAll('.lz-item[aria-checked=true]')].find((x) => x.dataset.lz !== 'item:wintemp'); if (b) b.click(); return !!b; }); if (!m) break; }
    await ver(() => { const b = document.querySelector('[data-lz="item:wintemp"]'); if (b.getAttribute('aria-checked') !== 'true') b.click(); }); await lz('limpar'); await dorme(300); await lz('apagar'); await espera(() => / liberados/.test((document.querySelector('.lz-ok') || {}).textContent || ''), 60, 'limpou o Windows');
  }
  if (parte === 'memoria') { await pc('uso'); await espera(() => !!document.querySelector('[data-lz=ram]'), 20, 'mostra a memória'); await lz('ram'); await espera(() => /liberados|Já estava/.test(document.querySelector('[data-lz=ram]').textContent), 40, 'liberou'); console.log(await ver(() => document.querySelector('.lz-mem').innerText.replace(/\n+/g, ' | '))); }
  if (parte === 'ajudantefim') { await ver(() => window.chrome.webview.postMessage(JSON.stringify({ tipo: 'limpeza', q: 'ajudante', on: false }))); await dorme(6000); }
  if (parte === 'programas') {
    await pc('programas'); await espera(() => /Alfa Teste/.test(document.querySelector('#lz-progs').textContent), 90, 'o programa de teste está na lista'); console.log('programas: ' + await ver(() => document.querySelectorAll('.lz-prog').length));
    await lz('prog:u:AlfaTeste'); await dorme(300); await lz('progSim'); await dorme(6000); await pc('programas'); /* a janela do desinstalador pode ter fechado o painel */ await espera(() => /Ficou isto para trás/.test(document.querySelector('#lz-progs').textContent), 40, 'desinstalou e achou o que ficou');
    const r = await ver(() => [...document.querySelectorAll('.lz-restos .lz-item')].map((x) => x.textContent)); console.log(JSON.stringify(r)); ok(r.length === 1 && /Alfa Teste/.test(r[0]), 'só o que é dele');
    await lz('apagarRestos'); await dorme(3000);
  }
  if (parte === 'windows') {
    const K = 'HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\AdvertisingInfo'; const antes = reg(K, 'Enabled');
    await pc('windows'); await espera(() => /App.*Teste|Bloco|Notepad/i.test((document.querySelector('.lz-dois.solto') || {}).textContent || ''), 20, 'mostra o app que abre sozinho'); console.log((await texto()).replace(/\n+/g, ' | ').slice(0, 900));
    await lz('winTudo'); await dorme(1500); ok(/0x0/.test(reg(K, 'Enabled')), 'desligou no Windows');
    const n = await ver(() => document.querySelectorAll('.lz-grupo .linha-chave[aria-checked=true]').length), m = await ver(() => document.querySelectorAll('.lz-grupo .linha-chave[data-lz^="win:ini"]').length); console.log('ligados depois:', n, 'de início:', m); ok(n <= m, 'todas as recomendadas desligaram de verdade');
    await lz('win:ini:Run|AppDeTeste'); await dorme(1200); ok(/ 03/.test(reg('HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\StartupApproved\\Run', 'AppDeTeste')), 'o app não abre mais com o Windows');
    await lz('winPadrao'); await dorme(1500); ok(reg(K, 'Enabled') === antes, 'voltou como estava');
  }
  // clique de verdade, com o mouse do Windows: só chega se a área de clique da janela estiver certa
  const mouse = async (sel, botao) => {
    const r = await ver((s) => { const b = document.querySelector(s).getBoundingClientRect(), k = devicePixelRatio; return [Math.round((b.left + b.width / 2) * k), Math.round((b.top + b.height / 2) * k)]; }, sel);
    cp.execFileSync('powershell', ['-NoProfile', '-Command', `Add-Type -Namespace W -Name M -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y); [DllImport("user32.dll")] public static extern void mouse_event(uint f,int x,int y,uint d,UIntPtr e);'; [W.M]::SetCursorPos(${r[0]},${r[1]}); Start-Sleep -Milliseconds 250; [W.M]::mouse_event(${botao === 'dir' ? 8 : 2},0,0,0,[UIntPtr]::Zero); [W.M]::mouse_event(${botao === 'dir' ? 16 : 4},0,0,0,[UIntPtr]::Zero)`]); await dorme(900);
  };
  if (parte === 'dock') {
    await ver(() => { if (!document.querySelector('#painel').hidden) window.ilhota.foraDeFoco(); }); await dorme(900);
    await ver(() => window.ilhota.config({ dock: { on: true }, formato: 'notch' })); await dorme(2500);
    ok(await ver(() => !document.querySelector('#dock').hidden && document.querySelector('#ilha').getBoundingClientRect().height < 21), 'dock ligada e ilha pequena');
    await mouse('#sino'); ok(await ver(() => document.querySelector('#ilha').classList.contains('notificando')), 'o clique de verdade chegou no sino da dock');
    await mouse('#sino'); await mouse('#dock-volume'); ok(await ver(() => !document.querySelector('#dock-vol').hidden), 'abre o volume'); await mouse('#dock-volume');
    await mouse('#dock-lixeira', 'dir'); ok(/Esvaziar a Lixeira/.test(await ver(() => document.querySelector('#menu-ctx').textContent)), 'a lixeira sabe que tem coisa dentro'); await mouse('[data-menu=lixo]'); await mouse('[data-menu=lixoSim]'); await dorme(2500);
    ok(/vazia/.test(await ver(() => document.querySelector('#dock-lixeira').dataset.dica)), 'esvaziou');
    await mouse('#dock-hora'); ok(await ver(() => !document.querySelector('#calendario-caixa').hidden), 'a data abre o calendário');
  }
  // 0.37: bateria, rede, volume, microfone e lixeira na ilha, com a resposta do próprio Windows
  if (parte === 'itens') {
    const K = 'HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\CapabilityAccessManager\\ConsentStore\\microphone\\NonPackaged\\C:#Windows#explorer.exe', agora = (BigInt(Date.now()) + 11644473600000n) * 10000n;
    cp.execSync(`reg add "${K}" /v LastUsedTimeStart /t REG_QWORD /d ${agora} /f`); cp.execSync(`reg add "${K}" /v LastUsedTimeStop /t REG_QWORD /d 0 /f`);
    await ver(() => { window.ilhota.foraDeFoco(); window.__e = null; const f = window.ilhota.estado; window.ilhota.estado = (d) => { window.__e = d; if (window.__bat) d = { ...d, baterias: window.__bat }; f(d); };
      window.ilhota.config({ dock: { on: false }, formato: 'ilha', modelo: 'completa', modelos: { completa: { pecas: ['hora', 'bateria', 'uso', 'rede', 'volume', 'sino', 'data', 'lixeira'].map((id) => ({ id, on: true })) } } }); });
    await dorme(6500); const e = await ver(() => window.__e); console.log(JSON.stringify(e));
    ok(e && Array.isArray(e.baterias) && e.rede && e.rede.tipo === 'cabo', 'o Windows respondeu bateria e rede');
    ok(e.uso.mic.includes('explorer') && await ver(() => !document.querySelector('#ilha-uso').hidden), 'mostra quem usa o microfone');
    cp.execSync(`reg add "${K}" /v LastUsedTimeStop /t REG_QWORD /d ${agora + 1n} /f`); await dorme(8000); ok(await ver(() => document.querySelector('#ilha-uso').hidden), 'parou de usar, o ícone some'); cp.execSync(`reg delete "${K}" /f`);
    await ver(() => { window.__bat = [{ id: 'f', nome: 'Fone', tipo: 'fone', v: 80 }, { id: 'm', nome: 'Mouse', tipo: 'mouse', v: 24 }]; window.ilhota.estado({}); }); // os aparelhos são de mentira: a máquina de teste não tem nenhum await dorme(900);
    ok(await ver(() => document.querySelectorAll('#ilha-bateria .est-i').length === 2), 'uma bateria por aparelho');
    await mouse('#ilha-volume'); console.log(await ver(() => JSON.stringify([document.querySelector('#ilha').className, document.querySelector('#ilha-volume').getBoundingClientRect(), document.querySelector('#ilha-vol').hidden])));
    ok(await ver(() => !document.querySelector('#ilha-vol').hidden), 'o clique de verdade abre o volume na ilha');
    await mouse('#ilha-vol [data-dv=mais]'); ok(await ver(() => !document.querySelector('#painel').hidden), 'o clique dentro da caixinha chega'); await ver(() => window.ilhota.foraDeFoco()); await dorme(900);
    await mouse('#ilha-lixeira', 'dir'); ok(/Lixeira/.test(await ver(() => document.querySelector('#menu-ctx').textContent)), 'o menu da lixeira abre na ilha');
  }
  // esconder sozinha: com um app maximizado some; o mouse na última linha da tela traz de volta; sem app na borda, fica
  if (parte === 'esconde') {
    const ps = (t) => cp.execFileSync('powershell', ['-NoProfile', '-Command', `Add-Type -AssemblyName System.Windows.Forms; Add-Type -Namespace W -Name M -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y); [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int c);'; $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds; ${t}`]);
    const fora = () => ver(() => document.querySelector('#dock').classList.contains('fora')), jan = (c) => ps(`Get-Process jan | ForEach-Object { [W.M]::ShowWindow($_.MainWindowHandle, ${c}) }`);
    await ver(() => { window.ilhota.foraDeFoco(); window.ilhota.config({ dock: { on: true, modo: 'esconder' } }); }); ps('[W.M]::SetCursorPos(300, 300)'); jan(3); await dorme(3000); ok(await fora(), 'com app maximizado a dock some');
    const t0 = await ver(() => { window.__t = 0; const o = new MutationObserver(() => { if (!document.querySelector('#dock').classList.contains('fora') && !window.__t) window.__t = Date.now(); }); o.observe(document.querySelector('#dock'), { attributes: true }); return 1; });
    ps('[W.M]::SetCursorPos($b.Width / 2, $b.Height - 1)'); await dorme(700); ok(t0 && !(await fora()), 'o mouse na última linha traz a dock');
    ps('[W.M]::SetCursorPos(300, 300)'); await dorme(1500); ok(await fora(), 'some de novo'); jan(9); await dorme(2500); ok(!(await fora()), 'sem app embaixo a dock fica');
    // 0.37: só some quando a janela encosta nela, por menor que seja o espaço
    const topo = await ver(() => Math.round((document.querySelector('#dock').getBoundingClientRect().top) * devicePixelRatio)), poe = (fim) => ps(`Add-Type -Namespace W -Name P -MemberDefinition '[DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h,int x,int y,int w,int a,bool r);'; Get-Process jan | ForEach-Object { [W.P]::MoveWindow($_.MainWindowHandle, 200, 150, 700, ${fim - 150}, $true) }`);
    poe(topo - 6); await dorme(3000); ok(!(await fora()), 'janela 6 px acima da dock: ela continua');
    poe(topo + 25); await dorme(3000); ok(await fora(), 'janela encostou: ela some'); poe(topo - 200); await dorme(2500); ok(!(await fora()), 'afastou: ela volta');
  }
  if (parte === 'troca') { const t = await ver(() => [...document.querySelectorAll('#troca:not([hidden]) .tr-item')].map((x) => (x.classList.contains('sel') ? '*' : '') + x.getAttribute('aria-label'))); console.log(JSON.stringify(t)); ok(t[0] === 'Janela Dois' && t[1] === '*Janela Um', 'segurando o Alt, mostra as janelas na ordem de uso'); const g = await ver(() => [...document.querySelectorAll('.ta-app')].map((x) => x.querySelector('b').textContent + ':' + x.querySelectorAll('.tr-item').length)); console.log(JSON.stringify(g)); ok(/:2$/.test(g[0]) && new Set(g.map((x) => x.toLowerCase())).size === g.length, 'as duas do mesmo app no mesmo cartão'); ok(await ver(() => document.querySelectorAll('.tr-item.viva').length >= 2), 'com a imagem viva'); }
  if (parte === 'trocamin' || parte === 'trocaconfig') {
    const t = await ver(async () => { const s = document.querySelector('.tr-item.sel'), q = s, u = q && q.style.backgroundImage.slice(5, -2); let c = []; if (u) { const i = new Image(); i.src = u; await i.decode(); const k = document.createElement('canvas'); k.width = i.width; k.height = i.height; const x = k.getContext('2d'); x.drawImage(i, 0, 0); c = [i.width, i.height, ...x.getImageData(i.width / 2, i.height * .7, 1, 1).data]; } return { t: s && s.getAttribute('aria-label'), app: document.querySelector('.ta-app.sel .ta-cab b').textContent, foto: !!q && q.classList.contains('foto'), c, icone: document.querySelector('.ta-app.sel .ta-cab i').style.backgroundImage.length > 60 }; }); console.log(JSON.stringify(t));
    ok(t.foto, 'minimizada mostra a última imagem'); if (parte === 'trocamin') ok(t.t === 'Janela Um' && Math.abs(t.c[2] - 70) < 12 && Math.abs(t.c[4] - 180) < 12, 'e é a imagem dela'); else ok(/Settings/.test(t.t) && t.icone && !/Frame/.test(t.app), 'as Configurações com o nome e o ícone delas');
  }
  if (parte === 'trocafim') ok(await ver(() => document.querySelector('#troca').hidden), 'a troca fechou');
  if (parte === 'dockfim') { await ver(() => { window.ilhota.foraDeFoco(); window.ilhota.config({ dock: { on: false }, formato: 'ilha' }); }); await dorme(1500); ok(await ver(() => document.querySelector('#dock').hidden && !!document.querySelector('#pilula #sino')), 'desligou e a ilha voltou como era'); const g = await ver(() => { const r = document.querySelector('#ilha').getBoundingClientRect(); return Math.round(Math.min(r.top, innerHeight - r.bottom)); }); ok(g === 3, 'a ilha fica a 3 px da borda (' + g + ')'); }
  process.exit(0);
})().catch((e) => { console.log('[teste] FALHOU: ' + e.message); process.exit(1); });
