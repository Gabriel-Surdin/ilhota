// 0.33: nome e foto da conta do Windows, para o pé do menu da tecla Windows. Fica só na tela: não é guardado nem enviado.
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;

namespace Ilhota.Sistema;

static class Conta
{
    [DllImport("secur32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern byte GetUserNameExW(int formato, StringBuilder nome, ref uint tam);
    public static async Task<object> Ler() => new { nome = await Nome(), foto = Foto() };
    static async Task<string> Nome()
    {
        try
        {
            foreach (var u in await Windows.System.User.FindAllAsync(Windows.System.UserType.LocalUser, Windows.System.UserAuthenticationStatus.LocallyAuthenticated))
                if (await u.GetPropertyAsync(Windows.System.KnownUserProperties.DisplayName) is string s && s.Trim() != "") return s.Trim();
        }
        catch { }
        try { uint n = 256; var sb = new StringBuilder((int)n); if (GetUserNameExW(3, sb, ref n) != 0 && sb.ToString().Trim() != "") return sb.ToString().Trim(); } catch { }
        return Environment.UserName;
    }
    static string Foto()
    {
        try
        {
            using var id = WindowsIdentity.GetCurrent(); using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\" + id.User?.Value);
            foreach (var t in new[] { "Image96", "Image192", "Image64", "Image48" })
                if (k?.GetValue(t) is string arq && File.Exists(arq) && new FileInfo(arq).Length < 400_000)
                    return "data:image/" + (arq.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "png" : "jpeg") + ";base64," + Convert.ToBase64String(File.ReadAllBytes(arq));
        }
        catch { }
        return "";
    }
}
