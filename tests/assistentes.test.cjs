const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs'),vm=require('node:vm'),path=require('node:path');
const src=fs.readFileSync(path.join(__dirname,'../interface/app.js'),'utf8');
const cs=fs.readFileSync(path.join(__dirname,'../app/Ilhota/Sistema/Interacoes.cs'),'utf8');
function ambiente(){
  const els={}, eventos={}, enviados=[];
  function node(){return {hidden:true,dataset:{},style:{},classList:{toggle(){},remove(){},add(){},contains(){return false;}},getBoundingClientRect(){return {left:100,top:0,bottom:44,width:300,height:44};},offsetWidth:400,offsetHeight:220,innerHTML:''};}
  const $=s=>els[s]??=node();
  const ctx=vm.createContext({$,svg:n=>'<svg>'+n+'</svg>',esc:s=>String(s).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;').replaceAll("'","&#39;"),
    document:{addEventListener:(k,f)=>eventos[k]=f,activeElement:null},ilha:node(),window:{innerWidth:1600,innerHeight:900},
    formato:()=>'ilha',avisando:false,tirarToast(){},config:{aba:'inicio'},aberta:false,buscando:false,notificando:false,bandejando:false,calendariando:false,autoEscondida:false,
    desenharSino(){},desenharNotifs(){},alturaNotifs(){},medirEnviar(){},paraCima:()=>false,requestAnimationFrame:f=>f(),
    enviar:o=>enviados.push(JSON.parse(JSON.stringify(o))),aviso(){},hhmm:()=> '12:00'});
  vm.runInContext(src.slice(src.indexOf('  // Assistentes: estados separados'),src.indexOf('  // agenda e clima para o assistente')),ctx);
  return {ctx,$,enviados,eventos};
}
const card=(id,ia='claude',more={})=>({id,ia,titulo:'Pedido',detalhe:'<comando>',itens:[],perguntas:[],origem:'ilhota',estado:'pendente',perigo:false,...more});
test('dois provedores têm conversa, status e limites independentes',()=>{
  const {ctx}=ambiente();
  ctx.astReceber('claude',{tipo:'estado',logado:true,instalado:true},true);
  ctx.astReceber('chatgpt',{tipo:'estado',logado:true,instalado:true},true);
  ctx.astReceber('claude',{tipo:'eu',texto:'Claude'},true);
  ctx.astReceber('chatgpt',{tipo:'eu',texto:'GPT'},true);
  ctx.astReceber('chatgpt',{tipo:'delta',texto:'Resposta GPT'},true);
  ctx.astReceber('claude',{tipo:'delta',texto:'Resposta Claude'},true);
  ctx.astReceber('chatgpt',{tipo:'uso',uso:{cinco:{usado:25,minutos:300}}},true);
  assert.equal(ctx.asts.claude.msgs[1].t,'Resposta Claude');
  assert.equal(ctx.asts.chatgpt.msgs[1].t,'Resposta GPT');
  assert.equal(ctx.asts.claude.uso,null);
  ctx.astSelecionar('chatgpt');
  assert.match(ctx.telaAssistente(),/25%/);
});
test('fila persistente aceita somente snapshots novos; recolher não autoriza',()=>{
  const {ctx,$,enviados}=ambiente();
  ctx.interacoesReceber({revisao:2,cartoes:[card('1'),card('2','chatgpt')]});
  assert.equal(ctx.interacoesPendentes().length,2);
  assert.equal($('#pede-fixa').dataset.id,'1');
  assert.match($('#pede-fixa').innerHTML,/&lt;comando&gt;/);
  ctx.interacoesOcultos['1']=true;ctx.astAtualizarFixa();
  assert.equal($('#pede-fixa').dataset.id,'2');
  assert.equal(ctx.interacoesPendentes().length,2);
  ctx.interacoesReceber({revisao:1,cartoes:[]});
  assert.equal(ctx.interacoesPendentes().length,2);
  assert(!enviados.some(o=>o.tipo==='interacaoResposta'));
});
test('aviso nativo não ganha aprovação inventada; hook real e perguntas têm controles',()=>{
  const {ctx}=ambiente();
  assert.doesNotMatch(src,/data-inter-origem|data-inter-resolver|Marcar como resolvido/);
  const h=ctx.interacaoHtml(card('2','chatgpt',{origem:'integracao',perigo:true}),true);
  assert.match(h,/data-inter-sim/);
  assert.match(h,/data-inter-nao/);
  const q=card('3','claude',{perguntas:[{id:'a',texto:'Qual?',opcoes:[{label:'Sim',description:'Teste'}],multipla:false,livre:true}]});
  assert.match(ctx.interacaoHtml(q,true),/data-inter-op="Sim"[\s\S]*Enviar/);
  assert.match(ctx.interacaoHtml(q,true),/data-inter-texto/);
  assert.doesNotMatch(ctx.interacaoHtml(card('4','claude',{estado:'expirada'}),true),/data-inter-sim/);
});
test('rascunho de resposta é mantido entre representações do mesmo cartão',()=>{
  const {ctx}=ambiente();
  const c=card('abc','chatgpt',{perguntas:[{id:'q',texto:'Escolha?',opcoes:[{label:'A',description:''}],multipla:false,livre:true}]});
  const q=c.perguntas[0];
  ctx.interacaoRascunho(c,q).texto='texto de teste <>';
  assert.match(ctx.interacaoHtml(c,true),/texto de teste &lt;&gt;/);
  assert.match(ctx.interacaoHtml(c,false),/texto de teste &lt;&gt;/)
});
test('limpar notificações comuns não altera a fila e a UI aguarda resposta nativa',()=>{
  const limpar=src.slice(src.indexOf("$('#limpar-tudo').addEventListener"),src.indexOf("document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && notificando)"));
  assert(!limpar.includes('interacaoResolver'));
  assert.match(src,/enviar\(\{tipo:'interacaoResposta',id:c.id,sim:sim,respostas:respostas\}\)/);
  assert.match(cs,/if \(!ativos.TryGetValue\(id, out p\)\) return false/);
});

test('integração externa fica apenas nos Ajustes, com comando separado por provedor',()=>{
  const {ctx,enviados,eventos}=ambiente();
  ctx.astReceber('claude',{tipo:'estado',logado:true,instalado:true,externa:true},true);
  ctx.astReceber('chatgpt',{tipo:'externaEstado',instalada:true,ligada:false},true);
  ctx.astReceber('claude',{tipo:'externa',ligada:true,texto:'Reabra a sessão'},true);
  assert.doesNotMatch(ctx.telaAssistente(),/data-as-externo|Reabra a sessão|Integração externa configurada/);
  const h=ctx.astIntegracoesHtml();
  assert.match(h,/aria-checked="true" data-as-externo="0" data-as-provedor="claude"/);
  assert.match(h,/aria-checked="false" data-as-externo="1" data-as-provedor="chatgpt"/);
  assert.match(h,/Reabra a sessão/);
  const ext={dataset:{asProvedor:'chatgpt',asExterno:'1'},disabled:false};
  eventos.click({target:{closest:s=>s==='[data-as-externo]'?ext:null}});
  assert.deepEqual(enviados.at(-1),{tipo:'assistenteExterno',ia:'chatgpt',ligar:true});
  assert.equal(ctx.asts.claude.externaOcupada,false);
  assert.equal(ctx.asts.chatgpt.externaOcupada,true);
});
test('notificações usam elementos do sino e toast em vez de moldura de destaque',()=>{
  const {ctx,$}=ambiente();
  const c=card('design','chatgpt',{perigo:true});
  assert.match(ctx.interacaoCard(c,true),/class="notif inter-card perigo"/);
  assert.match(ctx.interacaoHtml(c,true),/class="inter-cab toast-corpo"/);
  assert.match(ctx.interacaoHtml(c,true),/class="n-ic app inter-ic ia-chatgpt"/);
  ctx.interacoesReceber({revisao:1,cartoes:[c]});
  assert.match($('#pede-fixa').innerHTML,/class="toast-x inter-fechar" data-inter-recolher/);
  assert.equal($('#pede-fixa').style.top,'52px');
  assert.equal($('#pede-fixa').style.maxHeight,'650px');
  ctx.paraCima=()=>true;
  ctx.ilha.getBoundingClientRect=()=>({left:100,top:856,bottom:900,width:300,height:44});
  ctx.astAtualizarFixa();
  assert.equal($('#pede-fixa').style.top,'628px');
  const css=fs.readFileSync(path.join(__dirname,'../interface/estilo.css'),'utf8');
  assert.match(css,/\.pede-fixa \{[^}]*width: min\(460px/);
  assert.doesNotMatch(css,/\.pede-fixa\.perigo\s*\{[^}]*box-shadow/);
});
test('falha de instalação não anuncia sucesso; progresso e reparo são mostrados',()=>{
  const {ctx}=ambiente();
  ctx.astSelecionar('chatgpt');
  ctx.astReceber('chatgpt',{tipo:'instalando',texto:'Verificando o pacote…'},true);
  assert.match(ctx.telaAssistente(),/Verificando o pacote/);
  ctx.astReceber('chatgpt',{tipo:'estado',instalado:false,logado:false},true);
  ctx.astReceber('chatgpt',{tipo:'erroLogin',texto:'Não consegui baixar o pacote oficial.'},true);
  assert.match(ctx.telaAssistente(),/Não consegui baixar o pacote oficial/);
  assert.match(ctx.telaAssistente(),/Instalar agora/);
  ctx.astReceber('chatgpt',{tipo:'estado',instalado:true,logado:false,erro:'Não consegui consultar o Codex'},true);
  assert.match(ctx.telaAssistente(),/Reparar instalação/);
});

test('Claude exibe progresso, erro por etapa e reparo assim como Codex',()=>{
  const {ctx}=ambiente();
  ctx.astSelecionar('claude');
  ctx.astReceber('claude',{tipo:'instalando',texto:'Verificando o Claude Code…'},true);
  assert.match(ctx.telaAssistente(),/Verificando o Claude Code/);
  ctx.astReceber('claude',{tipo:'estado',instalado:true,logado:false,erro:'Não consegui consultar o Claude Code'},true);
  assert.match(ctx.telaAssistente(),/Reparar instalação/);
});

test('só pergunta ou permissão viva vira cartão; aviso de app e pedido expirado não aparecem',()=>{
  const {ctx,$}=ambiente();
  const antigo=card('nativo','chatgpt',{origem:'externa',titulo:'Conversa concluída',app:'ChatGPT'});
  const morto=card('morto','claude',{estado:'expirada',titulo:'Pedido velho'});
  ctx.interacoesReceber({revisao:1,cartoes:[antigo,morto]});
  assert.equal($('#pede-fixa').hidden,true);
  assert.equal(ctx.interacoesPendentes().length,0);
  assert.doesNotMatch($('#notifs-interacoes').innerHTML||'',/Conversa concluída|Pedido velho|<button/);
  ctx.interacoesReceber({revisao:2,cartoes:[antigo,morto,card('pergunta','chatgpt',{origem:'integracao'})]});
  assert.equal($('#pede-fixa').dataset.id,'pergunta');
  assert.match($('#pede-fixa').innerHTML,/data-inter-sim/);
  ctx.interacoesOcultos.pergunta=true; ctx.astAtualizarFixa();
  assert.equal($('#pede-fixa').hidden,true);
  assert.equal(ctx.interacoesPendentes().length,1);
});
test('avisos dos apps vão todos para o fluxo comum, mesmo com campo de resposta no Windows',()=>{
  const gerente=fs.readFileSync(path.join(__dirname,'../app/Ilhota/Gerente.cs'),'utf8');
  const metodo=gerente.slice(gerente.indexOf('void AvisosChegaram('),gerente.indexOf('// Ajustes > Abas'));
  assert.match(metodo,/foreach \(var chegada in novos\)/);
  assert.match(metodo,/ilhota\.notificacao\(/);
  assert.doesNotMatch(metodo,/Externo|\["interacao"\]/);
  assert.doesNotMatch(cs,/bool Externo\(|temEntrada/);
});
test('notificação comum que chega durante uma pergunta é retomada após recolhê-la',()=>{
  const {ctx,$}=ambiente();
  const render=src.slice(src.indexOf('  function mostrarToast(a)'),src.indexOf('  function tirarToast(rapido)'));
  Object.assign(ctx,{toastFila:[],guardarToast(a){ctx.toastFila.push({a,em:Date.now()});},toastLista:[],toastSobre:false,nomeApp:a=>a.app,avisando:false,autoEscondida:false,
    anotarApps(){},nivelApp(){return 'normal';},icAviso(){return ''},txtAviso(a){return a.titulo;},
    area(){},parteDe(){},setTimeout(){},clearTimeout(){},tirarToast(){}});
  // Implementação real de mostrarToast precisa apenas dos atributos do mock.
  let posto=null; $('#toast').insertBefore=el=>{posto=el;};
  ctx.document.createElement=()=>({dataset:{},setAttribute(){},classList:{add(){}},remove(){}});
  vm.runInContext(render,ctx);
  ctx.interacoesReceber({revisao:1,cartoes:[card('q','chatgpt',{origem:'integracao'})]});
  ctx.mostrarToast({id:10,app:'ChatGPT',titulo:'Concluído'});
  assert.equal(ctx.toastFila[0].a.id,10);
  assert.equal($('#toast').hidden,true);
  ctx.interacoesOcultos.q=true;ctx.astAtualizarFixa();
  assert.equal(ctx.toastFila.length,0);
  assert.equal($('#toast').hidden,false);
  assert.match(posto.innerHTML,/Concluído/);
});
test('leitor de avisos só avança cursor e suprime balões quando a consulta termina',()=>{
  const avisos=fs.readFileSync(path.join(__dirname,'../app/Ilhota/Sistema/Avisos.cs'),'utf8');
  const i=avisos.indexOf('if (resultado != 101)'), j=avisos.indexOf('versaoDados = versao;'), k=avisos.indexOf('ultimoId = Math.Max(0, idLido)');
  assert(i>=0 && j>i && k>j);
  assert.match(avisos,/if \(!SoNaIlhota \|\| !leituraOk\) return/);
  assert.match(avisos,/falhasLeitura >= 3/);
  assert.match(avisos,/DevolverBaloes\(\)/);
});

test('aviso provisório do WhatsApp não aparece; mensagem de verdade passa',()=>{
  const avisos=fs.readFileSync(path.join(__dirname,'../app/Ilhota/Sistema/Avisos.cs'),'utf8');
  const re=new RegExp(avisos.match(/@"(\^\(you may have[^"]+)"/)[1],'i');
  for(const t of ['You may have new messages','You may have new messages.','Você pode ter novas mensagens','Verificando se há mensagens novas…','Checking for new messages...'])assert(re.test(t),t);
  for(const t of ['oi','Mensagem nova','3 mensagens novas','you may have new messages from me, look'])assert(!re.test(t),t);
  assert.match(avisos,/textos\.Count == 0 \|\| Provisorio\(aumid, textos\)/);
  assert(avisos.indexOf('ultimaChegada = chegadaLida')<avisos.indexOf('lidos.RemoveAll(DoAppWhats)'));
});

test('0.16.30: detalhe do pedido externo nunca esconde campo desconhecido',()=>{
  const {ctx}=ambiente(), h=o=>ctx.interacaoHtml(card('x','claude',{origem:'integracao',titulo:'Permissão em Claude · Bash',detalhe:'Sessão: s\nProjeto: C:\\p\n'+JSON.stringify(o)}),true);
  assert.match(h({command:'npm i'}),/Rodar um comando no PC[\s\S]*<code class="inter-cod">npm i<\/code>/);
  assert.match(h({command:'npm i',outro:'cuidado'}),/Quer usar: Bash[\s\S]*cuidado/);
});
test('0.16.30: WhatsApp só descarta aviso igual da outra origem',()=>{
  const avisos=fs.readFileSync(path.join(__dirname,'../app/Ilhota/Sistema/Avisos.cs'),'utf8');
  const m=avisos.slice(avisos.indexOf('static bool WhatsAppRepetido'),avisos.indexOf('public static bool WhatsAppAvisou'));
  assert.match(m,/a\["titulo"\]/);assert.match(m,/a\["texto"\]/);assert.match(m,/Recente\(a, 15\)/);
});
