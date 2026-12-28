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
}

static class Program
{
    static void Assert(bool ok, string msg) { if (!ok) throw new Exception(msg); }
    // 0.25.1: jogo em tela cheia dispara dezenas de avisos de monitor; a ilha só é refeita se algo mudou, e fora do jogo
    static void TestarMonitores()
    {
        const string dois="D1 0,0,1920x1080 96 principal;D2 -1920,0,1920x1080 96", um="D1 0,0,1920x1080 96 principal";
        Assert(Ilhota.Monitores.Decidir(dois,dois,true)==Ilhota.Monitores.Acao.Nada,"Aviso sem mudança refez a ilha (em jogo)");
        Assert(Ilhota.Monitores.Decidir(dois,dois,false)==Ilhota.Monitores.Acao.Nada,"Aviso sem mudança refez a ilha");
        Assert(Ilhota.Monitores.Decidir(um,dois,true)==Ilhota.Monitores.Acao.Esperar,"Mudança durante o jogo não esperou");
        Assert(Ilhota.Monitores.Decidir(um,dois,false)==Ilhota.Monitores.Acao.Recriar,"Mudança real não refez a ilha");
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

    // 0.30: o que o Assistente deixou no PC sai, e o que é da pessoa fica
    static void TestarFaxina(string pasta)
    {
        const string outro="{\"type\":\"command\",\"command\":\"meu-aviso.exe\"}", nosso="{\"type\":\"command\",\"command\":\"C:\\\\x\\\\IlhotaInteracoes.exe\",\"timeout\":600}";
        string r=Faxina.SemGancho("{\"model\":\"opus\",\"hooks\":{\"Stop\":[{\"hooks\":["+outro+"]}],\"PermissionRequest\":[{\"matcher\":\"\",\"hooks\":["+outro+"]},{\"matcher\":\"\",\"hooks\":["+nosso+"]}]}}");
        using (var d=JsonDocument.Parse(r))
        {
            var h=d.RootElement.GetProperty("hooks");
            Assert(!r.Contains("IlhotaInteracoes") && d.RootElement.GetProperty("model").GetString()=="opus" && h.GetProperty("Stop").GetArrayLength()==1 && h.GetProperty("PermissionRequest").GetArrayLength()==1 && r.Contains("meu-aviso.exe"),"Faxina mexeu no gancho de outro programa");
        }
        r=Faxina.SemGancho("{\"a\":1,\"hooks\":{\"PermissionRequest\":[{\"hooks\":["+nosso+"]}]}}"); Assert(JsonDocument.Parse(r).RootElement.EnumerateObject().Count()==1,"Gancho sozinho deixou resto");
        Assert(Faxina.SemGancho("{\"hooks\":{\"PermissionRequest\":[{\"hooks\":["+outro+"]}]}}")==null,"Faxina quis mudar sem motivo");
        r=Faxina.SemPerguntas("{\"n\":1234567890123456789,\"mcpServers\":{\"meu\":{\"command\":\"a\"},\"ilhota_interacoes\":{\"command\":\"C:\\\\IlhotaInteracoes.exe\"}}}");
        Assert(!r.Contains("ilhota") && r.Contains("\"meu\"") && r.Contains("1234567890123456789"),"Lista de servidores errada");
        r=Faxina.SemPerguntasToml("model = \"x\"\r\n\r\n[mcp_servers.meu]\r\ncommand = \"a\"\r\n\r\n[mcp_servers.ilhota_interacoes]\r\ncommand = 'C:\\IlhotaInteracoes.exe'\r\nargs = [\"--mcp\", \"chatgpt\"]\r\n\r\n[mcp_servers.ilhota_interacoes.env]\r\nA = \"1\"\r\n\r\n[tools]\r\nweb = true\r\n");
        Assert(r=="model = \"x\"\r\n\r\n[mcp_servers.meu]\r\ncommand = \"a\"\r\n\r\n[tools]\r\nweb = true\r\n","config.toml errado: "+r);
        Assert(Faxina.SemPerguntasToml("a = 1\n[mcp_servers.ilhota_interacoes]\ncommand = 'x'")=="a = 1\n","config.toml errado no fim do arquivo");
        string p=Path.Combine(pasta,"assistente-codex"), lixo=Path.Combine(p,"runtime","a.exe"), meu=Path.Combine(p,"trabalho","meu.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(lixo)); Directory.CreateDirectory(Path.GetDirectoryName(meu)); File.WriteAllText(lixo,"x"); File.SetAttributes(lixo,FileAttributes.ReadOnly); File.WriteAllText(meu,"x");
        Faxina.Apagar(p); Assert(!File.Exists(lixo) && File.Exists(meu),"Faxina apagou o arquivo da pessoa ou deixou o programa");
        File.Delete(meu); Faxina.Apagar(p); Assert(!Directory.Exists(p),"Faxina deixou a pasta vazia");
    }

    // 0.30.1: os balões do Windows voltam como estavam, mesmo se a Ilhota fechar de repente ou esconder duas vezes
    static void TestarBaloes(string pasta)
    {
        var u=Microsoft.Win32.Registry.CurrentUser; const string raiz=@"Software\IlhotaTeste"; u.DeleteSubKeyTree(raiz,false);
        Baloes.CFG=raiz+@"\Settings"; Baloes.RAIZ=raiz+@"\Ilhota"; string arq=Path.Combine(pasta,"baloes-originais.txt");
        object V(string a){ using var k=u.OpenSubKey(Baloes.CFG+"\\"+a); return k?.GetValue("ShowBanner"); }
        void P(string a,int v){ using var k=u.CreateSubKey(Baloes.CFG+"\\"+a); k.SetValue("ShowBanner",v,Microsoft.Win32.RegistryValueKind.DWord); }
        string[] apps={"A.com!App","B com espaço","C","Ilhota.X"};
        try
        {
            u.CreateSubKey(Baloes.CFG+@"\A.com!App").Dispose(); P("B com espaço",1); P("C",0);
            Baloes.Conferir(false,arq); Assert((int)V("C")==0,"PC novo: mexeu na escolha da pessoa");
            Baloes.Esconder(apps); Baloes.Esconder(apps); Assert((int)V("A.com!App")==0&&(int)V("B com espaço")==0&&V("Ilhota.X")==null,"Não escondeu os balões");
            Baloes.Devolver(); Assert(V("A.com!App")==null&&(int)V("B com espaço")==1&&(int)V("C")==0,"Balões não voltaram como estavam");
            Baloes.Devolver(); Assert(V("A.com!App")==null&&(int)V("B com espaço")==1,"Devolver de novo mudou algo");
            u.DeleteSubKeyTree(Baloes.RAIZ,false); P("A.com!App",0); P("B com espaço",0); File.WriteAllText(arq,"A.com!App=0");
            Baloes.Conferir(true,arq); Assert(V("A.com!App")==null&&V("B com espaço")==null&&V("C")==null&&!File.Exists(arq),"Não corrigiu o que a versão antiga deixou");
            P("C",0); Baloes.Conferir(true,arq); Assert((int)V("C")==0,"Corrigiu mais de uma vez");
        }
        finally { u.DeleteSubKeyTree(raiz,false); }
    }

    static async Task Main(string[] args)
    {
        Ilhota.Dados.PastaLocal=args[0];
        Directory.CreateDirectory(args[0]);
        TestarContas(); TestarMonitores(); TestarFaxina(args[0]); TestarBaloes(args[0]);
        await LetraTestes.Rodar(); LimpezaTestes.Rodar();
        Console.WriteLine("Testes do programa: OK");
    }
}
