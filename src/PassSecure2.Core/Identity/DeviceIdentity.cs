using PassSecure2.Core.Localization;
using System.Security.Cryptography;
using System.Text.Json;
using PassSecure2.Core.Pq;

namespace PassSecure2.Core.Identity;

/// <summary>
/// Identidade deste usuário neste aparelho: pares de chaves X25519 + ML-KEM-768 (receber pastas
/// compartilhadas) e ML-DSA-65 (assinar). Criada automaticamente no primeiro uso; as chaves
/// privadas nunca saem do aparelho (ver <see cref="IdentityStore"/>).
/// </summary>
public sealed class DeviceIdentity
{
    public string Name { get; init; } = "";
    public byte[] X25519Public { get; init; } = [];
    public byte[] X25519Private { get; init; } = [];
    public byte[] MlKemPublic { get; init; } = [];
    public byte[] MlKemPrivate { get; init; } = [];
    public byte[] MlDsaPublic { get; init; } = [];
    public byte[] MlDsaPrivate { get; init; } = [];
    public DateTime CreatedAtUtc { get; init; }

    public static DeviceIdentity Create(string name)
    {
        var kem = HybridKem.GenerateKeyPair();
        var dsa = MlDsa65.GenerateKeyPair();
        return new DeviceIdentity
        {
            Name = name,
            X25519Public = kem.X25519Public, X25519Private = kem.X25519Private,
            MlKemPublic = kem.MlKemPublic, MlKemPrivate = kem.MlKemPrivate,
            MlDsaPublic = dsa.PublicKey, MlDsaPrivate = dsa.PrivateKey,
            CreatedAtUtc = DateTime.UtcNow,
        };
    }

    public ContactCard ToContactCard()
    {
        var card = new ContactCard
        {
            Name = Name,
            X25519 = Convert.ToBase64String(X25519Public),
            MlKem768 = Convert.ToBase64String(MlKemPublic),
            MlDsa65 = Convert.ToBase64String(MlDsaPublic),
        };
        card.Signature = Convert.ToBase64String(Sign(card.SignedBytes()));
        return card;
    }

    public string Fingerprint => ToContactCard().Fingerprint;

    public byte[] Sign(ReadOnlySpan<byte> message) => MlDsa65.Sign(MlDsaPrivate, message);

    public byte[] Decapsulate(byte[] encapsulation) =>
        HybridKem.Decapsulate(encapsulation, X25519Private, X25519Public, MlKemPrivate, MlKemPublic);

    internal byte[] Serialize() => JsonSerializer.SerializeToUtf8Bytes(this);

    internal static DeviceIdentity Deserialize(byte[] data) =>
        JsonSerializer.Deserialize<DeviceIdentity>(data) ?? throw new InvalidDataException(L.T("Identidade inválida."));

    public void Wipe()
    {
        CryptographicOperations.ZeroMemory(X25519Private);
        CryptographicOperations.ZeroMemory(MlKemPrivate);
        CryptographicOperations.ZeroMemory(MlDsaPrivate);
    }
}
