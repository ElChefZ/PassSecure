namespace PassSecure2.Core.Crypto;

/// <summary>Cifra o conteúdo de um arquivo com a chave dos arquivos (256 bits, aleatória).
/// A chave vem do serviço; o motor não sabe nada de senha nem de palavras.</summary>
public interface ICryptoEngine
{
    /// <summary>Identificador estável, gravado nos metadados. Não mude depois de usar.</summary>
    string Id { get; }
    string DisplayName { get; }
    void Encrypt(Stream input, Stream output, byte[] key);
    void Decrypt(Stream input, Stream output, byte[] key);
}
