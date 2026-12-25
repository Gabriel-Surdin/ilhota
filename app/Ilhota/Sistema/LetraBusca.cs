// 0.24: acha a letra mesmo com o título diferente ("Artista - Música (Clipe Oficial)", "Música - Remastered 2011",
// "日の出 - sunrise"…). Só decide o que procurar e qual resultado é a mesma música; quem fala com a internet é o Spotify.cs.
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Ilhota.Sistema;

static class LetraBusca
{
    // Sincronizada = os tempos servem para a gravação que está tocando. Fator = acelerada/lenta (multiplica os tempos).
    public sealed record Achado(string Sincronizada, string Texto, double Fator, string Nome);

    // Minúsculas, sem acento nem pontuação. Letras de qualquer alfabeto continuam.
    public static string Norm(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in (s ?? "").ToLowerInvariant().Replace("&", " and ").Normalize(NormalizationForm.FormKD))
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(c);
            if (cat == UnicodeCategory.NonSpacingMark && c < 0x0370) continue;
            if (c is '\'' or '’' or '`') continue;
            sb.Append(char.IsLetterOrDigit(c) || cat is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark ? c : ' ');
        }
        return Regex.Replace(sb.ToString().Normalize(NormalizationForm.FormC), @"\s+", " ").Trim();
    }

    const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    // palavras que dizem qual é a gravação, não qual é a música
    const string Extras = @"official|oficial|video|vídeo|audio|áudio|lyrics?|letra|legendad[oa]|visuali[sz]er|clipe?|mv|m/v|hd|hq|4k|remaster(?:ed|izad[oa])?|remix|mix|live|ao vivo|en vivo|acoustic|acústic[oa]|acustic[oa]|version|versão|versao|ver\.?|edit|session|sessions|demo|instrumental|karaoke|sped up|speed up|slowed|reverb|nightcore|deluxe|bonus track|explicit|clean|mono|stereo|tradução|traducao|sub(?:titulado|s)?|from|tema de|trilha";
    static readonly Regex extra = new(@"(?<![\p{L}\d])(?:" + Extras + @")(?![\p{L}\d])", I);
    static readonly Regex feat = new(@"\s*(?:[\(\[]\s*(?:feat|ft|featuring|part|participação)\b\.?[^\)\]]*[\)\]]|(?<![\p{L}\d])(?:feat|ft|featuring)\b\.?\s.*$)", I);
    static readonly Regex grupo = new(@"\s*[\(\[【「『（]([^\)\]】」』）]*)[\)\]】」』）]");
    static readonly Regex outraVelocidade = new(@"sped\s*up|speed\s*up|slowed|nightcore", I);
    static readonly Regex traco = new(@"\s+[-–—|~]\s+|\s*[–—|]\s*");

    static string SemExtras(string t)
    {
        t = feat.Replace(t, "");
        t = grupo.Replace(t, m => extra.IsMatch(m.Groups[1].Value) ? "" : m.Value);
        // "- Remastered 2011", "| Official Video" no fim
        var p = traco.Split(t);
        int n = p.Length; while (n > 1 && extra.IsMatch(p[n - 1])) n--;
        return n == p.Length ? t.Trim() : string.Join(" - ", p.Take(n)).Trim();
    }

    // Os nomes possíveis da música, do mais provável para o menos
    public static List<string> Titulos(string titulo, string artista)
    {
        var l = new List<string>();
        void Por(string x) { x = (x ?? "").Trim(' ', '-', '–', '—', '|', '"', '“', '”', '\''); if (Norm(x) != "" && !l.Any(y => Norm(y) == Norm(x))) l.Add(x); }
        string limpo = SemExtras(titulo ?? "");
        var partes = traco.Split(limpo).Where(x => Norm(x) != "").ToArray();
        // "Artista - Música": tira o artista da conta
        var semArtista = partes.Where(x => !MesmoArtista(x, artista)).ToArray();
        if (partes.Length > 1 && semArtista.Length > 0 && semArtista.Length < partes.Length) Por(string.Join(" - ", semArtista));
        Por(limpo);
        Por(grupo.Replace(limpo, ""));
        foreach (var x in semArtista) { Por(grupo.Replace(x, "")); }
        foreach (Match m in grupo.Matches(limpo)) if (m.Groups[1].Value.Length > 1) Por(m.Groups[1].Value); // nome em outro alfabeto entre parênteses
        if (l.Count == 0) Por(titulo);
        return l;
    }

    public static List<string> Artistas(string artista)
    {
        var l = new List<string>();
        void Por(string x) { x = Regex.Replace(x ?? "", @"\s*-\s*Topic$|\s*VEVO$|\s+Official$|\s+Oficial$", "", I).Trim(); if (Norm(x) != "" && !l.Any(y => Norm(y) == Norm(x))) l.Add(x); }
        string a = Regex.Split(artista ?? "", @"\s+•\s+")[0];
        Por(a);
        foreach (var x in Regex.Split(a, @"\s*[,;/、]\s*|\s+(?:&|e|y|and|x|feat\.?|ft\.?|with|com)\s+", I)) Por(x);
        return l;
    }

    static double Parecido(string a, string b)
    {
        a = Norm(a); b = Norm(b);
        if (a == "" || b == "") return 0;
        if (a == b || a.Replace(" ", "") == b.Replace(" ", "")) return 1;
        var x = a.Split(' ').ToHashSet(); var y = b.Split(' ').ToHashSet();
        int comum = x.Count(y.Contains);
        return 2.0 * comum / (x.Count + y.Count);
    }

    static bool MesmoArtista(string a, string b)
    {
        var la = Artistas(a); var lb = Artistas(b);
        return la.Any(x => lb.Any(y => Parecido(x, y) >= .75));
    }

    static string Campo(JsonElement x, string k) => x.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    // Nota de um resultado para a música que está tocando; 0 = não é ela.
    static double Nota(JsonElement x, List<string> titulos, string artista, int dur, out bool tempoServe)
    {
        tempoServe = false;
        string nome = Campo(x, "trackName"), art = Campo(x, "artistName");
        int d = x.TryGetProperty("duration", out var dd) && dd.ValueKind == JsonValueKind.Number ? (int)Math.Round(dd.GetDouble()) : 0;
        int dif = dur > 0 && d > 0 ? Math.Abs(d - dur) : -1;
        var deles = Titulos(nome, art);
        double t = titulos.Max(a => deles.Max(b => Parecido(a, b)));
        bool artistaBate = MesmoArtista(art, artista);
        if (t < .8) return 0;
        // artista escrito de outro jeito (outro alfabeto, nome do canal): só com o título igual e a mesma duração
        if (!artistaBate && !(t >= 1 && dif is >= 0 and <= 2)) return 0;
        tempoServe = dif is >= 0 and <= 4;
        return t * 10 + (artistaBate ? 5 : 0) + (dif < 0 ? 0 : dif <= 2 ? 6 : dif <= 4 ? 4 : dif <= 15 ? 1 : 0);
    }

    // buscar: recebe o caminho do LRCLIB e devolve o JSON (null = não tem). doSite: a letra do próprio player, se houver.
    public static async Task<Achado> Achar(string titulo, string artista, int dur, Func<string, Task<JsonElement?>> buscar, Func<Task<string>> doSite = null)
    {
        var titulos = Titulos(titulo, artista); var artistas = Artistas(artista);
        if (titulos.Count == 0) return null;
        string E(string s) => Uri.EscapeDataString(s);
        string a0 = artistas.FirstOrDefault() ?? "", a1 = artistas.Skip(1).FirstOrDefault() ?? a0;
        var pedidos = new List<string>();
        void Pedir(string p) { if (pedidos.Count < 6 && !pedidos.Contains(p)) pedidos.Add(p); }
        if (a0 != "")
        {
            Pedir("/api/search?track_name=" + E(titulos[0]) + "&artist_name=" + E(a0));
            Pedir("/api/search?q=" + E(a1 + " " + titulos[0]));
            foreach (var t in titulos.Skip(1)) Pedir("/api/search?q=" + E(a1 + " " + t));
        }
        Pedir("/api/search?track_name=" + E(titulos[0]));

        JsonElement melhor = default; double nota = 0;       // com tempo que serve
        JsonElement simples = default; double notaSimples = 0; // só o texto serve
        Exception falha = null; int respondeu = 0;
        foreach (var p in pedidos)
        {
            JsonElement? j;
            try { j = await buscar(p); respondeu++; } catch (Exception e) { falha = e; continue; }
            if (j == null || j.Value.ValueKind != JsonValueKind.Array) continue;
            foreach (var x in j.Value.EnumerateArray())
            {
                double n = Nota(x, titulos, artista, dur, out bool serve); if (n <= 0) continue;
                bool sinc = Campo(x, "syncedLyrics") != "";
                if (sinc && serve && n > nota) { nota = n; melhor = x; }
                if ((sinc || Campo(x, "plainLyrics") != "") && n > notaSimples) { notaSimples = n; simples = x; }
            }
            if (nota >= 19) break; // título, artista e duração batem
        }
        if (nota > 0) return new(Campo(melhor, "syncedLyrics"), Texto(melhor), 1, Campo(melhor, "artistName") + " - " + Campo(melhor, "trackName"));

        // Versão acelerada ou lenta da mesma música: os tempos esticam na mesma proporção
        if (notaSimples > 0 && outraVelocidade.IsMatch(titulo) && Campo(simples, "syncedLyrics") != "" && dur > 0)
        {
            double f = dur / Math.Max(1, simples.GetProperty("duration").GetDouble());
            if (f is > .6 and < 1.6) return new(Campo(simples, "syncedLyrics"), Texto(simples), f, "outra velocidade");
        }
        if (doSite != null) { string s = await doSite(); if (!string.IsNullOrWhiteSpace(s)) return new("", s.Replace("\r\n", "\n").Trim(), 1, "YouTube Music"); }
        if (notaSimples > 0) return new("", Texto(simples), 1, Campo(simples, "artistName") + " - " + Campo(simples, "trackName") + " (sem tempo)");
        if (respondeu < pedidos.Count && falha != null) throw falha; // nem tudo respondeu: "não achei" não é certeza
        return null;
    }

    static string Texto(JsonElement x)
    {
        string t = Campo(x, "plainLyrics");
        return t != "" ? t : Regex.Replace(Campo(x, "syncedLyrics"), @"^(?:\[[\d:.]+\]\s*)+", "", RegexOptions.Multiline);
    }
}
