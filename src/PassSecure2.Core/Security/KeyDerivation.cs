using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

namespace PassSecure2.Core.Security;

/// <summary>Transforma senha ou palavras em chave de 256 bits com Argon2id (lento de propósito,
/// para dificultar força bruta).</summary>
public sealed record KdfParams(int MemoryKiB, int Iterations, int Parallelism)
{
    public static KdfParams Default => new(1024 * 1024, 4, 4); // 1 GB por tentativa de senha
}

public static class KeyDerivation
{
    public static byte[] Derive(string secret, byte[] salt, KdfParams p)
    {
        var secretBytes = Encoding.UTF8.GetBytes(secret);
        try
        {
            var argon = new Argon2id(secretBytes)
            {
                Salt = salt,
                MemorySize = p.MemoryKiB,
                Iterations = p.Iterations,
                DegreeOfParallelism = p.Parallelism,
            };
            return argon.GetBytes(32);
        }
        finally { CryptographicOperations.ZeroMemory(secretBytes); }
    }
}
