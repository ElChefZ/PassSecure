using PassSecure2.Core.Localization;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO.Pipelines;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using PassSecure2.Core.Audit;
using PassSecure2.Core.Crypto;
using PassSecure2.Core.Identity;
using PassSecure2.Core.Pq;
using PassSecure2.Core.Rules;
using PassSecure2.Core.Security;

namespace PassSecure2.Core.Protection;

public readonly record struct ProtectionProgress(int Done, int Total, string CurrentFile);

/// <summary>Resultado de trancar sem senha: quantos arquivos foram protegidos e quantos ficaram
/// para depois (em uso por outro programa ou ainda sendo copiados).</summary>
public readonly record struct SealResult(int Sealed, int Pending);

/// <summary>Resultado de abrir a pasta. <paramref name="Unverified"/> = arquivos que NÃO foram trancados por
/// um aparelho de confiança (alguém pode tê-los plantado); eles vão para a subpasta "_UNVERIFIED".</summary>
public readonly record struct UnlockResult(int Files, int Unverified);

public enum UnlockMethod { Password, Phrase, Identity }

/// <summary>Como abrir a pasta: senha, palavras de recuperação, ou a identidade deste aparelho
/// (quando a pasta foi compartilhada com ele). Para <see cref="UnlockMethod.Identity"/>, Secret é ignorado.</summary>
public sealed record UnlockRequest(UnlockMethod Method, string? Secret = null)
{
    public static UnlockRequest WithPassword(string password) => new(UnlockMethod.Password, password);
    public static UnlockRequest WithPhrase(string phrase) => new(UnlockMethod.Phrase, phrase);
    public static UnlockRequest WithIdentity() => new(UnlockMethod.Identity);
}

public sealed record RecipientInfo(string Name, string Fingerprint, DateTime AddedAtUtc);

public sealed record FolderInfo(
    bool IsLegacy, int KeyVersion, string? SignerName, string? SignerFingerprint,
    DateTime ProtectedAtUtc, DateTime UpdatedAtUtc, IReadOnlyList<RecipientInfo> Recipients,
    bool CanOpenWithIdentity, bool RotationPending, bool NamesHidden, bool CanAutoProtect, bool SignedByThisDevice);

/// <summary>
/// Camadas (de cima para baixo):
///  • Aplicação: autenticação (senha, palavras ou identidade), autorização (lista de acessos),
///    limite de tentativas erradas.
///  • Assinaturas ML-DSA-65 nos metadados + selo de integridade.
///  • Troca de chaves híbrida X25519 + ML-KEM-768 para compartilhar; arquivos em AES-256-GCM.
///  • Gestão de chaves: chaves do aparelho protegidas pelo Windows, troca de senha sem
///    recriptografar, rotação, revogação e log de auditoria assinado.
/// </summary>
public sealed class FolderProtectionService
{
    private const string TempSuffix = ".tmp";
    private const int FreeAttempts = 3;
    private const int MaxDelaySeconds = 300;
    private static readonly byte[] SealMagic = "PSK2"u8.ToArray();
    private static readonly byte[] SealMagicUnsigned = "PSK1"u8.ToArray(); // formato anterior, sem assinatura
    private static readonly byte[] SealInfo = "PassSecure2/sealed-file/v1"u8.ToArray();
    private static readonly byte[] SealSignInfo = "PassSecure2/sealed-file-signature/v1"u8.ToArray();

    /// <summary>Arquivos de origem não confirmada são restaurados aqui, separados dos demais.</summary>
    public const string QuarantineFolder = "_UNVERIFIED";

    // Limites aceitos para os parâmetros do Argon2 lidos dos metadados (que alguém pode ter alterado).
    private const int MinKdfMemoryKiB = 8 * 1024, MaxKdfMemoryKiB = 2 * 1024 * 1024;
    private const int MaxKdfIterations = 16, MaxKdfParallelism = 16;

    private readonly DeviceIdentity _identity;
    private readonly AuditLog? _audit;
    private readonly KdfParams _kdf;
    private readonly ConcurrentDictionary<string, (int Failures, DateTime BlockedUntil)> _attempts = new(StringComparer.OrdinalIgnoreCase);

    public FolderProtectionService(DeviceIdentity identity, AuditLog? audit = null, KdfParams? kdf = null)
    {
        _identity = identity;
        _audit = audit;
        _kdf = kdf ?? KdfParams.Default;
    }

    public DeviceIdentity Identity => _identity;

    /// <summary>Chave pública de assinatura deste aparelho, como fica gravada nos metadados.</summary>
    private string MyKey => Convert.ToBase64String(_identity.MlDsaPublic);

    /// <summary>Grava os metadados depois de uma ação autenticada pelo dono (senha ou palavras) e registra
    /// este aparelho como confiável para trancar arquivos da pasta.</summary>
    private void SaveOwned(ProtectionMetadata meta, string folder, byte[] folderKey)
    {
        meta.TrustedSealers ??= [];
        if (!meta.TrustedSealers.Contains(MyKey)) meta.TrustedSealers.Add(MyKey);
        meta.Save(folder, folderKey, _identity);
    }

    public bool IsProtected(string folder) => ProtectionMetadata.Exists(folder);

    public FolderInfo GetInfo(string folder)
    {
        var m = ProtectionMetadata.Load(folder);
        var myId = _identity.Fingerprint;
        return new FolderInfo(
            m.FormatVersion < 3, m.KeyVersion, m.Signer?.Name, m.Signer?.Fingerprint,
            m.ProtectedAtUtc, m.UpdatedAtUtc,
            m.Recipients.Select(r => new RecipientInfo(r.Name, r.ContactId, r.AddedAtUtc)).ToList(),
            m.Recipients.Any(r => r.ContactId == myId),
            m.PreviousWrappedKey != null,
            m.HideNames == true,
            CanSeal(m),
            m.Signer != null && m.Signer.MlDsa65 == MyKey);
    }

    /// <summary>Arquivos que estão na pasta protegida mas ainda NÃO foram criptografados
    /// (colocados depois de proteger).</summary>
    public int CountUnprotectedFiles(string folder) =>
        Directory.Exists(folder) && IsProtected(folder) ? PlainFiles(folder).Count : 0;

    /// <summary>Caminhos dos arquivos ainda abertos dentro da pasta protegida.</summary>
    public IReadOnlyList<string> UnprotectedFiles(string folder) =>
        Directory.Exists(folder) && IsProtected(folder) ? PlainFiles(folder) : new List<string>();

    // ───────────────────────── Proteger / desproteger ─────────────────────────

    /// <param name="hideNames">true (padrão): cada arquivo vira um nome aleatório na raiz da pasta e o
    /// nome verdadeiro (com a subpasta) vai criptografado dentro dele. false: formato antigo "arquivo.ext.pss".</param>
    /// <returns>As palavras de recuperação. Mostre ao usuário UMA vez; não são guardadas.</returns>
    public string[] Protect(string folder, string password,
        IProgress<ProtectionProgress>? progress = null, CancellationToken ct = default, bool hideNames = true)
    {
        EnsureFolder(folder);
        if (IsProtected(folder)) throw new InvalidOperationException(L.T("Esta pasta já está protegida."));
        ValidatePassword(password);

        var engine = CryptoEngineRegistry.Default;
        var folderKey = RandomNumberGenerator.GetBytes(32);
        try
        {
            var meta = new ProtectionMetadata
            {
                EngineId = engine.Id,
                KdfMemoryKiB = _kdf.MemoryKiB, KdfIterations = _kdf.Iterations, KdfParallelism = _kdf.Parallelism,
                ProtectedAtUtc = DateTime.UtcNow,
                HideNames = hideNames ? true : null,
            };
            var words = SetPasswordAndPhrase(meta, folderKey, password);
            SetSealKeys(meta, folderKey);

            var files = PlainFiles(folder);

            // O Windows não deve indexar o conteúdo desta pasta na busca (os arquivos novos herdam a marca).
            try { File.SetAttributes(folder, File.GetAttributes(folder) | FileAttributes.NotContentIndexed); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

            // Metadados antes dos arquivos: se algo parar no meio, ainda dá para desproteger.
            SaveOwned(meta, folder, folderKey);

            for (int i = 0; i < files.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report(new(i, files.Count, files[i]));
                EncryptFile(folder, files[i], (inS, outS) => engine.Encrypt(inS, outS, folderKey), hideNames);
            }
            progress?.Report(new(files.Count, files.Count, ""));
            _audit?.Append(AuditEvent.Protect, folder, $"{files.Count} arquivo(s)");
            return words;
        }
        finally { CryptographicOperations.ZeroMemory(folderKey); }
    }

    /// <summary>Criptografa os arquivos colocados na pasta DEPOIS de proteger. A senha e as palavras
    /// de recuperação continuam as mesmas.</summary>
    /// <returns>Quantos arquivos foram protegidos.</returns>
    public int ProtectNewFiles(string folder, UnlockRequest request,
        IProgress<ProtectionProgress>? progress = null, CancellationToken ct = default)
    {
        var (meta, folderKey) = Open(folder, request);
        try
        {
            var engine = CryptoEngineRegistry.Get(meta.EngineId);
            bool hideNames = meta.HideNames == true;
            var files = PlainFiles(folder);
            for (int i = 0; i < files.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report(new(i, files.Count, files[i]));
                EncryptFile(folder, files[i], (inS, outS) => engine.Encrypt(inS, outS, folderKey), hideNames);
            }
            progress?.Report(new(files.Count, files.Count, ""));
            if (files.Count > 0)
                _audit?.Append(AuditEvent.AddFiles, folder, $"{files.Count} arquivo(s) novo(s), via {Describe(request.Method)}");
            return files.Count;
        }
        finally { CryptographicOperations.ZeroMemory(folderKey); }
    }

    /// <summary>Remove a proteção de vez: descriptografa tudo e apaga os metadados.</summary>
    public void Unprotect(string folder, UnlockRequest request,
        IProgress<ProtectionProgress>? progress = null, CancellationToken ct = default)
    {
        var (meta, folderKey) = Open(folder, request);
        try
        {
            var (count, unverified) = DecryptAll(folder, meta, folderKey, progress, ct);
            ProtectionMetadata.Delete(folder);
            _audit?.Append(AuditEvent.Unprotect, folder, $"{count} arquivo(s), via {Describe(request.Method)}{UnverifiedNote(unverified)}");
        }
        finally { CryptographicOperations.ZeroMemory(folderKey); }
    }

    // ───────────────────────── Abrir / trancar ─────────────────────────

    /// <summary>Abre a pasta para uso: descriptografa tudo, mas a pasta CONTINUA protegida
    /// (os metadados ficam). Depois, <see cref="Seal"/> tranca de novo sem precisar da senha.</summary>
    public UnlockResult Unlock(string folder, UnlockRequest request,
        IProgress<ProtectionProgress>? progress = null, CancellationToken ct = default)
    {
        var (meta, folderKey) = Open(folder, request);
        try
        {
            // Pasta de uma versão anterior, ou vinda de outro aparelho: prepara para trancar sem senha aqui.
            // Só chega aqui com os metadados já conferidos pelo selo (que exige a chave da pasta).
            bool trustUnsigned = meta.TrustedSealers == null; // pasta de antes de existir assinatura por arquivo
            if (request.Method != UnlockMethod.Identity &&
                (!CanSeal(meta) || meta.TrustedSealers == null || !meta.TrustedSealers.Contains(MyKey)))
            {
                if (meta.SealPrivateWrapped == null) SetSealKeys(meta, folderKey);
                SaveOwned(meta, folder, folderKey);
            }
            var (count, unverified) = DecryptAll(folder, meta, folderKey, progress, ct, trustUnsigned);
            _audit?.Append(AuditEvent.Unlock, folder, $"{count} arquivo(s), via {Describe(request.Method)}{UnverifiedNote(unverified)}");
            return new UnlockResult(count, unverified);
        }
        finally { CryptographicOperations.ZeroMemory(folderKey); }
    }

    private static string UnverifiedNote(int unverified) =>
        unverified > 0 ? $"; {unverified} de origem não confirmada" : "";

    /// <summary>Dá para trancar / proteger arquivos novos sem senha neste aparelho?</summary>
    public bool CanSeal(string folder)
    {
        try { return Directory.Exists(folder) && IsProtected(folder) && CanSeal(ProtectionMetadata.Load(folder)); }
        catch (Exception ex) when (ex is MetadataTamperedException or InvalidDataException or IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Só vale a chave pública gravada e assinada POR ESTE aparelho: assim ninguém com acesso
    /// ao disco consegue trocá-la por outra para ler os arquivos que forem trancados depois.</summary>
    private bool CanSeal(ProtectionMetadata meta) =>
        meta.FormatVersion >= 3 && meta.SealX25519 != null && meta.SealMlKem768 != null && meta.SealPrivateWrapped != null &&
        meta.Signer != null && meta.Signer.MlDsa65 == Convert.ToBase64String(_identity.MlDsaPublic);

    /// <summary>
    /// Tranca: criptografa todos os arquivos abertos da pasta SEM pedir senha, usando a chave pública
    /// da pasta (X25519 + ML-KEM-768). Só a senha ou as palavras abrem depois. Nenhuma chave secreta
    /// fica na memória enquanto a pasta está aberta ou trancada.
    /// </summary>
    /// <param name="minAge">Ignora (deixa para depois) arquivos modificados há menos tempo que isso,
    /// para não pegar um arquivo que ainda está sendo copiado.</param>
    public SealResult Seal(string folder, IProgress<ProtectionProgress>? progress = null,
        CancellationToken ct = default, TimeSpan? minAge = null)
    {
        EnsureFolder(folder);
        if (!IsProtected(folder)) throw new InvalidOperationException(L.T("Esta pasta não está protegida."));

        ProtectionMetadata meta;
        try { meta = ProtectionMetadata.Load(folder); }
        catch (MetadataTamperedException ex)
        {
            _audit?.Append(AuditEvent.MetadataTampered, folder, ex.Message);
            throw;
        }
        if (!CanSeal(meta))
            throw new InvalidOperationException(L.T("Abra esta pasta uma vez com a senha neste aparelho para ativar a proteção automática."));

        var engine = CryptoEngineRegistry.Get(meta.EngineId);
        var encrypt = SealedEncryptor(engine, Convert.FromBase64String(meta.SealX25519!), Convert.FromBase64String(meta.SealMlKem768!));
        bool hideNames = meta.HideNames == true;
        CleanStaleTemps(folder);
        var files = PlainFiles(folder);
        int done = 0, pending = 0;
        for (int i = 0; i < files.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            progress?.Report(new(i, files.Count, files[i]));
            try
            {
                if (minAge != null && DateTime.UtcNow - File.GetLastWriteTimeUtc(files[i]) < minAge) { pending++; continue; }
                EncryptFile(folder, files[i], encrypt, hideNames);
                done++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { pending++; }
        }
        progress?.Report(new(files.Count, files.Count, ""));
        if (done > 0) _audit?.Append(AuditEvent.Seal, folder, $"{done} arquivo(s)");
        return new SealResult(done, pending);
    }

    // ───────────────────────── Gestão de chaves ─────────────────────────

    /// <summary>Troca a senha sem recriptografar os arquivos. Gera novas palavras de recuperação
    /// (as antigas deixam de funcionar).</summary>
    public string[] ChangePassword(string folder, UnlockRequest request, string newPassword)
    {
        ValidatePassword(newPassword);
        var (meta, folderKey) = OpenAsOwner(folder, request);
        try
        {
            var words = SetPasswordAndPhrase(meta, folderKey, newPassword);
            SaveOwned(meta, folder, folderKey);
            _audit?.Append(AuditEvent.ChangePassword, folder, $"via {Describe(request.Method)}");
            return words;
        }
        finally { CryptographicOperations.ZeroMemory(folderKey); }
    }

    /// <summary>Dá acesso à pasta para o dono do cartão de contato (troca híbrida X25519 + ML-KEM-768).</summary>
    public void Share(string folder, UnlockRequest request, ContactCard contact)
    {
        if (!contact.VerifySelfSignature()) throw new InvalidDataException(L.T("Arquivo de contato inválido ou adulterado."));
        var (meta, folderKey) = OpenAsOwner(folder, request);
        try
        {
            if (meta.Recipients.Any(r => r.ContactId == contact.Fingerprint))
                throw new InvalidOperationException(L.F("{0} já tem acesso a esta pasta.", contact.Name));
            meta.Recipients.Add(CreateSlot(contact, folderKey));
            SaveOwned(meta, folder, folderKey);
            _audit?.Append(AuditEvent.Share, folder, $"{contact.Name} [{contact.Fingerprint}]");
        }
        finally { CryptographicOperations.ZeroMemory(folderKey); }
    }

    /// <summary>Remove o acesso de alguém e troca a chave da pasta (recriptografa os arquivos),
    /// para que a pessoa não consiga usar uma chave que já tinha visto.</summary>
    /// <param name="password">Senha a manter (ou nova). Se omitida, usa a senha do pedido.</param>
    /// <returns>Novas palavras de recuperação.</returns>
    public string[] Revoke(string folder, UnlockRequest request, string contactId, string? password = null,
        IProgress<ProtectionProgress>? progress = null, CancellationToken ct = default)
    {
        var pw = ResolvePassword(request, password);
        var (meta, folderKey) = OpenAsOwner(folder, request);
        var slot = meta.Recipients.FirstOrDefault(r => r.ContactId == contactId);
        if (slot == null)
        {
            CryptographicOperations.ZeroMemory(folderKey);
            throw new InvalidOperationException(L.T("Esta pessoa não tem acesso à pasta."));
        }
        meta.Recipients.Remove(slot);
        var words = RotateCore(folder, meta, folderKey, pw, progress, ct);
        _audit?.Append(AuditEvent.Revoke, folder, $"{slot.Name} [{slot.ContactId}]");
        return words;
    }

    /// <summary>Gera uma chave nova para a pasta e recriptografa todos os arquivos.</summary>
    /// <returns>Novas palavras de recuperação.</returns>
    public string[] RotateKey(string folder, UnlockRequest request, string? password = null,
        IProgress<ProtectionProgress>? progress = null, CancellationToken ct = default)
    {
        var pw = ResolvePassword(request, password);
        var (meta, folderKey) = OpenAsOwner(folder, request);
        var words = RotateCore(folder, meta, folderKey, pw, progress, ct);
        _audit?.Append(AuditEvent.RotateKey, folder, $"chave v{meta.KeyVersion}");
        return words;
    }

    private string[] RotateCore(string folder, ProtectionMetadata meta, byte[] oldKey, string password,
        IProgress<ProtectionProgress>? progress, CancellationToken ct)
    {
        var engine = CryptoEngineRegistry.Get(meta.EngineId);
        byte[]? olderKey = meta.PreviousWrappedKey != null ? KeyWrap.Unwrap(Convert.FromBase64String(meta.PreviousWrappedKey), oldKey) : null;
        var newKey = RandomNumberGenerator.GetBytes(32);
        var seal = LoadSeal(meta, oldKey);
        try
        {
            // Termina uma rotação anterior que tenha sido interrompida.
            if (olderKey != null)
            {
                foreach (var f in EncryptedFiles(folder)) TryReEncrypt(engine, f, olderKey, oldKey);
                meta.PreviousWrappedKey = null;
                SaveOwned(meta, folder, oldKey);
            }

            // Arquivos trancados sem senha (chave pública) passam para a chave da pasta antes da troca,
            // porque o par de chaves da pasta também vai ser trocado.
            if (seal != null)
            {
                var sealedFiles = EncryptedFiles(folder).Where(IsSealedFile).ToList();
                bool trustUnsigned = meta.TrustedSealers == null;
                // Passar para a chave da pasta tornaria o arquivo "confiável": só vale para os já confirmados.
                if (sealedFiles.Any(f => !IsTrustedSealedFile(f, meta.TrustedSealers, trustUnsigned)))
                    throw new InvalidOperationException(
                        L.F("Há arquivos trancados de origem não confirmada. Abra a pasta, confira o que aparecer em \"{0}\" e tranque de novo antes de trocar a chave.", QuarantineFolder));
                foreach (var f in sealedFiles)
                    PipeReEncrypt(f, (inS, outS) => DecryptAny(engine, inS, outS, oldKey, seal, meta.TrustedSealers, trustUnsigned),
                        (inS, outS) => engine.Encrypt(inS, outS, oldKey));
            }

            var words = SetPasswordAndPhrase(meta, newKey, password);
            SetSealKeys(meta, newKey);
            meta.Recipients = meta.Recipients.Select(r => CreateSlot(r.Contact, newKey, r.AddedAtUtc)).ToList();
            meta.PreviousWrappedKey = Convert.ToBase64String(KeyWrap.Wrap(oldKey, newKey));
            meta.KeyVersion++;
            SaveOwned(meta, folder, newKey);

            var files = EncryptedFiles(folder);
            for (int i = 0; i < files.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report(new(i, files.Count, files[i]));
                TryReEncrypt(engine, files[i], oldKey, newKey);
            }
            progress?.Report(new(files.Count, files.Count, ""));

            meta.PreviousWrappedKey = null;
            SaveOwned(meta, folder, newKey);
            return words;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(oldKey);
            CryptographicOperations.ZeroMemory(newKey);
            if (olderKey != null) CryptographicOperations.ZeroMemory(olderKey);
            seal?.Wipe();
        }
    }

    /// <summary>Recriptografa um arquivo de uma chave para outra sem gravar o conteúdo aberto no disco.
    /// Se o arquivo já estiver na chave nova (rotação retomada), não faz nada. Arquivos trancados com a
    /// chave pública não dependem da chave da pasta e são pulados.</summary>
    private static void TryReEncrypt(ICryptoEngine engine, string file, byte[] fromKey, byte[] toKey)
    {
        if (IsSealedFile(file)) return;
        try
        {
            PipeReEncrypt(file, (inS, outS) => engine.Decrypt(inS, outS, fromKey), (inS, outS) => engine.Encrypt(inS, outS, toKey));
        }
        catch (CryptographicException)
        {
            // Já está com a chave nova? Então está tudo certo; senão, propaga.
            using var probe = File.OpenRead(file);
            engine.Decrypt(probe, Stream.Null, toKey);
        }
    }

    /// <summary>Descriptografa e criptografa de novo em sequência, pela memória (nada aberto vai para o disco).</summary>
    private static void PipeReEncrypt(string file, Action<Stream, Stream> decrypt, Action<Stream, Stream> encrypt)
    {
        Transform(file, file, (inS, outS) =>
        {
            var pipe = new Pipe();
            var decryptTask = Task.Run(() =>
            {
                using var w = pipe.Writer.AsStream();
                decrypt(inS, w);
            });
            Exception? encryptError = null;
            try
            {
                using var r = pipe.Reader.AsStream();
                encrypt(r, outS);
            }
            catch (Exception ex) { encryptError = ex; pipe.Reader.Complete(ex); }
            try { decryptTask.GetAwaiter().GetResult(); }
            catch when (encryptError != null) { }
            if (encryptError != null) throw encryptError;
        });
    }

    // ───────────────────────── Chave pública da pasta (trancar sem senha) ─────────────────────────

    private sealed record SealKeys(byte[] X25519Private, byte[] X25519Public, byte[] MlKemPrivate, byte[] MlKemPublic)
    {
        public void Wipe()
        {
            CryptographicOperations.ZeroMemory(X25519Private);
            CryptographicOperations.ZeroMemory(MlKemPrivate);
        }
    }

    /// <summary>Gera um par de chaves novo para a pasta. A parte privada fica embrulhada com a chave da pasta.</summary>
    private static void SetSealKeys(ProtectionMetadata meta, byte[] folderKey)
    {
        var kp = HybridKem.GenerateKeyPair();
        byte[] privateKeys = [.. kp.X25519Private, .. kp.MlKemPrivate];
        try
        {
            meta.SealX25519 = Convert.ToBase64String(kp.X25519Public);
            meta.SealMlKem768 = Convert.ToBase64String(kp.MlKemPublic);
            meta.SealPrivateWrapped = Convert.ToBase64String(KeyWrap.Wrap(privateKeys, folderKey));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(privateKeys);
            CryptographicOperations.ZeroMemory(kp.X25519Private);
            CryptographicOperations.ZeroMemory(kp.MlKemPrivate);
        }
    }

    private static SealKeys? LoadSeal(ProtectionMetadata meta, byte[] folderKey)
    {
        if (meta.SealX25519 == null || meta.SealMlKem768 == null || meta.SealPrivateWrapped == null) return null;
        var raw = KeyWrap.Unwrap(Convert.FromBase64String(meta.SealPrivateWrapped), folderKey);
        try
        {
            if (raw.Length <= 32) throw new CryptographicException(L.T("Chave da pasta inválida."));
            return new SealKeys(raw[..32], Convert.FromBase64String(meta.SealX25519), raw[32..], Convert.FromBase64String(meta.SealMlKem768));
        }
        finally { CryptographicOperations.ZeroMemory(raw); }
    }

    /// <summary>Formato trancado sem senha: "PSK2" | tamanho (2) | encapsulamento híbrido | tamanho (2) |
    /// assinatura ML-DSA deste aparelho sobre o encapsulamento | conteúdo cifrado com uma chave única do
    /// arquivo, que só a chave privada da pasta recupera. A assinatura impede que um terceiro, que também
    /// conhece a chave pública da pasta, plante arquivos que pareçam do dono.</summary>
    private Action<Stream, Stream> SealedEncryptor(ICryptoEngine engine, byte[] x25519Public, byte[] mlKemPublic) =>
        (input, output) =>
        {
            var (encapsulation, shared) = HybridKem.Encapsulate(x25519Public, mlKemPublic);
            var fileKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, salt: null, info: SealInfo);
            try
            {
                var signature = _identity.Sign(SealSignInput(encapsulation));
                output.Write(SealMagic);
                WriteBlock(output, encapsulation);
                WriteBlock(output, signature);
                engine.Encrypt(input, output, fileKey);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(shared);
                CryptographicOperations.ZeroMemory(fileKey);
            }
        };

    private static byte[] SealSignInput(byte[] encapsulation)
    {
        byte[] input = [.. SealSignInfo, .. encapsulation];
        return SHA256.HashData(input);
    }

    private static void WriteBlock(Stream output, byte[] data)
    {
        if (data.Length > ushort.MaxValue) throw new InvalidOperationException(L.T("Bloco grande demais."));
        var length = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(length, (ushort)data.Length);
        output.Write(length);
        output.Write(data);
    }

    private static byte[] ReadBlock(Stream input, int minLength)
    {
        var length = new byte[2];
        if (ReadFull(input, length) != 2) throw new InvalidDataException(L.T("Arquivo criptografado incompleto ou corrompido."));
        var data = new byte[BinaryPrimitives.ReadUInt16BigEndian(length)];
        if (data.Length < minLength || ReadFull(input, data) != data.Length)
            throw new InvalidDataException(L.T("Arquivo criptografado incompleto ou corrompido."));
        return data;
    }

    /// <summary>A assinatura do arquivo trancado é de um aparelho que o dono já usou com a senha?</summary>
    private static bool IsTrustedSignature(byte[] encapsulation, byte[] signature, IReadOnlyCollection<string>? trustedSealers)
    {
        if (trustedSealers == null) return false;
        var message = SealSignInput(encapsulation);
        foreach (var key in trustedSealers)
        {
            try { if (MlDsa65.Verify(Convert.FromBase64String(key), message, signature)) return true; }
            catch (FormatException) { }
        }
        return false;
    }

    /// <summary>Abre um arquivo em qualquer formato: com a chave da pasta, ou trancado sem senha
    /// ("PSK2" assinado; "PSK1" antigo, sem assinatura). <paramref name="input"/> precisa permitir voltar ao início.</summary>
    /// <returns>true se a origem é confiável: cifrado com a chave da pasta (só o dono tem) ou trancado e
    /// assinado por um aparelho de confiança. false = pode ter sido plantado por outra pessoa.</returns>
    private static bool DecryptAny(ICryptoEngine engine, Stream input, Stream output, byte[] folderKey, SealKeys? seal,
        IReadOnlyCollection<string>? trustedSealers, bool trustUnsigned)
    {
        var magic = new byte[4];
        int read = ReadFull(input, magic);
        bool signed = read == 4 && magic.AsSpan().SequenceEqual(SealMagic);
        bool unsigned = read == 4 && magic.AsSpan().SequenceEqual(SealMagicUnsigned);
        if (!signed && !unsigned)
        {
            input.Position = 0;
            engine.Decrypt(input, output, folderKey);
            return true;
        }

        if (seal == null) throw new InvalidDataException(L.T("Arquivo trancado sem senha, mas a pasta não tem a chave para abri-lo."));
        var encapsulation = ReadBlock(input, 33);
        bool trusted = signed ? IsTrustedSignature(encapsulation, ReadBlock(input, 1), trustedSealers) || trustUnsigned : trustUnsigned;

        var shared = HybridKem.Decapsulate(encapsulation, seal.X25519Private, seal.X25519Public, seal.MlKemPrivate, seal.MlKemPublic);
        var fileKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, salt: null, info: SealInfo);
        try { engine.Decrypt(input, output, fileKey); }
        finally
        {
            CryptographicOperations.ZeroMemory(shared);
            CryptographicOperations.ZeroMemory(fileKey);
        }
        return trusted;
    }

    private static bool IsSealedFile(string file)
    {
        var magic = new byte[4];
        using var fs = File.OpenRead(file);
        return ReadFull(fs, magic) == 4 && (magic.AsSpan().SequenceEqual(SealMagic) || magic.AsSpan().SequenceEqual(SealMagicUnsigned));
    }

    /// <summary>Confere só a assinatura de um arquivo trancado, sem abri-lo.</summary>
    private static bool IsTrustedSealedFile(string file, IReadOnlyCollection<string>? trustedSealers, bool trustUnsigned)
    {
        if (trustUnsigned) return true;
        try
        {
            var magic = new byte[4];
            using var fs = File.OpenRead(file);
            if (ReadFull(fs, magic) != 4 || !magic.AsSpan().SequenceEqual(SealMagic)) return false;
            var encapsulation = ReadBlock(fs, 33);
            return IsTrustedSignature(encapsulation, ReadBlock(fs, 1), trustedSealers);
        }
        catch (InvalidDataException) { return false; }
    }

    private static int ReadFull(Stream s, byte[] buffer)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int r = s.Read(buffer, total, buffer.Length - total);
            if (r == 0) break;
            total += r;
        }
        return total;
    }

    /// <summary>Descriptografa todos os arquivos da pasta (todos os formatos; aceita a chave anterior
    /// se uma troca de chave ficou pela metade).</summary>
    /// <returns>Quantos arquivos foram abertos e quantos eram de origem não confirmada.</returns>
    private (int Count, int Unverified) DecryptAll(string folder, ProtectionMetadata meta, byte[] folderKey,
        IProgress<ProtectionProgress>? progress, CancellationToken ct, bool? trustUnsignedOverride = null)
    {
        bool trustUnsigned = trustUnsignedOverride ?? meta.TrustedSealers == null;
        var trusted = meta.TrustedSealers;
        var previousKey = meta.PreviousWrappedKey != null ? KeyWrap.Unwrap(Convert.FromBase64String(meta.PreviousWrappedKey), folderKey) : null;
        var seal = LoadSeal(meta, folderKey);
        try
        {
            var engine = CryptoEngineRegistry.Get(meta.EngineId);
            bool hideNames = meta.HideNames == true;
            CleanStaleTemps(folder);
            var files = EncryptedFiles(folder);
            int unverified = 0;
            for (int i = 0; i < files.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report(new(i, files.Count, hideNames ? "" : files[i]));
                bool ok;
                try { ok = DecryptFile(folder, files[i], (inS, outS) => DecryptAny(engine, inS, outS, folderKey, seal, trusted, trustUnsigned), hideNames); }
                catch (CryptographicException) when (previousKey != null)
                {
                    ok = DecryptFile(folder, files[i], (inS, outS) => DecryptAny(engine, inS, outS, previousKey!, seal, trusted, trustUnsigned), hideNames);
                }
                if (!ok) unverified++;
            }
            progress?.Report(new(files.Count, files.Count, ""));
            return (files.Count, unverified);
        }
        finally
        {
            if (previousKey != null) CryptographicOperations.ZeroMemory(previousKey);
            seal?.Wipe();
        }
    }

    // ───────────────────────── Autenticação ─────────────────────────

    /// <summary>Autorização: só quem tem a senha ou as palavras (o dono) pode gerenciar a pasta.
    /// Quem recebeu acesso por compartilhamento pode apenas abrir.</summary>
    private (ProtectionMetadata Meta, byte[] FolderKey) OpenAsOwner(string folder, UnlockRequest request)
    {
        if (request.Method == UnlockMethod.Identity)
            throw new UnauthorizedAccessException(L.T("Só o dono da pasta (com a senha ou as palavras) pode fazer isso."));
        return Open(folder, request);
    }

    private (ProtectionMetadata Meta, byte[] FolderKey) Open(string folder, UnlockRequest request)
    {
        EnsureFolder(folder);
        if (!IsProtected(folder)) throw new InvalidOperationException(L.T("Esta pasta não está protegida."));
        CheckThrottle(folder);

        ProtectionMetadata meta;
        try { meta = ProtectionMetadata.Load(folder); }
        catch (MetadataTamperedException ex)
        {
            _audit?.Append(AuditEvent.MetadataTampered, folder, ex.Message);
            throw;
        }

        byte[] folderKey;
        try { folderKey = UnwrapFolderKey(meta, request); }
        catch (CryptographicException)
        {
            RegisterFailure(folder);
            _audit?.Append(AuditEvent.UnlockFailed, folder, $"via {Describe(request.Method)}");
            throw new UnauthorizedAccessException(request.Method switch
            {
                UnlockMethod.Password => L.T("Senha incorreta."),
                UnlockMethod.Phrase => L.T("Palavras incorretas."),
                _ => L.T("Este aparelho não conseguiu abrir a pasta."),
            });
        }

        try { meta.VerifyIntegrity(folderKey); }
        catch (MetadataTamperedException ex)
        {
            CryptographicOperations.ZeroMemory(folderKey);
            _audit?.Append(AuditEvent.MetadataTampered, folder, ex.Message);
            throw;
        }

        _attempts.TryRemove(Path.GetFullPath(folder), out _);
        return (meta, folderKey);
    }

    private byte[] UnwrapFolderKey(ProtectionMetadata meta, UnlockRequest request)
    {
        if (meta.KdfMemoryKiB < MinKdfMemoryKiB || meta.KdfMemoryKiB > MaxKdfMemoryKiB ||
            meta.KdfIterations < 1 || meta.KdfIterations > MaxKdfIterations ||
            meta.KdfParallelism < 1 || meta.KdfParallelism > MaxKdfParallelism)
            throw new MetadataTamperedException(L.T("Os metadados da pasta têm parâmetros de senha fora do esperado (podem ter sido alterados)."));
        var kdf = new KdfParams(meta.KdfMemoryKiB, meta.KdfIterations, meta.KdfParallelism);
        switch (request.Method)
        {
            case UnlockMethod.Password:
            case UnlockMethod.Phrase:
            {
                if (string.IsNullOrWhiteSpace(request.Secret)) throw new CryptographicException();
                var (salt, wrapped, secret) = request.Method == UnlockMethod.Password
                    ? (meta.PasswordSalt, meta.PasswordWrappedKey, request.Secret)
                    : (meta.PhraseSalt, meta.PhraseWrappedKey, RecoveryPhraseGenerator.Normalize(request.Secret));
                var kek = KeyDerivation.Derive(secret, Convert.FromBase64String(salt), kdf);
                try { return KeyWrap.Unwrap(Convert.FromBase64String(wrapped), kek); }
                finally { CryptographicOperations.ZeroMemory(kek); }
            }
            case UnlockMethod.Identity:
            {
                var slot = meta.Recipients.FirstOrDefault(r => r.ContactId == _identity.Fingerprint)
                    ?? throw new CryptographicException();
                var shared = _identity.Decapsulate(Convert.FromBase64String(slot.Encapsulation));
                try { return KeyWrap.Unwrap(Convert.FromBase64String(slot.WrappedKey), shared); }
                finally { CryptographicOperations.ZeroMemory(shared); }
            }
            default: throw new ArgumentOutOfRangeException(nameof(request));
        }
    }

    private void CheckThrottle(string folder)
    {
        if (_attempts.TryGetValue(Path.GetFullPath(folder), out var a) && a.BlockedUntil > DateTime.UtcNow)
        {
            var secs = (int)Math.Ceiling((a.BlockedUntil - DateTime.UtcNow).TotalSeconds);
            throw new UnauthorizedAccessException(L.F("Muitas tentativas erradas. Aguarde {0} segundo(s).", secs));
        }
    }

    private void RegisterFailure(string folder)
    {
        _attempts.AddOrUpdate(Path.GetFullPath(folder),
            _ => (1, DateTime.MinValue),
            (_, a) =>
            {
                var n = a.Failures + 1;
                var delay = n <= FreeAttempts ? 0 : Math.Min(MaxDelaySeconds, 1 << Math.Min(n - FreeAttempts, 9));
                return (n, DateTime.UtcNow.AddSeconds(delay));
            });
    }

    // ───────────────────────── Auxiliares ─────────────────────────

    private string[] SetPasswordAndPhrase(ProtectionMetadata meta, byte[] folderKey, string password)
    {
        var words = RecoveryPhraseGenerator.Generate(password);
        var phrase = RecoveryPhraseGenerator.Normalize(string.Join(' ', words));
        var pwSalt = RandomNumberGenerator.GetBytes(16);
        var phSalt = RandomNumberGenerator.GetBytes(16);
        // Senha e palavras novas sempre usam o custo atual do Argon2id: uma pasta antiga (256 MB)
        // passa para 1 GB quando a senha ou a chave é trocada.
        (meta.KdfMemoryKiB, meta.KdfIterations, meta.KdfParallelism) = (_kdf.MemoryKiB, _kdf.Iterations, _kdf.Parallelism);
        var kdf = new KdfParams(meta.KdfMemoryKiB, meta.KdfIterations, meta.KdfParallelism);
        var pwKek = KeyDerivation.Derive(password, pwSalt, kdf);
        var phKek = KeyDerivation.Derive(phrase, phSalt, kdf);
        try
        {
            meta.PasswordSalt = Convert.ToBase64String(pwSalt);
            meta.PasswordWrappedKey = Convert.ToBase64String(KeyWrap.Wrap(folderKey, pwKek));
            meta.PhraseSalt = Convert.ToBase64String(phSalt);
            meta.PhraseWrappedKey = Convert.ToBase64String(KeyWrap.Wrap(folderKey, phKek));
            return words;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pwKek);
            CryptographicOperations.ZeroMemory(phKek);
        }
    }

    private static RecipientSlot CreateSlot(ContactCard contact, byte[] folderKey, DateTime? addedAt = null)
    {
        var (enc, shared) = HybridKem.Encapsulate(Convert.FromBase64String(contact.X25519), Convert.FromBase64String(contact.MlKem768));
        try
        {
            return new RecipientSlot
            {
                ContactId = contact.Fingerprint,
                Name = contact.Name,
                Contact = contact,
                Encapsulation = Convert.ToBase64String(enc),
                WrappedKey = Convert.ToBase64String(KeyWrap.Wrap(folderKey, shared)),
                AddedAtUtc = addedAt ?? DateTime.UtcNow,
            };
        }
        finally { CryptographicOperations.ZeroMemory(shared); }
    }

    private static string ResolvePassword(UnlockRequest request, string? password)
    {
        var pw = password ?? (request.Method == UnlockMethod.Password ? request.Secret : null)
            ?? throw new ArgumentException(L.T("Para trocar a chave da pasta é preciso informar a senha (atual ou nova)."));
        // Senha nova passa pela regra completa; a senha atual (já em uso) só precisa estar no formato.
        if (password != null) ValidatePassword(pw);
        else if (!PasswordPolicy.MeetsFormat(pw))
            throw new ArgumentException(L.F("Sua senha atual é do formato antigo (menor). Use \"Trocar senha...\" para criar uma no formato novo ({0} letras e {1} números) e depois troque a chave.",
                PasswordPolicy.LetterCount, PasswordPolicy.DigitCount));
        return pw;
    }

    private static void ValidatePassword(string password)
    {
        var error = PasswordPolicy.Validate(password, password);
        if (error != null) throw new ArgumentException(error);
    }

    private static string Describe(UnlockMethod m) => m switch
    {
        UnlockMethod.Password => "senha",
        UnlockMethod.Phrase => "palavras de recuperação",
        _ => "identidade do aparelho",
    };

    /// <summary>
    /// Todos os arquivos da pasta e das subpastas, SEM entrar em junções, atalhos simbólicos ou outros
    /// "pontos de nova análise": o que está por trás deles fica fora da pasta e nunca pode ser
    /// criptografado, sobrescrito ou apagado por engano.
    /// </summary>
    private static IEnumerable<string> FilesInside(string folder)
    {
        var pending = new Stack<string>();
        pending.Push(folder);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            List<FileSystemInfo> entries;
            try { entries = new DirectoryInfo(directory).EnumerateFileSystemInfos().ToList(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
            foreach (var entry in entries)
            {
                if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                if ((entry.Attributes & FileAttributes.Directory) != 0) pending.Push(entry.FullName);
                else yield return entry.FullName;
            }
        }
    }

    private static List<string> EncryptedFiles(string folder) =>
        FilesInside(folder)
            .Where(f => f.EndsWith(ProtectionMetadata.EncryptedExtension, StringComparison.OrdinalIgnoreCase))
            .ToList();

    /// <summary>Arquivos ainda abertos (não criptografados) dentro da pasta.</summary>
    private static List<string> PlainFiles(string folder) =>
        FilesInside(folder)
            .Where(f => !IsControlFile(folder, f)
                && !f.EndsWith(ProtectionMetadata.EncryptedExtension, StringComparison.OrdinalIgnoreCase)
                && !f.EndsWith(ProtectionMetadata.EncryptedExtension + TempSuffix, StringComparison.OrdinalIgnoreCase))
            .ToList();

    /// <summary>Apaga temporários que sobraram de uma operação interrompida (queda de energia, app encerrado).
    /// Podem conter conteúdo aberto. É seguro: o arquivo de origem só é removido depois que o temporário
    /// vira o arquivo final, então a origem ainda existe.</summary>
    private static void CleanStaleTemps(string folder)
    {
        foreach (var temp in FilesInside(folder)
                     .Where(f => f.EndsWith(ProtectionMetadata.EncryptedExtension + TempSuffix, StringComparison.OrdinalIgnoreCase))
                     .ToList())
        {
            try { File.SetAttributes(temp, FileAttributes.Normal); WipeAndDelete(temp); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private static void EncryptFile(string folder, string file, Action<Stream, Stream> encrypt, bool hideNames)
    {
        if (!hideNames)
        {
            Transform(file, file + ProtectionMetadata.EncryptedExtension, encrypt, wipeSource: true);
            return;
        }

        var attrs = File.GetAttributes(file);
        var header = NameEnvelope.BuildHeader(Path.GetRelativePath(folder, file), File.GetLastWriteTimeUtc(file), attrs);
        string destination;
        do
        {
            destination = Path.Combine(folder,
                Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant() + ProtectionMetadata.EncryptedExtension);
        } while (File.Exists(destination));
        var temp = destination + TempSuffix;

        File.SetAttributes(file, FileAttributes.Normal);
        try
        {
            using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
            using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                encrypt(new PrefixedStream(header, input), output);
                output.Flush(flushToDisk: true);
            }
            File.Move(temp, destination);
        }
        catch
        {
            if (File.Exists(temp)) File.Delete(temp);
            if (File.Exists(file)) File.SetAttributes(file, attrs);
            throw;
        }

        // A cópia criptografada já está gravada no disco: só agora o original some.
        WipeAndDelete(file);
        RemoveEmptyParents(folder, Path.GetDirectoryName(file));
    }

    /// <returns>false se o arquivo é de origem não confirmada (foi para a subpasta de quarentena).</returns>
    private static bool DecryptFile(string folder, string file, Func<Stream, Stream, bool> decrypt, bool hideNames)
    {
        if (!hideNames)
        {
            bool trustedLegacy = true;
            var plain = file[..^ProtectionMetadata.EncryptedExtension.Length];
            Transform(file, plain, (inS, outS) => trustedLegacy = decrypt(inS, outS));
            if (!trustedLegacy)
            {
                var quarantined = UniquePath(ResolveInside(folder, QuarantineFolder + "/" + Path.GetRelativePath(folder, plain).Replace(Path.DirectorySeparatorChar, '/')));
                Directory.CreateDirectory(Path.GetDirectoryName(quarantined)!);
                File.Move(plain, quarantined);
            }
            return trustedLegacy;
        }

        var temp = file + TempSuffix;
        try
        {
            string relativePath;
            DateTime lastWriteUtc;
            FileAttributes attrs;
            bool trusted;
            using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
            using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var sink = new EnvelopeSink(output);
                trusted = decrypt(input, sink);
                if (!sink.HeaderComplete) throw new InvalidDataException(L.T("Arquivo protegido sem o cabeçalho de nome (corrompido)."));
                (relativePath, lastWriteUtc, attrs) = (sink.RelativePath, sink.LastWriteUtc, sink.Attributes);
                output.Flush(flushToDisk: true);
            }

            // Origem não confirmada: não se mistura com os arquivos do dono.
            if (!trusted) relativePath = QuarantineFolder + "/" + relativePath;
            var destination = UniquePath(ResolveInside(folder, relativePath));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Move(temp, destination);
            try
            {
                File.SetLastWriteTimeUtc(destination, lastWriteUtc);
                // Oculto e Sistema só voltam em arquivo confirmado: um arquivo plantado não pode se esconder.
                var allowed = FileAttributes.ReadOnly | FileAttributes.Archive;
                if (trusted) allowed |= FileAttributes.Hidden | FileAttributes.System;
                var restorable = attrs & allowed;
                File.SetAttributes(destination, restorable == 0 ? FileAttributes.Normal : restorable);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }

            File.SetAttributes(file, FileAttributes.Normal);
            File.Delete(file);
            return trusted;
        }
        catch
        {
            if (File.Exists(temp)) File.Delete(temp);
            throw;
        }
    }

    /// <summary>O nome guardado dentro do arquivo nunca pode apontar para fora da pasta.</summary>
    private static string ResolveInside(string folder, string relativePath)
    {
        var parts = relativePath.Split('/');
        var invalid = Path.GetInvalidFileNameChars();
        if (Path.IsPathRooted(relativePath) ||
            parts.Any(p => p.Length == 0 || p == "." || p == ".." || p.IndexOfAny(invalid) >= 0))
            throw new InvalidDataException(L.T("Nome de arquivo inválido dentro do arquivo protegido."));

        var root = Path.GetFullPath(folder);
        if (!root.EndsWith(Path.DirectorySeparatorChar)) root += Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(root, Path.Combine(parts)));
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(L.T("Nome de arquivo inválido dentro do arquivo protegido."));

        // Nenhuma pasta do caminho pode ser junção ou atalho simbólico: gravar "dentro" dela seria gravar fora da pasta.
        var current = root.TrimEnd(Path.DirectorySeparatorChar);
        foreach (var part in parts[..^1])
        {
            current = Path.Combine(current, part);
            if (!Directory.Exists(current)) break; // daqui para baixo ainda não existe; será criado como pasta comum
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException(L.T("O caminho do arquivo passa por um atalho de pasta; recusado por segurança."));
        }
        return full;
    }

    /// <summary>Se já existe um arquivo com esse nome (colocado depois), grava como "nome (2).ext".</summary>
    private static string UniquePath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;
        var dir = Path.GetDirectoryName(path)!;
        var name = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (int n = 2; ; n++)
        {
            var candidate = Path.Combine(dir, $"{name} ({n}){ext}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
        }
    }

    /// <summary>Sobrescreve o conteúdo com dados aleatórios antes de apagar, para dificultar a
    /// recuperação do original com programas de "desfazer exclusão". (Em SSD o sistema pode manter
    /// cópias antigas fora do alcance do app; só a criptografia do disco inteiro cobre esse caso.)</summary>
    private static void WipeAndDelete(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);
            // Link físico: o mesmo conteúdo tem outro nome em outro lugar do disco. Sobrescrever destruiria
            // o arquivo de lá; então aqui só o nome é removido.
            if (HasOtherHardLinks(fs)) { fs.Dispose(); File.Delete(path); return; }
            var buffer = new byte[1024 * 1024];
            long remaining = fs.Length;
            while (remaining > 0)
            {
                int n = (int)Math.Min(buffer.Length, remaining);
                RandomNumberGenerator.Fill(buffer.AsSpan(0, n));
                fs.Write(buffer, 0, n);
                remaining -= n;
            }
            fs.Flush(flushToDisk: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        File.Delete(path);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;
        public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime, LastAccessTime, LastWriteTime;
        public uint VolumeSerialNumber, FileSizeHigh, FileSizeLow, NumberOfLinks, FileIndexHigh, FileIndexLow;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle hFile, out ByHandleFileInformation info);

    // Linux: statx devolve o número de links físicos (stx_nlink, 4 bytes no deslocamento 16).
    [DllImport("libc", SetLastError = true, CharSet = CharSet.Ansi)]
    private static extern int statx(int dirfd, string pathname, int flags, uint mask, byte[] statxbuf);
    private const int AtFdCwd = -100;
    private const uint StatxNlink = 0x4;

    private static bool HasOtherHardLinks(FileStream fs)
    {
        try
        {
            if (OperatingSystem.IsWindows())
                return GetFileInformationByHandle(fs.SafeFileHandle, out var info) && info.NumberOfLinks > 1;
            if (OperatingSystem.IsLinux())
            {
                var buffer = new byte[256];
                return statx(AtFdCwd, fs.Name, 0, StatxNlink, buffer) == 0 && BitConverter.ToUInt32(buffer, 16) > 1;
            }
            return false;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return false; }
    }

    /// <summary>Apaga as subpastas que ficaram vazias (a estrutura também é escondida).</summary>
    private static void RemoveEmptyParents(string folder, string? dir)
    {
        var root = Path.GetFullPath(folder);
        if (!root.EndsWith(Path.DirectorySeparatorChar)) root += Path.DirectorySeparatorChar;
        while (!string.IsNullOrEmpty(dir))
        {
            var full = Path.GetFullPath(dir);
            if (full.Length <= root.Length || !full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                if (Directory.EnumerateFileSystemEntries(full).Any()) return;
                Directory.Delete(full);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
            dir = Path.GetDirectoryName(full);
        }
    }

    /// <summary>Escreve num temporário, troca pelo destino e só então apaga a origem.</summary>
    private static void Transform(string source, string destination, Action<Stream, Stream> op, bool wipeSource = false)
    {
        var temp = destination + TempSuffix;
        var attrs = File.GetAttributes(source);
        File.SetAttributes(source, FileAttributes.Normal);
        try
        {
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.None))
            using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                op(input, output);
                if (wipeSource) output.Flush(flushToDisk: true);
            }

            File.Move(temp, destination, overwrite: true);
            if (!string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
            {
                if (wipeSource) WipeAndDelete(source); else File.Delete(source);
            }
            File.SetAttributes(destination, attrs);
        }
        catch
        {
            if (File.Exists(temp)) File.Delete(temp);
            if (File.Exists(source)) File.SetAttributes(source, attrs);
            throw;
        }
    }

    private static bool IsControlFile(string folder, string file)
    {
        var full = Path.GetFullPath(file);
        var meta = Path.GetFullPath(ProtectionMetadata.PathFor(folder));
        return string.Equals(full, meta, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(full, meta + TempSuffix, StringComparison.OrdinalIgnoreCase);
    }

    private static void EnsureFolder(string folder)
    {
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(L.F("Pasta não encontrada: {0}", folder));
    }
}
