using PassSecure2.Core.Localization;
using System.Buffers.Binary;
using System.Security.Cryptography;

namespace PassSecure2.Core.Crypto;

/// <summary>
/// AES-256-GCM em blocos de 1 MB (funciona com arquivos de qualquer tamanho).
/// Formato: "PSS1" | prefixo de nonce (8 bytes) | blocos [final(1) | tamanho(4) | cifrado | tag(16)].
/// O índice do bloco e a marca de "último bloco" entram como dado autenticado,
/// então reordenar, cortar ou alterar o arquivo é detectado.
/// </summary>
public sealed class AesGcmCryptoEngine : ICryptoEngine
{
    private static ReadOnlySpan<byte> Magic => "PSS1"u8;
    private const int ChunkSize = 1024 * 1024;
    private const int TagSize = 16;

    public string Id => "aes256gcm-chunked-v1";
    public string DisplayName => "AES-256-GCM";

    public void Encrypt(Stream input, Stream output, byte[] key)
    {
        var prefix = RandomNumberGenerator.GetBytes(8);
        output.Write(Magic);
        output.Write(prefix);

        using var aes = new AesGcm(key, TagSize);
        var current = new byte[ChunkSize];
        var next = new byte[ChunkSize];
        var cipher = new byte[ChunkSize];
        var tag = new byte[TagSize];
        Span<byte> len = stackalloc byte[4];
        int curLen = ReadFull(input, current);
        uint index = 0;
        while (true)
        {
            int nextLen = curLen == ChunkSize ? ReadFull(input, next) : 0;
            bool final = nextLen == 0;

            aes.Encrypt(Nonce(prefix, index), current.AsSpan(0, curLen), cipher.AsSpan(0, curLen), tag, Aad(index, final));
            output.WriteByte(final ? (byte)1 : (byte)0);
            BinaryPrimitives.WriteInt32BigEndian(len, curLen);
            output.Write(len);
            output.Write(cipher, 0, curLen);
            output.Write(tag);

            if (final) break;
            (current, next) = (next, current);
            curLen = nextLen;
            index++;
        }
        CryptographicOperations.ZeroMemory(current);
        CryptographicOperations.ZeroMemory(next);
    }

    public void Decrypt(Stream input, Stream output, byte[] key)
    {
        Span<byte> header = stackalloc byte[12];
        if (ReadFull(input, header) != 12 || !header[..4].SequenceEqual(Magic))
            throw new InvalidDataException(L.T("Arquivo não está no formato PassSecure2."));
        var prefix = header[4..].ToArray();

        using var aes = new AesGcm(key, TagSize);
        var cipher = new byte[ChunkSize];
        var plain = new byte[ChunkSize];
        var tag = new byte[TagSize];
        Span<byte> len = stackalloc byte[4];
        uint index = 0;
        while (true)
        {
            int flag = input.ReadByte();
            if (flag is not (0 or 1) || ReadFull(input, len) != 4)
                throw new InvalidDataException(L.T("Arquivo criptografado incompleto ou corrompido."));
            int n = BinaryPrimitives.ReadInt32BigEndian(len);
            if (n < 0 || n > ChunkSize || ReadFull(input, cipher.AsSpan(0, n)) != n || ReadFull(input, tag) != TagSize)
                throw new InvalidDataException(L.T("Arquivo criptografado incompleto ou corrompido."));

            bool final = flag == 1;
            aes.Decrypt(Nonce(prefix, index), cipher.AsSpan(0, n), tag, plain.AsSpan(0, n), Aad(index, final));
            output.Write(plain, 0, n);
            if (final) break;
            index++;
        }
        CryptographicOperations.ZeroMemory(plain);
        if (input.ReadByte() != -1) throw new InvalidDataException(L.T("Dados extras após o fim do arquivo."));
    }

    private static byte[] Nonce(byte[] prefix, uint index)
    {
        var nonce = new byte[12];
        prefix.CopyTo(nonce, 0);
        BinaryPrimitives.WriteUInt32BigEndian(nonce.AsSpan(8), index);
        return nonce;
    }

    private static byte[] Aad(uint index, bool final)
    {
        var aad = new byte[5];
        BinaryPrimitives.WriteUInt32BigEndian(aad, index);
        aad[4] = final ? (byte)1 : (byte)0;
        return aad;
    }

    private static int ReadFull(Stream s, Span<byte> buffer)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int r = s.Read(buffer[total..]);
            if (r == 0) break;
            total += r;
        }
        return total;
    }
}
