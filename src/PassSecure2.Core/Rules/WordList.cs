using PassSecure2.Core.Localization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace PassSecure2.Core.Rules;

/// <summary>
/// Lista de palavras da regra. Fica embutida no app CRIPTOGRAFADA (Resources/words.bin, AES-256-GCM)
/// e só é decifrada em memória. A chave é montada a partir de fragmentos espalhados no código.
/// Para trocar a lista: edite wordlist-source/words.txt e rode tools/encrypt_wordlist.py.
/// Trocar a lista não afeta pastas já protegidas.
/// </summary>
public static class WordList
{
    private static readonly Lazy<string[]> _words = new(Load);

    public static IReadOnlyList<string> Words => _words.Value;

    /// <summary>Quantas vezes a letra aparece somando todas as palavras da lista.</summary>
    public static int CountLetter(char letter)
    {
        letter = char.ToLowerInvariant(letter);
        return Words.Sum(w => w.Count(c => c == letter));
    }

    private static string[] Load()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PassSecure2.Core.words.bin")
            ?? throw new InvalidOperationException(L.T("Lista de palavras não encontrada."));
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        var blob = ms.ToArray();

        var key = Fragments.BuildKey();
        var plain = new byte[blob.Length - 28];
        try
        {
            using var aes = new AesGcm(key, 16);
            aes.Decrypt(blob.AsSpan(0, 12), blob.AsSpan(12, plain.Length), blob.AsSpan(blob.Length - 16),
                plain, Encoding.ASCII.GetBytes(Fragments.Context));
            return Encoding.UTF8.GetString(plain)
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct()
                .ToArray();
        }
        catch (CryptographicException)
        {
            throw new InvalidOperationException(L.T("Lista de palavras corrompida ou adulterada."));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plain);
        }
    }
}

internal static class Fragments
{
    internal const string Context = "PassSecure2/wordlist/v1";
    private static readonly byte[] A = { 0xc1, 0xe9, 0xa8, 0xfb, 0x3e, 0x48, 0x55, 0x66, 0xfb, 0x4f, 0xec, 0x8a, 0x37, 0x4d, 0x7b, 0xbc };

    internal static byte[] BuildKey()
    {
        var mixed = new byte[A.Length];
        var b = Second.Get();
        for (int i = 0; i < mixed.Length; i++) mixed[i] = (byte)(A[i] ^ b[i]);
        var input = Encoding.ASCII.GetBytes(Context).Concat(mixed).Concat(Third.Get()).ToArray();
        return SHA256.HashData(input);
    }

    private static class Second
    {
        internal static byte[] Get() => new byte[] { 0xd8, 0x5c, 0xfc, 0xda, 0xa4, 0xdf, 0x56, 0x3b, 0x58, 0x3f, 0xb0, 0xbf, 0x1e, 0x66, 0xc3, 0x7a };
    }

    private static class Third
    {
        internal static byte[] Get() => new byte[] { 0x73, 0xcb, 0x08, 0x92, 0xc4, 0x9e, 0xc4, 0xb9, 0xea, 0xac, 0xb3, 0x2f, 0xac, 0xd0, 0x9f, 0x5d };
    }
}
