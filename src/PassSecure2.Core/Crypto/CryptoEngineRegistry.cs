namespace PassSecure2.Core.Crypto;

/// <summary>Motores de criptografia disponíveis. O primeiro é usado em pastas novas.</summary>
public static class CryptoEngineRegistry
{
    private static readonly List<ICryptoEngine> Engines = new()
    {
        new AesGcmSubkeyEngine(),   // pastas novas: chave própria por arquivo
        new AesGcmCryptoEngine(),   // pastas criadas antes disso continuam abrindo
    };

    public static ICryptoEngine Default => Engines[0];
    public static IReadOnlyList<ICryptoEngine> All => Engines;

    public static ICryptoEngine Get(string id) =>
        Engines.FirstOrDefault(e => e.Id == id)
        ?? throw new InvalidOperationException($"Motor de criptografia '{id}' não está registrado.");
}
