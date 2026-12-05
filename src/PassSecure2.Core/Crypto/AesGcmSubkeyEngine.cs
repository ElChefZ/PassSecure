using PassSecure2.Core.Localization;
using System.Security.Cryptography;

namespace PassSecure2.Core.Crypto;

/// <summary>
/// AES-256-GCM com uma chave própria para cada arquivo (padrão das pastas novas).
/// Formato: "PSS2" | sal aleatório (16 bytes) | conteúdo no formato do <see cref="AesGcmCryptoEngine"/>,
/// cifrado com chave = HKDF-SHA256(chave recebida, sal). Como cada arquivo usa uma chave diferente,
/// a quantidade de arquivos e de regravações deixa de ser um limite para a segurança do AES-GCM.
/// </summary>
public sealed class AesGcmSubkeyEngine : ICryptoEngine
{
    private static readonly byte[] Magic = "PSS2"u8.ToArray();
    private static readonly byte[] Info = "PassSecure2/file-key/v2"u8.ToArray();
    private const int SaltSize = 16;
    private readonly AesGcmCryptoEngine _inner = new();

    public string Id => "aes256gcm-subkey-v2";
    public string DisplayName => "AES-256-GCM (chave por arquivo)";

    public void Encrypt(Stream input, Stream output, byte[] key)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var fileKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, key, 32, salt: salt, info: Info);
        try
        {
            output.Write(Magic);
            output.Write(salt);
            _inner.Encrypt(input, output, fileKey);
        }
        finally { CryptographicOperations.ZeroMemory(fileKey); }
    }

    public void Decrypt(Stream input, Stream output, byte[] key)
    {
        var header = new byte[Magic.Length + SaltSize];
        int total = 0;
        while (total < header.Length)
        {
            int read = input.Read(header, total, header.Length - total);
            if (read == 0) break;
            total += read;
        }
        if (total != header.Length || !header.AsSpan(0, Magic.Length).SequenceEqual(Magic))
            throw new InvalidDataException(L.T("Arquivo não está no formato PassSecure2."));

        var fileKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, key, 32, salt: header[Magic.Length..], info: Info);
        try { _inner.Decrypt(input, output, fileKey); }
        finally { CryptographicOperations.ZeroMemory(fileKey); }
    }
}
