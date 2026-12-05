using System.Security.Cryptography;

namespace PassSecure2.Core.Security;

/// <summary>Guarda a chave dos arquivos criptografada com outra chave (AES-256-GCM).
/// Se a chave de abertura estiver errada, o GCM detecta e falha.</summary>
public static class KeyWrap
{
    public static byte[] Wrap(byte[] dataKey, byte[] kek)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var ct = new byte[dataKey.Length];
        var tag = new byte[16];
        using (var aes = new AesGcm(kek, 16)) aes.Encrypt(nonce, dataKey, ct, tag);
        return [.. nonce, .. ct, .. tag];
    }

    public static byte[] Unwrap(byte[] wrapped, byte[] kek)
    {
        var nonce = wrapped.AsSpan(0, 12);
        var ct = wrapped.AsSpan(12, wrapped.Length - 28);
        var tag = wrapped.AsSpan(wrapped.Length - 16);
        var key = new byte[ct.Length];
        using var aes = new AesGcm(kek, 16);
        aes.Decrypt(nonce, ct, tag, key); // lança AuthenticationTagMismatchException se errado
        return key;
    }
}
