// 0.22.5: o mensageiro está com a conta aberta ou parado na tela de entrar? Só pelo endereço da página, sem ler nada dela.
namespace Ilhota.Sistema;

static class ContaDoSite
{
    // true = dentro da conta; false = tela de entrar; null = não dá para saber (nada muda).
    // O WhatsApp fica de fora: o QR code aparece no mesmo endereço das conversas.
    public static bool? Dentro(string site, string endereco)
    {
        if (!Uri.TryCreate(endereco, UriKind.Absolute, out var u) || u.Scheme != "https") return null;
        string h = u.Host.ToLowerInvariant(), p = u.AbsolutePath.ToLowerInvariant();
        bool Em(string pasta) => p == pasta || p.StartsWith(pasta + "/");
        switch (site)
        {
            case "teams":
                if (h is "login.microsoftonline.com" or "login.live.com" or "login.microsoft.com") return false;
                return h is "teams.cloud.microsoft" or "teams.microsoft.com" or "teams.live.com" ? true : null;
            case "discord":
                if (h != "discord.com") return null;
                return Em("/channels") ? true : Em("/login") || Em("/register") ? false : null;
            case "slack":
                if (h == "app.slack.com" && Em("/client")) return true;
                return h == "slack.com" || h.EndsWith(".slack.com") ? false : null;
            default: return null;
        }
    }
}
