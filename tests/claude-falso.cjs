// Faz o papel do Claude Code em tests/jogos.ps1: fala o mesmo formato e chama as ferramentas da Ilhota de verdade.
const fs = require('fs'), a = process.argv.slice(2), de = (k) => a[a.indexOf(k) + 1];
if (a[0] === 'auth') { console.log('{"loggedIn":true}'); process.exit(0); }
const diz = (o) => process.stdout.write(JSON.stringify(o) + '\n');
require('readline').createInterface({ input: process.stdin }).on('line', async (l) => {
  const m = JSON.parse(l);
  if (m.type === 'control_request') return diz({ type: 'control_response', response: { subtype: 'success', request_id: m.request_id, response: {} } });
  if (m.type !== 'user') return;
  const r = {}, saida = process.env.TEMP + '\\ilhota-jogos\\assistente.json', guarda = () => { fs.writeFileSync(saida + '.novo', JSON.stringify(r)); fs.renameSync(saida + '.novo', saida); };
  try {
    const s = JSON.parse(fs.readFileSync(de('--mcp-config'), 'utf8')).mcpServers.ilhota; let n = 0;
    const pede = async (method, params) => (await (await fetch(s.url, { method: 'POST', headers: { ...s.headers, 'Content-Type': 'application/json' }, body: JSON.stringify({ jsonrpc: '2.0', id: ++n, method, params }) })).json()).result;
    const usa = async (name, args) => (await pede('tools/call', { name, arguments: args || {} })).content[0].text;
    r.lista = (await pede('tools/list', {})).tools.map((x) => x.name); r.livres = de('--allowedTools').includes('mcp__ilhota__jogos_ver'); r.instrucoes = /jogos_ver/.test(fs.readFileSync(de('--append-system-prompt-file'), 'utf8'));
    r.ver = await usa('jogos_ver'); r.achar = await usa('jogos_procurar', { nome: 'jogo de t' }); const id = JSON.parse(r.achar)[0].id;
    r.tela = await usa('jogos_fazer', { acao: 'abrir_tela', tela: 'biblioteca' }); r.jogar = await usa('jogos_fazer', { acao: 'jogar', jogo: id }); guarda();
    await new Promise((f) => setTimeout(f, 15000)); await usa('jogos_fazer', { acao: 'fechar', jogo: id });
  } catch (e) { r.erro = e.message; r.lista ||= []; guarda(); }
  diz({ type: 'result', is_error: false, result: 'pronto' });
});
