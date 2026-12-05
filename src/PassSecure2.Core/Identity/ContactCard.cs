using PassSecure2.Core.Localization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PassSecure2.Core.Pq;

namespace PassSecure2.Core.Identity;

/// <summary>
/// "Cartão de contato": as chaves PÚBLICAS de uma pessoa/aparelho, autoassinado com ML-DSA-65.
/// É o arquivo (.pscontact) que a pessoa exporta e envia para receber pastas compartilhadas.
/// Não contém nada secreto.
/// </summary>
public sealed class ContactCard
{
    public const string FileExtension = ".pscontact";

    public int Version { get; set; } = 1;
    public string Name { get; set; } = "";
    public string X25519 { get; set; } = "";   // Base64
    public string MlKem768 { get; set; } = ""; // Base64
    public string MlDsa65 { get; set; } = "";  // Base64
    public string Signature { get; set; } = ""; // Base64, ML-DSA-65 sobre os campos acima

    /// <summary>Impressão digital curta para conferir por telefone/pessoalmente (ex.: 3FA2-91C0-...).</summary>
    public string Fingerprint
    {
        get
        {
            var hash = SHA256.HashData([.. Convert.FromBase64String(X25519), .. Convert.FromBase64String(MlKem768), .. Convert.FromBase64String(MlDsa65)]);
            var hex = Convert.ToHexString(hash, 0, 10);
            return string.Join('-', Enumerable.Range(0, 5).Select(i => hex.Substring(i * 4, 4)));
        }
    }

    public string Id => Fingerprint;

    internal byte[] SignedBytes() =>
        Encoding.UTF8.GetBytes($"PassSecure2/contact/v{Version}\n{Name}\n{X25519}\n{MlKem768}\n{MlDsa65}");

    public bool VerifySelfSignature() =>
        !string.IsNullOrEmpty(Signature) &&
        Pq.MlDsa65.Verify(Convert.FromBase64String(MlDsa65), SignedBytes(), Convert.FromBase64String(Signature));

    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });

    public static ContactCard FromJson(string json)
    {
        ContactCard card;
        try { card = JsonSerializer.Deserialize<ContactCard>(json) ?? throw new InvalidDataException(); }
        catch (Exception) { throw new InvalidDataException(L.T("Arquivo de contato inválido.")); }
        if (card.Version != 1 || !card.VerifySelfSignature())
            throw new InvalidDataException(L.T("Arquivo de contato inválido ou adulterado."));
        return card;
    }

    public void Save(string path) => File.WriteAllText(path, ToJson());
    public static ContactCard Load(string path) => FromJson(File.ReadAllText(path));

    public ContactCard Clone() => (ContactCard)MemberwiseClone();
}
