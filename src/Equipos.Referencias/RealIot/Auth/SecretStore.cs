using System.Security.Cryptography;
using System.Text;

interface ISecretStore
{
    string? Read();
    void Write(string value);
    void Delete();
}

static class SecretStore
{
    public static ISecretStore Create(RealIotSettings settings)
    {
        var account = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(settings.Endpoint.AbsoluteUri + "|" + settings.RedirectUri.AbsoluteUri)));
        if (OperatingSystem.IsMacOS()) return new MacKeychainStore(account);
        if (OperatingSystem.IsWindows()) return new WindowsCredentialStore(account);
        if (OperatingSystem.IsLinux()) return new LinuxSecretStore(account);
        throw new PlatformNotSupportedException("La autenticación admite macOS, Linux y Windows.");
    }
}
