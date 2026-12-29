using System.Text.Json;
using Ilhota.Sistema;

namespace Ilhota
{
    static class Dados
    {
        public static string PastaLocal;
        public static string PastaTeste; public static string Pasta => PastaTeste ?? Path.GetTempPath();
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

    // 0.34: o recorte pega duas telas, também com a segunda à esquerda (medida negativa) e de outro tamanho
    static void TestarCaptura()
    {
        using var a=new System.Drawing.Bitmap(100,80); using(var g=System.Drawing.Graphics.FromImage(a)) g.Clear(System.Drawing.Color.Red);
        using var b=new System.Drawing.Bitmap(60,50); using(var g=System.Drawing.Graphics.FromImage(b)) g.Clear(System.Drawing.Color.Blue);
        var telas=new List<(System.Drawing.Rectangle,System.Drawing.Bitmap)>{(new(0,0,100,80),a),(new(-60,10,60,50),b)};
        System.Drawing.Bitmap R(string j){ using var d=System.Text.Json.JsonDocument.Parse(j); return Captura.Recortar(telas,d.RootElement); }
        bool Cor(System.Drawing.Bitmap i,int x,int y,System.Drawing.Color c)=>i.GetPixel(x,y).ToArgb()==c.ToArgb();
        using(var r=R("{\"x\":-20,\"y\":20,\"w\":50,\"h\":30}")) Assert(r.Width==50&&r.Height==30&&Cor(r,5,5,System.Drawing.Color.Blue)&&Cor(r,30,5,System.Drawing.Color.Red),"Recorte entre as duas telas");
        using(var r=R("{\"x\":-60,\"y\":0,\"w\":160,\"h\":80}")) Assert(r.Width==160&&r.Height==80&&Cor(r,5,3,System.Drawing.Color.Black)&&Cor(r,5,30,System.Drawing.Color.Blue)&&Cor(r,150,70,System.Drawing.Color.Red),"Todas as telas");
        using(var r=R("{\"x\":10,\"y\":10,\"w\":20,\"h\":20}")) Assert(r.Width==20&&Cor(r,10,10,System.Drawing.Color.Red),"Recorte numa tela só");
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

    // 0.32: notas: uma por vez, sem perder as outras; arquivo estragado usa a cópia; a lixeira esvazia sozinha em 30 dias
    static void TestarNotas()
    {
        string p=Path.Combine(Path.GetTempPath(),"ilhota-notas-"+Guid.NewGuid()); Directory.CreateDirectory(p); Ilhota.Dados.PastaTeste=p; string arq=Path.Combine(p,"notas.json");
        string M(string j)=>Notas.Mudar(JsonDocument.Parse(j).RootElement); int N(){ Notas.Esquecer(); return JsonDocument.Parse(Notas.Json()).RootElement.GetArrayLength(); }
        try
        {
            Assert(N()==0&&Notas.Fora()==(false,false),"Notas: começo não é vazio");
            M("{\"op\":\"salvar\",\"nota\":{\"id\":\"a\",\"t\":\"Ação\",\"h\":\"<p>1</p>\"}}"); M("{\"op\":\"salvar\",\"nota\":{\"id\":\"b\",\"t\":\"B\",\"ad\":{\"p\":\"mesa\"}}}"); Assert(N()==2&&Notas.Fora()==(true,false),"Notas: não guardou as duas");
            M("{\"op\":\"salvar\",\"nota\":{\"id\":\"a\",\"t\":\"Outra\",\"solta\":{\"x\":1}}}"); Assert(N()==2&&Notas.Json().Contains("Outra")&&Notas.Json().Contains("\"B\"")&&Notas.Fora()==(true,true),"Notas: mudar uma mexeu na outra");
            var antes=File.ReadAllText(arq); Assert(M("{\"op\":\"vivo\",\"nota\":{\"id\":\"a\",\"t\":\"Voando\"}}").Contains("Voando")&&File.ReadAllText(arq)==antes&&!Notas.Json().Contains("Voando"),"Notas: arrastar gravou");
            M("{\"op\":\"apagar\",\"ids\":[\"a\"]}"); Assert(N()==2,"Notas: apagou uma que não estava na lixeira");
            long agora=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), velho=agora-31L*86400000;
            M("{\"op\":\"salvar\",\"nota\":{\"id\":\"a\",\"lx\":"+agora+",\"solta\":{\"x\":1}}}"); Assert(N()==2&&Notas.Fora()==(true,false),"Notas: excluída continua fora da ilha");
            M("{\"op\":\"salvar\",\"nota\":{\"id\":\"c\",\"lx\":"+velho+"}}"); Assert(N()==2,"Notas: a de 31 dias na lixeira ficou");
            M("{\"op\":\"apagar\",\"ids\":[\"a\"]}"); Assert(N()==1,"Notas: não esvaziou a lixeira");
            File.WriteAllText(arq,"{\"notas\":[{\"id\":"); Assert(N()>=1&&File.Exists(arq+".estragado"),"Notas: arquivo estragado perdeu tudo");
        }
        finally { Ilhota.Dados.PastaTeste=null; Notas.Esquecer(); Directory.Delete(p,true); }
    }

    static async Task Main(string[] args)
    {
        Ilhota.Dados.PastaLocal=args[0];
        Directory.CreateDirectory(args[0]);
        TestarContas(); TestarMonitores(); TestarFaxina(args[0]); TestarBaloes(args[0]); TestarNotas(); TestarCaptura();
        await LetraTestes.Rodar(); LimpezaTestes.Rodar();
        Console.WriteLine("Testes do programa: OK");
    }
}
