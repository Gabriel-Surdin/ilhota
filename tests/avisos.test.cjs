const test=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const ler=p=>fs.readFileSync(path.join(__dirname,'..',p),'utf8').replace(/\r\n/g,'\n');
const avisos=ler('app/Ilhota/Sistema/Avisos.cs'),sites=ler('app/Ilhota/Sites.cs'),gerente=ler('app/Ilhota/Gerente.cs'),site=ler('interface/avisos-site.js'),js=ler('interface/app.js');
test('leitura do Windows é rápida e só o WhatsApp espera confirmação',()=>{
  assert.match(avisos,/PRAGMA data_version/);assert.match(avisos,/Thread\.Sleep\(leituraOk \? 250 : 2000\)/);
  assert.doesNotMatch(avisos,/Thread\.Sleep\(1200\)/);assert.match(avisos,/lidos\.Where\(DoAppWhats\)/);
});
test('o que saiu da lista do Windows sai do sino, mas nunca por leitura incompleta',()=>{
  const m=avisos.slice(avisos.indexOf('static bool TirarAusentes'),avisos.indexOf('static Dictionary<string, object> Montar('));
  assert(m.indexOf('if (res != 101) return false')<m.indexOf('RemoveAll'));
});
test('o aviso desce antes da lista completa',()=>{
  const m=gerente.slice(gerente.indexOf('void AvisosChegaram('),gerente.indexOf('public void AbrirConversa('));
  assert(m.indexOf('ilhota.notificacao(')<m.indexOf('ilhota.avisos('));
});
test('site: só o próprio mensageiro avisa, sem "0 não lidas", e o registro não guarda nomes nem textos',()=>{
  assert.match(sites,/u\.Host != new Uri\(inicio\)\.Host/);assert.doesNotMatch(sites,/conversa não lida/);assert.match(sites,/if \(novas <= 0 \|\| listaLida/);
  for(const l of sites.match(/Dados\.Log\([^\n]*/g))assert.doesNotMatch(l,/conversa \+|previa|titulo|n\.Body/);
  assert.doesNotMatch(site,/fetch\((?!src)|XMLHttpRequest|sendBeacon|WebSocket/);
});
test('fila: nada se perde com o painel aberto, e o que foi lido não desce mais',()=>{
  const ini=js.indexOf('  function guardarToast(a) {'),fim=js.indexOf('  // aviso que desce (não rouba',ini);
  const ctx=vm.createContext({toastFila:[],$:()=>({classList:{add(){},remove(){}},offsetWidth:1})});vm.runInContext(js.slice(ini,fim),ctx);
  for(let i=1;i<9;i++){ctx.guardarToast({id:i});ctx.guardarToast({id:i});}
  assert.deepEqual([...ctx.toastFila].map(x=>x.a.id),[3,4,5,6,7,8]);
  assert.match(js,/if \(aberta \|\| buscando \|\| bandejando \|\| calendariando[^\n]*guardarToast\(a\); return;/);
});
test('aviso de site sem ícone usa a marca, nunca o sino',()=>{
  const ini=js.indexOf('  function marcaDoAviso(a) {'),fim=js.indexOf('  // avisos de programas sem cadastro',ini);
  const ctx=vm.createContext({SUBS:{whatsapp:[['whatsapp','zap'],['discord','discord'],['teams','teams'],['slack','slack']]},fonteDoAviso:a=>a.site||(a.whatsapp?'whatsapp':null),svg:n=>'<svg '+n+'>'});
  vm.runInContext(js.slice(ini,fim),ctx);
  for(const [s,i] of [['whatsapp','zap'],['discord','discord'],['teams','teams'],['slack','slack']]){const h=ctx.icAviso({site:s,icone:'',img:''});assert(h.includes('marca-'+s)&&h.includes('<svg '+i));assert(!h.includes('<svg sino'));}
  assert.match(ctx.icAviso({site:'whatsapp',icone:'',img:'data:x'}),/data:x.*mini marca marca-whatsapp/);
  assert.match(ctx.icAviso({whatsapp:true,icone:'data:app',img:''}),/data:app/);
  assert.match(ctx.icAviso({app:'X',icone:'',img:''}),/<svg sino/);
});
