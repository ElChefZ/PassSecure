using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;

namespace PassSecure2.Core.Pq;

/// <summary>Assinaturas pós-quânticas ML-DSA-65 (FIPS 204), via BouncyCastle.</summary>
public static class MlDsa65
{
    private static readonly MLDsaParameters P = MLDsaParameters.ml_dsa_65;

    public static (byte[] PublicKey, byte[] PrivateKey) GenerateKeyPair()
    {
        var gen = new MLDsaKeyPairGenerator();
        gen.Init(new MLDsaKeyGenerationParameters(new SecureRandom(), P));
        var kp = gen.GenerateKeyPair();
        return (((MLDsaPublicKeyParameters)kp.Public).GetEncoded(), ((MLDsaPrivateKeyParameters)kp.Private).GetEncoded());
    }

    public static byte[] Sign(byte[] privateKey, ReadOnlySpan<byte> message)
    {
        var signer = new MLDsaSigner(P, deterministic: false);
        signer.Init(true, new ParametersWithRandom(MLDsaPrivateKeyParameters.FromEncoding(P, privateKey), new SecureRandom()));
        var data = message.ToArray();
        signer.BlockUpdate(data, 0, data.Length);
        return signer.GenerateSignature();
    }

    public static bool Verify(byte[] publicKey, ReadOnlySpan<byte> message, byte[] signature)
    {
        try
        {
            var verifier = new MLDsaSigner(P, deterministic: false);
            verifier.Init(false, MLDsaPublicKeyParameters.FromEncoding(P, publicKey));
            var data = message.ToArray();
            verifier.BlockUpdate(data, 0, data.Length);
            return verifier.VerifySignature(signature);
        }
        catch (Exception) { return false; }
    }
}
