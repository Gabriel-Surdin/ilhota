// 0.24: a letra é achada com o título variado, e música errada não passa. Sem internet: respostas inventadas.
using System.Text.Json;
using Ilhota.Sistema;

static class LetraTestes
{
    sealed record Faixa(string trackName, string artistName, double duration, string syncedLyrics, string plainLyrics);
    static void Ok(bool x, string m) { if (!x) throw new Exception("letra: " + m); }
    static Func<string, Task<JsonElement?>> Base(params Faixa[] f) => _ => Task.FromResult<JsonElement?>(JsonSerializer.SerializeToElement(f));
    static Task<LetraBusca.Achado> Buscar(string t, string a, int d, params Faixa[] f) => LetraBusca.Achar(t, a, d, Base(f));
    const string S = "[00:10.00] um\n[00:20.00] dois", P = "um\ndois";

    public static async Task Rodar()
    {
        var f = new Faixa("Canção Azul", "Os Testes", 196, S, P);
        foreach (var t in new[] { "Canção Azul", "Cancao azul", "Os Testes - Canção Azul (Clipe Oficial)", "Canção Azul - Remastered 2011", "Canção Azul (feat. Outro)", "Canção Azul | Official Video", "Canção Azul [Lyrics] (HD)" })
            Ok((await Buscar(t, "Os Testes", 197, f))?.Sincronizada == S, "não achou por " + t);
        foreach (var a in new[] { "Os Testes - Topic", "Os Testes, Outro", "Os Testes & Outro", "Os Testes • Disco • 2024" })
            Ok((await Buscar("Canção Azul", a, 196, f))?.Sincronizada == S, "não achou com o artista " + a);
        Ok((await Buscar("日の出 - sunrise", "kanekoayano", 174, new Faixa("日の出", "カネコアヤノ", 174, S, P)))?.Sincronizada == S, "outro alfabeto");
        Ok((await Buscar("日の出 - sunrise", "kanekoayano", 174, new Faixa("Sunrise", "Outra Banda", 230, S, P))) == null, "aceitou outra música");
        Ok(LetraBusca.Titulos("Video Games", "Lana")[0] == "Video Games" && LetraBusca.Titulos("Live Forever", "Oasis")[0] == "Live Forever", "título com palavra comum");

        Ok(await Buscar("Canção Verde", "Os Testes", 196, f) == null, "aceitou outro título");
        Ok(await Buscar("Canção Azul", "Banda Diferente", 240, f) == null, "aceitou outro artista");
        // mesma música em outra gravação: serve o texto, os tempos não
        var vivo = await Buscar("Canção Azul (Ao Vivo)", "Os Testes", 250, f); Ok(vivo is { Sincronizada: "", Texto: P }, "ao vivo com tempo errado");
        var rapida = await Buscar("Canção Azul (Sped Up)", "Os Testes", 160, f); Ok(rapida != null && rapida.Sincronizada == S && Math.Abs(rapida.Fator - 160 / 196.0) < .01, "acelerada");
        // entre várias, a da mesma duração
        var certa = await Buscar("Canção Azul", "Os Testes", 196, new Faixa("Canção Azul", "Os Testes", 250, "[00:01.00] errada", "errada"), f); Ok(certa.Sincronizada == S, "duração");

        Ok((await LetraBusca.Achar("Canção Azul", "Os Testes", 196, Base(), () => Task.FromResult("do site"))).Texto == "do site", "letra do site");
        Ok((await LetraBusca.Achar("Canção Azul", "Os Testes", 196, Base(f), () => Task.FromResult("do site"))).Sincronizada == S, "com tempo vem antes");
        bool falhou = false; try { await LetraBusca.Achar("X", "Y", 1, _ => throw new Exception("rede")); } catch { falhou = true; } Ok(falhou, "erro de rede virou não achei");
    }
}
