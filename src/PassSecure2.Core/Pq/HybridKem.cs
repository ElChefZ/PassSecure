using PassSecure2.Core.Localization;
using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Kems;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;

namespace PassSecure2.Core.Pq;

/// <summary>
/// Troca de chaves híbrida X25519 + ML-KEM-768 (FIPS 203). O segredo final combina os dois
/// via HKDF-SHA256: continua seguro se QUALQUER um dos dois algoritmos resistir.
/// Encapsulamento = chave pública efêmera X25519 (32 bytes) | cifrado ML-KEM (1088 bytes).
/// </summary>
public static class HybridKem
{
    private static readonly MLKemParameters P = MLKemParameters.ml_kem_768;
    private const int X25519Size = 32;
    private static readonly byte[] Label = Encoding.ASCII.GetBytes("PassSecure2/hybrid-kem/x25519+mlkem768/v1");

    public static (byte[] X25519Public, byte[] X25519Private, byte[] MlKemPublic, byte[] MlKemPrivate) GenerateKeyPair()
    {
        var xg = new X25519KeyPairGenerator();
        xg.Init(new X25519KeyGenerationParameters(new SecureRandom()));
        var x = xg.GenerateKeyPair();

        var kg = new MLKemKeyPairGenerator();
        kg.Init(new MLKemKeyGenerationParameters(new SecureRandom(), P));
        var k = kg.GenerateKeyPair();

        return (((X25519PublicKeyParameters)x.Public).GetEncoded(), ((X25519PrivateKeyParameters)x.Private).GetEncoded(),
                ((MLKemPublicKeyParameters)k.Public).GetEncoded(), ((MLKemPrivateKeyParameters)k.Private).GetEncoded());
    }

    public static (byte[] Encapsulation, byte[] SharedKey) Encapsulate(byte[] recipientX25519Public, byte[] recipientMlKemPublic)
    {
        var random = new SecureRandom();
        var xg = new X25519KeyPairGenerator();
        xg.Init(new X25519KeyGenerationParameters(random));
        var eph = xg.GenerateKeyPair();
        var ephPub = ((X25519PublicKeyParameters)eph.Public).GetEncoded();

        var xSecret = new byte[X25519Size];
        var agreement = new X25519Agreement();
        agreement.Init(eph.Private);
        agreement.CalculateAgreement(new X25519PublicKeyParameters(recipientX25519Public, 0), xSecret, 0);

        var enc = new MLKemEncapsulator(P);
        enc.Init(new ParametersWithRandom(MLKemPublicKeyParameters.FromEncoding(P, recipientMlKemPublic), random));
        var kemCt = new byte[enc.EncapsulationLength];
        var kemSecret = new byte[enc.SecretLength];
        enc.Encapsulate(kemCt, 0, kemCt.Length, kemSecret, 0, kemSecret.Length);

        var key = Combine(xSecret, kemSecret, ephPub, kemCt, recipientX25519Public, recipientMlKemPublic);
        return ([.. ephPub, .. kemCt], key);
    }

    public static byte[] Decapsulate(byte[] encapsulation, byte[] myX25519Private, byte[] myX25519Public,
        byte[] myMlKemPrivate, byte[] myMlKemPublic)
    {
        if (encapsulation.Length <= X25519Size) throw new CryptographicException(L.T("Encapsulamento inválido."));
        var ephPub = encapsulation[..X25519Size];
        var kemCt = encapsulation[X25519Size..];

        var xSecret = new byte[X25519Size];
        var agreement = new X25519Agreement();
        agreement.Init(new X25519PrivateKeyParameters(myX25519Private, 0));
        agreement.CalculateAgreement(new X25519PublicKeyParameters(ephPub, 0), xSecret, 0);

        var dec = new MLKemDecapsulator(P);
        dec.Init(MLKemPrivateKeyParameters.FromEncoding(P, myMlKemPrivate));
        var kemSecret = new byte[dec.SecretLength];
        dec.Decapsulate(kemCt, 0, kemCt.Length, kemSecret, 0, kemSecret.Length);

        return Combine(xSecret, kemSecret, ephPub, kemCt, myX25519Public, myMlKemPublic);
    }

    private static byte[] Combine(byte[] xSecret, byte[] kemSecret, byte[] ephPub, byte[] kemCt, byte[] rcptX, byte[] rcptKem)
    {
        try
        {
            byte[] ikm = [.. xSecret, .. kemSecret];
            byte[] info = [.. Label, .. ephPub, .. SHA256.HashData(kemCt), .. rcptX, .. SHA256.HashData(rcptKem)];
            var key = HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 32, salt: null, info: info);
            CryptographicOperations.ZeroMemory(ikm);
            return key;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(xSecret);
            CryptographicOperations.ZeroMemory(kemSecret);
        }
    }
}
