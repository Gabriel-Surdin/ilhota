// Tradução na pesquisa ("traduzir bom dia", "good morning em português"). Mesmo tradutor da letra das músicas:
// o que o Google usa no navegador, sem contrato oficial (pode parar um dia; aí a pesquisa só não mostra a tradução).
using System.Text;
using System.Text.Json;

namespace Ilhota.Sistema;

static class Traducao
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(8) };
    static async Task<(string texto, string de)> Ir(string texto, string para, string de = "auto")
    {
        using var resp = await http.PostAsync("https://translate.googleapis.com/translate_a/single?client=gtx&sl=" + Uri.EscapeDataString(de) + "&tl=" + Uri.EscapeDataString(para) + "&dt=t",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["q"] = texto }));
        resp.EnsureSuccessStatusCode();
        var j = JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement; var sb = new StringBuilder();
        foreach (var s in j[0].EnumerateArray()) if (s[0].ValueKind == JsonValueKind.String) sb.Append(s[0].GetString());
        return (sb.ToString().Trim(), j.GetArrayLength() > 2 && j[2].ValueKind == JsonValueKind.String ? j[2].GetString() : "");
    }
    // para = "" : para português; se já estiver em português, para inglês
    public static async Task<object> Pedir(string q, string texto, string para, string de = "auto")
    {
        try
        {
            string alvo = para == "" ? "pt" : para; var r = await Ir(texto, alvo, de);
            if (para == "" && r.de.StartsWith("pt")) { alvo = "en"; r = await Ir(texto, alvo); }
            return new { q, texto = r.texto, de = r.de, para = alvo };
        }
        catch (Exception e) { Dados.Log("tradução: " + e.Message); return new { q, texto = "", de = "", para }; }
    }
}
