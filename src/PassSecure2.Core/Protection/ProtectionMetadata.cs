using PassSecure2.Core.Localization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using PassSecure2.Core.Identity;

namespace PassSecure2.Core.Protection;

/// <summary>Acesso de uma pessoa/aparelho com quem a pasta foi compartilhada.</summary>
public sealed class RecipientSlot
{
    public string ContactId { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Chaves públicas da pessoa (necessárias para reembrulhar a chave numa rotação).</summary>
    public ContactCard Contact { get; set; } = new();
    public string Encapsulation { get; set; } = ""; // Base64: X25519 efêmera | ML-KEM-768
    public string WrappedKey { get; set; } = "";    // Base64: chave da pasta embrulhada com o segredo híbrido
    public DateTime AddedAtUtc { get; set; }
}

/// <summary>
/// Arquivo de controle (oculto) na raiz da pasta protegida. Não contém senha, palavras,
/// chaves em claro, nem o número calculado.
/// v2 = versão anterior (só senha/palavras, sem assinatura); continua abrindo.
/// v3 = assinada com ML-DSA-65 + selo de integridade (HMAC com chave derivada da chave da pasta).
/// </summary>
public sealed class ProtectionMetadata
{
    public const string FileName = ".passsecure";
    public const string EncryptedExtension = ".pss";
    public const int CurrentVersion = 3;

    public int FormatVersion { get; set; } = CurrentVersion;
    public string EngineId { get; set; } = "";
    public int KdfMemoryKiB { get; set; }
    public int KdfIterations { get; set; }
    public int KdfParallelism { get; set; }
    public string PasswordSalt { get; set; } = "";
    public string PasswordWrappedKey { get; set; } = "";
    public string PhraseSalt { get; set; } = "";
    public string PhraseWrappedKey { get; set; } = "";
    public DateTime ProtectedAtUtc { get; set; }

    // v3
    public int KeyVersion { get; set; } = 1;
    /// <summary>Durante uma rotação: chave anterior embrulhada pela nova, para arquivos ainda não recriptografados.</summary>
    public string? PreviousWrappedKey { get; set; }
    public List<RecipientSlot> Recipients { get; set; } = [];
    public ContactCard? Signer { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public string IntegrityTag { get; set; } = "";
    public string Signature { get; set; } = "";

    /// <summary>true = os arquivos têm nome aleatório e o nome verdadeiro vai criptografado dentro deles.
    /// Fica fora do JSON quando não é usado, para as pastas protegidas antes continuarem com a assinatura válida.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? HideNames { get; set; }

    /// <summary>Chave pública da pasta (X25519 + ML-KEM-768): permite TRANCAR arquivos sem a senha.
    /// A parte privada fica embrulhada com a chave da pasta, então só a senha ou as palavras abrem.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SealX25519 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SealMlKem768 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SealPrivateWrapped { get; set; }

    /// <summary>Chaves de assinatura (ML-DSA, Base64) dos aparelhos em que o dono já usou a senha ou as
    /// palavras. Só arquivos trancados e assinados por um deles são aceitos como do dono ao abrir.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? TrustedSealers { get; set; }

    public static string PathFor(string folder) => Path.Combine(folder, FileName);
    public static bool Exists(string folder) => File.Exists(PathFor(folder));

    public static ProtectionMetadata Load(string folder)
    {
        ProtectionMetadata meta;
        try
        {
            meta = JsonSerializer.Deserialize<ProtectionMetadata>(File.ReadAllText(PathFor(folder)))
                ?? throw new InvalidDataException();
        }
        catch (JsonException) { throw new MetadataTamperedException(L.T("Metadados da pasta corrompidos.")); }

        // Só o formato atual é aceito. O formato 2 (sem assinatura nem selo) deixaria qualquer pessoa
        // trocar campos dos metadados sem ser notada, então foi desativado.
        if (meta.FormatVersion != CurrentVersion) throw new InvalidDataException(L.T("Versão de metadados não suportada."));
        meta.VerifySignature();
        return meta;
    }

    /// <summary>Assina, sela e grava. Sempre grava como v3.</summary>
    public void Save(string folder, byte[] folderKey, DeviceIdentity signer)
    {
        FormatVersion = CurrentVersion;
        Signer = signer.ToContactCard();
        UpdatedAtUtc = DateTime.UtcNow;
        IntegrityTag = "";
        Signature = "";
        var canonical = Canonical();
        IntegrityTag = Convert.ToBase64String(HMACSHA256.HashData(IntegrityKey(folderKey), canonical));
        Signature = Convert.ToBase64String(signer.Sign(canonical));

        var path = PathFor(folder);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        if (File.Exists(path)) File.SetAttributes(path, FileAttributes.Normal);
        File.Move(temp, path, overwrite: true);
        File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Hidden);
    }

    /// <summary>Confere o selo depois de abrir a chave da pasta (só quem tem a chave consegue gerar o selo).</summary>
    public void VerifyIntegrity(byte[] folderKey)
    {
        var expected = HMACSHA256.HashData(IntegrityKey(folderKey), Canonical());
        if (!CryptographicOperations.FixedTimeEquals(expected, SafeBase64(IntegrityTag)))
            throw new MetadataTamperedException(L.T("Os metadados da pasta foram alterados por alguém sem acesso."));
    }

    private void VerifySignature()
    {
        if (Signer == null || !Signer.VerifySelfSignature() ||
            !Pq.MlDsa65.Verify(Convert.FromBase64String(Signer.MlDsa65), Canonical(), SafeBase64(Signature)))
            throw new MetadataTamperedException(L.T("Assinatura dos metadados inválida: a pasta pode ter sido adulterada."));
    }

    private byte[] Canonical()
    {
        var (tag, sig) = (IntegrityTag, Signature);
        IntegrityTag = ""; Signature = "";
        try { return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this)); }
        finally { IntegrityTag = tag; Signature = sig; }
    }

    private static byte[] IntegrityKey(byte[] folderKey) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, folderKey, 32, info: "PassSecure2/metadata-integrity/v1"u8.ToArray());

    private static byte[] SafeBase64(string s)
    {
        try { return Convert.FromBase64String(s); } catch (FormatException) { return []; }
    }

    public static void Delete(string folder)
    {
        var path = PathFor(folder);
        if (!File.Exists(path)) return;
        File.SetAttributes(path, FileAttributes.Normal);
        File.Delete(path);
    }
}

public sealed class MetadataTamperedException(string message) : Exception(message);
