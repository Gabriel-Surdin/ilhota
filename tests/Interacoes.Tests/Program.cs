using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Ilhota.Sistema;

namespace Ilhota
{
    static class Dados
    {
        public static string PastaLocal;
        public static string Pasta => Path.GetTempPath();
        public static string Programa => AppContext.BaseDirectory;
        public static void Log(string s) => Console.Error.WriteLine(s);
    }
    static class Nativo { [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); }
}
namespace Ilhota.Sistema
{
    static class Som { public static string Icone(string _) => ""; }
    static class Processos { public static string Caminho(int _) => ""; public static string Descricao(string _) => ""; }
    static class Tecla { public static bool Ligada = true; }
    static class Avisos { public static void AbrirApp(string _) { } }
    static class CodexAssistente { public static string Achar() => null; }
    static class Assistente
    {
        public static string AcharClaude() => null;
        public static Task<(int,string)> Rodar(string a, string b, int c) => Task.FromResult((-1,""));
        public static Interacoes.Pergunta[] Perguntas(JsonElement i,bool codex) => Array.Empty<Interacoes.Pergunta>();
    }
}

static class Program
{
    static void Assert(bool ok, string msg) { if (!ok) throw new Exception(msg); }
    static JsonElement[] Cards() => JsonSerializer.SerializeToElement(Interacoes.Estado()).GetProperty("cartoes").EnumerateArray().ToArray();
    static string Id(string titulo) => Cards().Single(x=>x.GetProperty("titulo").GetString()==titulo).GetProperty("id").GetString();
    static async Task<string> WaitCard(string titulo)
    {
        for (int i=0;i<100;i++) { if (Cards().Any(x=>x.GetProperty("titulo").GetString()==titulo)) return Id(titulo); await Task.Delay(80); }
        throw new Exception("Cartão não chegou: "+titulo);
    }
    // 0.25.1: jogo em tela cheia dispara dezenas de avisos de monitor; a ilha só é refeita se algo mudou, e fora do jogo
    static void TestarMonitores()
    {
        const string dois="D1 0,0,1920x1080 96 principal;D2 -1920,0,1920x1080 96", um="D1 0,0,1920x1080 96 principal";
        Assert(Ilhota.Monitores.Decidir(dois,dois,true)==Ilhota.Monitores.Acao.Nada,"Aviso sem mudança refez a ilha (em jogo)");
        Assert(Ilhota.Monitores.Decidir(dois,dois,false)==Ilhota.Monitores.Acao.Nada,"Aviso sem mudança refez a ilha");
        Assert(Ilhota.Monitores.Decidir(um,dois,true)==Ilhota.Monitores.Acao.Esperar,"Mudança durante o jogo não esperou");
        Assert(Ilhota.Monitores.Decidir(um,dois,false)==Ilhota.Monitores.Acao.Recriar,"Mudança real não refez a ilha");
    }
    static void TestarPacote(string pasta)
    {
        var baseDir = Path.Combine(pasta, "teste-pacote");
        Directory.CreateDirectory(baseDir);
        string Gerar(string nome, string entrada, TarEntryType tipo)
        {
            string arq = Path.Combine(baseDir, nome + ".tar.gz");
            using var file = File.Create(arq);
            using var gz = new GZipStream(file, CompressionMode.Compress);
            using var tar = new TarWriter(gz, TarEntryFormat.Pax, false);
            var e = new PaxTarEntry(tipo, entrada);
            if (tipo == TarEntryType.RegularFile) e.DataStream = new MemoryStream(new byte[]{1,2,3});
            else if (tipo == TarEntryType.SymbolicLink) e.LinkName = "../fora";
            tar.WriteEntry(e); return arq;
        }
        var bom = Gerar("bom", "bin/teste.exe", TarEntryType.RegularFile);
        string sha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(bom)));
        Assert(CodexInstalacao.Integridade(bom, new FileInfo(bom).Length, sha), "Hash correto recusado");
        Assert(!CodexInstalacao.Integridade(bom, new FileInfo(bom).Length, new string('0',64)), "Hash errado aceito");
        Assert(!CodexInstalacao.Integridade(bom, 1, sha), "Tamanho errado aceito");
        var dir = Path.Combine(baseDir,"ok"); CodexInstalacao.Extrair(bom,dir);
        Assert(File.ReadAllBytes(Path.Combine(dir,"bin","teste.exe")).SequenceEqual(new byte[]{1,2,3}),"Extração incorreta");
        foreach (var (nome, entrada, tipo) in new[]{("escape","../fora",TarEntryType.RegularFile), ("ads","bin/teste:stream",TarEntryType.RegularFile),("link","link",TarEntryType.SymbolicLink)})
        {
            bool negou=false;
            var arq=Gerar(nome,entrada,tipo);
            try { CodexInstalacao.Extrair(arq,Path.Combine(baseDir,nome)); } catch (InvalidDataException) { negou=true; }
            Assert(negou,"Entrada de tar insegura aceita: "+nome);
        }
        Assert(!File.Exists(Path.Combine(baseDir,"fora")), "Arquivo escapou da raiz");
        Console.WriteLine("Pacote Codex: SHA/tamanho, extração e restrições de caminho OK");
    }

    static void TestarRuntime(string home)
    {
        string baseDir=Path.Combine(home,"teste-runtime");
        string slot=RuntimeAssistente.NovaPasta(baseDir,"1.2.3");
        string arquivo=Path.Combine(slot,"programa.exe");
        File.WriteAllBytes(arquivo,new byte[]{1,2,3});
        string sha=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(arquivo)));
        Assert(ClaudeInstalacao.Integridade(arquivo,sha),"Hash Claude válido recusado");
        Assert(!ClaudeInstalacao.Integridade(arquivo,new string('0',64)),"Hash Claude errado aceito");
        string Resolver(string p) => File.Exists(Path.Combine(p,"programa.exe")) ? p : null;
        Assert(RuntimeAssistente.Buscar(baseDir,"1.2.3",Resolver)==null,"Slot não verificado ficou disponível");
        using (var bloqueio = new FileStream(arquivo,FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            // No Windows este handle impede exclusão/movimentação do arquivo.
            // Publicar não deve mover nem excluir o executável.
            RuntimeAssistente.Concluir(slot,"1.2.3");
            Assert(RuntimeAssistente.Buscar(baseDir,"1.2.3",Resolver)==slot,"Slot com arquivo em uso não foi publicado");
            RuntimeAssistente.LimparIncompleta(slot,"1.2.3");
            Assert(File.Exists(arquivo),"Slot publicado foi removido");
        }
        var incompleta=RuntimeAssistente.NovaPasta(baseDir,"1.2.3");
        File.WriteAllText(Path.Combine(incompleta,"programa.exe"),"incompleto");
        File.WriteAllText(Path.Combine(incompleta,".ilhota-pronto"),"1.2");
        Assert(RuntimeAssistente.Buscar(baseDir,"1.2.3",Resolver)==slot,"Marcador truncado foi aceito");
        RuntimeAssistente.LimparIncompleta(incompleta,"1.2.3");
        Assert(!Directory.Exists(incompleta) && Directory.Exists(slot),"Limpeza de slot incorreta");
        Assert(ClaudeInstalacao.LerAutenticacao("{\"loggedIn\":false}\nwarning",out bool logado) && !logado,"Sem login não detectado");
        Assert(ClaudeInstalacao.LerAutenticacao("{\"loggedIn\":true}",out logado) && logado,"Login não detectado");
        Assert(!ClaudeInstalacao.LerAutenticacao("erro",out _),"Falha do CLI virou status válido");
        Console.WriteLine("Runtime publicado sem mover arquivo em uso; marcador, SHA Claude e estado de autenticação OK");
    }

    static async Task TestarClaudeReal(string home)
    {
        var (ok,erro)=await ClaudeInstalacao.Instalar(home,Console.WriteLine);
        Assert(ok,erro);
        string exe=ClaudeInstalacao.Achar(home);
        Assert(exe!=null && ClaudeInstalacao.Integridade(exe),"Claude publicado não detectado");
        var perfil=Path.Combine(home,"perfil-teste");
        Assert(await ClaudeInstalacao.Verificar(exe,perfil),"Binário Claude publicado não executou");
        var (_,saida)=await ClaudeInstalacao.Executar(exe,"auth status --json",perfil);
        Assert(ClaudeInstalacao.LerAutenticacao(saida,out bool logado) && !logado,"Auth status não retornou estado sem conta");
        // Repetir a instalação deve reconhecer o runtime sem criar outro slot.
        var novamente=await ClaudeInstalacao.Instalar(home,Console.WriteLine);
        Assert(novamente.ok && ClaudeInstalacao.Achar(home)==exe,"Repetição duplicou a instalação");
        Console.WriteLine("Claude Code oficial: download, SHA, execução, descoberta, auth status sem login e reutilização OK");
    }

    static async Task TestarCodexReal(string home)
    {
        var (ok, erro) = await CodexInstalacao.Instalar(home, Console.WriteLine);
        Assert(ok, erro);
        string exe = CodexInstalacao.Executavel(CodexInstalacao.Raiz(home));
        Assert(!Path.GetDirectoryName(exe).Equals(Path.Combine(home,"runtime",CodexInstalacao.Versao,"bin"),StringComparison.OrdinalIgnoreCase),"Codex não usou slot novo");
        var novamente=await CodexInstalacao.Instalar(home,Console.WriteLine);
        Assert(novamente.ok && CodexInstalacao.Executavel(CodexInstalacao.Raiz(home))==exe,"Repetição duplicou o Codex");
        Assert(await CodexInstalacao.Verificar(exe,home), "Binário publicado não executou");
        var psi = new ProcessStartInfo(exe,"app-server --listen stdio://"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true,WorkingDirectory=home};
        psi.Environment["CODEX_HOME"]=home; psi.Environment.Remove("OPENAI_API_KEY");
        using var p=Process.Start(psi);
        var stderr=p.StandardError.ReadToEndAsync();
        try
        {
            await p.StandardInput.WriteLineAsync("""{"id":1,"method":"initialize","params":{"clientInfo":{"name":"ilhota-test","title":"Ilhota Test","version":"0.16.26"},"capabilities":{"experimentalApi":true}}}""");
            await p.StandardInput.FlushAsync();
            using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(35));
            async Task<JsonElement> Resposta(int id)
            {
                while (true)
                {
                    var l=await p.StandardOutput.ReadLineAsync(cts.Token);
                    if(l==null)throw new Exception("Codex encerrou antes de responder");
                    using var d=JsonDocument.Parse(l);
                    if(d.RootElement.TryGetProperty("id",out var v) && v.ValueKind==JsonValueKind.Number && v.GetInt32()==id)
                    {
                        Assert(!d.RootElement.TryGetProperty("error",out _),"RPC recusado: "+l);
                        return d.RootElement.GetProperty("result").Clone();
                    }
                }
            }
            await Resposta(1);
            await p.StandardInput.WriteLineAsync("""{"method":"initialized"}""");
            await p.StandardInput.WriteLineAsync("""{"id":2,"method":"account/read","params":{"refreshToken":false}}""");
            await p.StandardInput.FlushAsync();
            await Resposta(2);
            Console.WriteLine("Codex oficial: download, integridade, execução, initialize e account/read OK (sem login)");
        }
        finally{try{p.Kill(true);}catch{} await p.WaitForExitAsync();}
    }

    static void TestarContas()
    {
        foreach (var (site,url,certo) in new (string,string,bool?)[] {
            ("teams","https://teams.cloud.microsoft/",true),("teams","https://login.microsoftonline.com/common/oauth2/v2.0/authorize?x=1",false),("teams","https://login.live.com/x",false),("teams","https://sso.empresa.com/",null),
            ("discord","https://discord.com/channels/@me",true),("discord","https://discord.com/login?redirect_to=%2Fchannels",false),("discord","https://discord.com/app",null),("discord","https://discord.com/loginx",null),
            ("slack","https://app.slack.com/client/T1/C1",true),("slack","https://slack.com/intl/pt-br/signin",false),("slack","https://app.slack.com/workspace-signin",false),("slack","https://naoslack.com/client",null),
            ("whatsapp","https://web.whatsapp.com/",null),("teams","",null),("teams","about:blank",null) })
            Assert(ContaDoSite.Dentro(site,url)==certo,"Conta errada: "+site+" "+url);
    }

    static async Task Main(string[] args)
    {
        Ilhota.Dados.PastaLocal=args[0];
        Directory.CreateDirectory(args[0]);
        TestarContas();
        await LetraTestes.Rodar(); LimpezaTestes.Rodar();
        if (args.Length==2 && args[1]=="claude") { await TestarClaudeReal(args[0]); return; }
        if (args.Length==2 && args[1]=="codex") { await TestarCodexReal(args[0]); return; }
        if (args.Length==2 && args[1]=="restore")
        {
            Assert(Cards().Any(x=>x.GetProperty("titulo").GetString()=="recuperar" && x.GetProperty("estado").GetString()=="expirada"),"Pedido da sessão encerrada foi reativado");
            Assert(!Cards().Any(x=>x.GetProperty("titulo").GetString() is "local" or "externo"),"Pedido já expirado voltou depois de reiniciar");
            Assert(!Interacoes.Responder(Id("recuperar"),true,new()),"Aprovação antiga executável");
            Console.WriteLine("Restauração segura OK");return;
        }
        TestarMonitores();
        TestarPacote(args[0]);
        TestarRuntime(args[0]);
        var a=Interacoes.Pedir("claude","Mover arquivos","origem → destino");
        var b=Interacoes.Pedir("chatgpt","Pergunta","",perguntas:new[]{new Interacoes.Pergunta("id","Escolha",new[]{new Interacoes.Opcao("sim","")},false,false)});
        Assert(!Interacoes.Responder("inventado",true,new()),"ID inventado aceito");
        Assert(!Interacoes.Responder(Id("Pergunta"),true,new()),"Resposta vazia aceita");
        Assert(!Interacoes.Responder(Id("Pergunta"),true,new(){["id"]=new[]{"outro"}}),"Alternativa inválida aceita");
        var id=Id("Mover arquivos");
        var clicks=await Task.WhenAll(Enumerable.Range(0,20).Select(_=>Task.Run(()=>Interacoes.Responder(id,true,new()))));
        Assert(clicks.Count(x=>x)==1 && (await a).sim,"Aprovação não foi única");
        Assert(!b.IsCompleted,"Aprovação atingiu outro provedor");
        Assert(Interacoes.Responder(Id("Pergunta"),true,new(){["id"]=new[]{"sim"}}),"Resposta válida recusada");
        Assert((await b).respostas["id"].Single()=="sim","Resposta entregue incorretamente");
        var ext=Interacoes.Pedir("claude","externo","",origem:"integracao");
        var local=Interacoes.Pedir("claude","local",""); Interacoes.Cancelar("claude");
        Assert(!(await local).respondido && !ext.IsCompleted,"Cancelamento de sessão cruzou origem");
        Interacoes.CancelarOrigem("claude","integracao");
        Assert(!(await ext).respondido,"Cancelamento foi tratado como permissão explícita");
        File.WriteAllText(Path.Combine(args[0],"interacoes-chatgpt.ativo"),"1");
        PonteExterna.Ligar();
        async Task Hook(bool permitir)
        {
            var psi=new ProcessStartInfo(args[1],"--hook chatgpt"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};
            using var p=Process.Start(psi);
            await p.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new {hook_event_name="PermissionRequest",tool_name="Bash",session_id="test",cwd=@"C:\synthetic",tool_input=new {command="echo synthetic"}}));
            p.StandardInput.Close();
            string tit="Permissão em ChatGPT · Bash";
            string cid=await WaitCard(tit);
            Assert(!p.HasExited,"Hook retornou antes da decisão");
            Assert(Interacoes.Responder(cid,permitir,new()),"Resposta ao hook não aceita");
            string saida=await p.StandardOutput.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(10));
            await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
            using var doc=JsonDocument.Parse(saida);
            Assert(doc.RootElement.GetProperty("hookSpecificOutput").GetProperty("decision").GetProperty("behavior").GetString()==(permitir?"allow":"deny"),"Decisão do hook divergente");
        }
        await Hook(true);await Hook(false);
        using (var p=Process.Start(new ProcessStartInfo(args[1],"--mcp chatgpt"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true}))
        {
            await p.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"perguntar","arguments":{"pergunta":"Qual opção?","opcoes":["A","B"]}}}""");
            await p.StandardInput.FlushAsync();
            var cid=await WaitCard("Pergunta da sessão externa");
            Assert(Interacoes.Responder(cid,true,new(){["0"]=new[]{"B"}}),"Resposta MCP recusada");
            var l=await p.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10));
            using var doc=JsonDocument.Parse(l);
            Assert(doc.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()=="B","Resposta MCP incorreta");
            p.StandardInput.Close();
            await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        }
        // Simula uma sessão viva que seria encerrada ao reiniciar a Ilhota.
        _=Interacoes.Pedir("chatgpt","recuperar","pendente");
        PonteExterna.Parar();
        Console.WriteLine("Fila, permissões simultâneas, cancelamento, hook e MCP: OK");
    }
}
