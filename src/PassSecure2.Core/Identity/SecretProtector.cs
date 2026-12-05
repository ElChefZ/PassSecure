using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace PassSecure2.Core.Identity;

/// <summary>Protege as chaves privadas guardadas em disco.</summary>
public interface ISecretProtector
{
    byte[] Protect(byte[] data);
    byte[] Unprotect(byte[] data);
}

/// <summary>Usa o DPAPI do Windows: só este usuário do Windows, neste PC, consegue abrir.
/// É invisível para o usuário (fica atrelado ao login do Windows).</summary>
[SupportedOSPlatform("windows")]
public sealed class DpapiSecretProtector : ISecretProtector
{
    private static readonly byte[] Entropy = "PassSecure2/identity/v1"u8.ToArray();
    public byte[] Protect(byte[] data) => ProtectedData.Protect(data, Entropy, DataProtectionScope.CurrentUser);
    public byte[] Unprotect(byte[] data) => ProtectedData.Unprotect(data, Entropy, DataProtectionScope.CurrentUser);
}
