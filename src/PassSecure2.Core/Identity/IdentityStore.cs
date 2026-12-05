using PassSecure2.Core.Localization;
using System.Security.Cryptography;

namespace PassSecure2.Core.Identity;

/// <summary>Guarda a identidade do aparelho em %LOCALAPPDATA%\PassSecure2\identity.bin, protegida pelo Windows.</summary>
public sealed class IdentityStore
{
    private const string FileName = "identity.bin";
    private readonly ISecretProtector _protector;

    public string Directory { get; }

    public IdentityStore(string directory, ISecretProtector protector)
    {
        Directory = directory;
        _protector = protector;
    }

    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PassSecure2");

    public static IdentityStore CreateDefault()
    {
        // Windows: DPAPI. Linux: chaveiro do sistema (Secret Service / GNOME Keyring).
        if (OperatingSystem.IsWindows()) return new IdentityStore(DefaultDirectory, new DpapiSecretProtector());
        if (OperatingSystem.IsLinux()) return new IdentityStore(DefaultDirectory, new SecretServiceProtector());
        throw new PlatformNotSupportedException(L.T("Sistema não suportado para guardar as chaves do aparelho."));
    }

    public DeviceIdentity LoadOrCreate()
    {
        var path = Path.Combine(Directory, FileName);
        if (File.Exists(path))
        {
            var plain = _protector.Unprotect(File.ReadAllBytes(path));
            try { return DeviceIdentity.Deserialize(plain); }
            finally { CryptographicOperations.ZeroMemory(plain); }
        }

        System.IO.Directory.CreateDirectory(Directory);
        // Nome neutro: o login do Windows e o nome do PC não devem ir para dentro das pastas protegidas.
        var identity = DeviceIdentity.Create($"Device {Convert.ToHexString(RandomNumberGenerator.GetBytes(3))}");
        var data = identity.Serialize();
        try { File.WriteAllBytes(path, _protector.Protect(data)); }
        finally { CryptographicOperations.ZeroMemory(data); }
        return identity;
    }
}
