using PassSecure2.Core.Localization;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace PassSecure2.Core.Identity;

/// <summary>
/// Linux: guarda uma chave aleatória de 256 bits no chaveiro do sistema (Secret Service, ex.: GNOME Keyring,
/// pela ferramenta <c>secret-tool</c> do libsecret) e usa essa chave para cifrar a identidade do aparelho
/// com AES-256-GCM. Equivale ao DPAPI do Windows: o arquivo sozinho não abre sem o chaveiro do usuário logado.
/// A chave passa pelo stdin/stdout do <c>secret-tool</c>, nunca pela linha de comando.
/// </summary>
[SupportedOSPlatform("linux")]
public sealed class SecretServiceProtector : ISecretProtector
{
    private static readonly string[] Attributes = ["application", "passsecure2", "kind", "device-identity-key"];
    private static readonly byte[] Aad = "PassSecure2/identity/linux/v1"u8.ToArray();
    private const int KeySize = 32, NonceSize = 12, TagSize = 16;

    public byte[] Protect(byte[] data)
    {
        var key = LoadOrCreateKey();
        try
        {
            var nonce = RandomNumberGenerator.GetBytes(NonceSize);
            var cipher = new byte[data.Length];
            var tag = new byte[TagSize];
            using (var aes = new AesGcm(key, TagSize)) aes.Encrypt(nonce, data, cipher, tag, Aad);
            return [.. nonce, .. cipher, .. tag];
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    public byte[] Unprotect(byte[] data)
    {
        if (data.Length < NonceSize + TagSize) throw new CryptographicException(L.T("Identidade do aparelho corrompida."));
        var key = LoadKey() ?? throw new CryptographicException(
            "A chave do aparelho não está no chaveiro do sistema. Sem ela não dá para abrir a identidade guardada.");
        try
        {
            var plain = new byte[data.Length - NonceSize - TagSize];
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(data.AsSpan(0, NonceSize), data.AsSpan(NonceSize, plain.Length), data.AsSpan(data.Length - TagSize), plain, Aad);
            return plain;
        }
        finally { CryptographicOperations.ZeroMemory(key); }
    }

    private static byte[] LoadOrCreateKey()
    {
        var existing = LoadKey();
        if (existing != null) return existing;

        var key = RandomNumberGenerator.GetBytes(KeySize);
        var encoded = Convert.ToBase64String(key);
        var (code, _, error) = Run(["store", "--label=PassSecure - chave deste aparelho", .. Attributes], encoded);
        if (code != 0)
        {
            CryptographicOperations.ZeroMemory(key);
            throw new PlatformNotSupportedException(L.T("Não foi possível guardar a chave no chaveiro do sistema (secret-tool):") + " " + error.Trim());
        }
        // Confere que ficou guardada mesmo, antes de usar.
        var check = LoadKey();
        if (check == null || !CryptographicOperations.FixedTimeEquals(check, key))
        {
            CryptographicOperations.ZeroMemory(key);
            throw new PlatformNotSupportedException(L.T("O chaveiro do sistema não devolveu a chave que acabou de guardar."));
        }
        CryptographicOperations.ZeroMemory(check);
        return key;
    }

    private static byte[]? LoadKey()
    {
        var (code, output, _) = Run(["lookup", .. Attributes], null);
        if (code != 0 || string.IsNullOrWhiteSpace(output)) return null;
        try
        {
            var key = Convert.FromBase64String(output.Trim());
            return key.Length == KeySize ? key : null;
        }
        catch (FormatException) { return null; }
    }

    private static (int Code, string Output, string Error) Run(string[] args, string? stdin)
    {
        var psi = new ProcessStartInfo("secret-tool")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        Process process;
        try { process = Process.Start(psi) ?? throw new InvalidOperationException(); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            throw new PlatformNotSupportedException(L.T("O secret-tool (pacote libsecret) não foi encontrado. Instale com: sudo pacman -S libsecret"));
        }
        using (process)
        {
            if (stdin != null) process.StandardInput.Write(stdin);
            process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            // O chaveiro pode pedir a senha de desbloqueio ao usuário: dá tempo de sobra.
            if (!process.WaitForExit(120_000))
            {
                try { process.Kill(true); } catch (Exception) { }
                return (-1, "", L.T("tempo esgotado esperando o chaveiro"));
            }
            return (process.ExitCode, output.Result, error.Result);
        }
    }
}
