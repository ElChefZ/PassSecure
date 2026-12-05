using System.Text.Json.Nodes;
using PassSecure2.Core.Audit;
using PassSecure2.Core.Identity;
using PassSecure2.Core.Pq;
using PassSecure2.Core.Protection;
using Xunit;

namespace PassSecure2.Core.Tests;

public class KeyManagementTests : TestFolder
{
    [Fact]
    public void Shared_folder_opens_on_recipient_device_without_password()
    {
        Owner.Protect(Dir, Pw);
        Owner.Share(Dir, UnlockRequest.WithPassword(Pw), ContactCard.FromJson(Bob.ToContactCard().ToJson()));

        Assert.True(BobService.GetInfo(Dir).CanOpenWithIdentity);
        Assert.False(Owner.GetInfo(Dir).CanOpenWithIdentity);
        BobService.Unprotect(Dir, UnlockRequest.WithIdentity());
        AssertOriginals();
    }

    [Fact]
    public void Recipient_cannot_manage_the_folder()
    {
        Owner.Protect(Dir, Pw);
        Owner.Share(Dir, UnlockRequest.WithPassword(Pw), Bob.ToContactCard());
        Assert.Throws<UnauthorizedAccessException>(() => BobService.ChangePassword(Dir, UnlockRequest.WithIdentity(), "outrasenhaboa583921"));
        Assert.Throws<UnauthorizedAccessException>(() => BobService.Share(Dir, UnlockRequest.WithIdentity(), Bob.ToContactCard()));
    }

    [Fact]
    public void Revoke_removes_access_rotates_key_and_issues_new_words()
    {
        var oldWords = Owner.Protect(Dir, Pw);
        Owner.Share(Dir, UnlockRequest.WithPassword(Pw), Bob.ToContactCard());
        var keyBefore = FirstPss();

        var newWords = Owner.Revoke(Dir, UnlockRequest.WithPassword(Pw), Bob.Fingerprint);

        var info = Owner.GetInfo(Dir);
        Assert.Empty(info.Recipients);
        Assert.Equal(2, info.KeyVersion);
        Assert.False(info.RotationPending);
        Assert.NotEqual(keyBefore, FirstPss());
        Assert.Throws<UnauthorizedAccessException>(() => BobService.Unprotect(Dir, UnlockRequest.WithIdentity()));
        Assert.Throws<UnauthorizedAccessException>(() => Owner.Unprotect(Dir, UnlockRequest.WithPhrase(string.Join(" ", oldWords))));

        Owner.Unprotect(Dir, UnlockRequest.WithPhrase(string.Join(" ", newWords)));
        AssertOriginals();
    }

    [Fact]
    public void Change_password_keeps_files_and_old_password_stops_working()
    {
        Owner.Protect(Dir, Pw);
        var encrypted = FirstPss();
        Owner.ChangePassword(Dir, UnlockRequest.WithPassword(Pw), "novasenhaforte582139");

        Assert.Equal(encrypted, FirstPss());
        Assert.Throws<UnauthorizedAccessException>(() => Owner.Unprotect(Dir, UnlockRequest.WithPassword(Pw)));
        Owner.Unprotect(Dir, UnlockRequest.WithPassword("novasenhaforte582139"));
        AssertOriginals();
    }

    [Fact]
    public void Rotate_key_with_recipient_keeps_recipient_access()
    {
        Owner.Protect(Dir, Pw);
        Owner.Share(Dir, UnlockRequest.WithPassword(Pw), Bob.ToContactCard());
        Owner.RotateKey(Dir, UnlockRequest.WithPassword(Pw));
        Assert.Equal(2, Owner.GetInfo(Dir).KeyVersion);
        BobService.Unprotect(Dir, UnlockRequest.WithIdentity());
        AssertOriginals();
    }

    [Fact]
    public void Tampered_metadata_is_detected()
    {
        Owner.Protect(Dir, Pw);
        var path = ProtectionMetadata.PathFor(Dir);
        File.SetAttributes(path, FileAttributes.Normal);
        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        json["KeyVersion"] = 99;
        File.WriteAllText(path, json.ToJsonString());

        Assert.Throws<MetadataTamperedException>(() => Owner.Unprotect(Dir, UnlockRequest.WithPassword(Pw)));
        Assert.Contains(AliceAudit.Verify().Entries, e => e.Event == AuditEvent.MetadataTampered);
    }

    [Fact]
    public void Resigned_metadata_by_outsider_fails_integrity_check()
    {
        Owner.Protect(Dir, Pw);
        // Alguém sem a chave da pasta tenta adicionar o próprio acesso e reassinar com a própria identidade.
        var meta = ProtectionMetadata.Load(Dir);
        meta.Recipients.Add(new RecipientSlot { ContactId = Bob.Fingerprint, Name = "Bob", Contact = Bob.ToContactCard() });
        meta.Save(Dir, new byte[32], Bob);

        Assert.Throws<MetadataTamperedException>(() => Owner.Unprotect(Dir, UnlockRequest.WithPassword(Pw)));
    }

    [Fact]
    public void Audit_log_records_events_and_detects_tampering()
    {
        Owner.Protect(Dir, Pw);
        Assert.Throws<UnauthorizedAccessException>(() => Owner.Unprotect(Dir, UnlockRequest.WithPassword("errada12345x")));
        Owner.Unprotect(Dir, UnlockRequest.WithPassword(Pw));

        var v = AliceAudit.Verify();
        Assert.True(v.IsValid);
        Assert.Equal([AuditEvent.Protect, AuditEvent.UnlockFailed, AuditEvent.Unprotect], v.Entries.Select(e => e.Event));
        var log = File.ReadAllText(Path.Combine(AppData, "audit.log"));
        Assert.DoesNotContain(Pw, log);
        Assert.DoesNotContain("errada12345x", log);

        File.WriteAllText(Path.Combine(AppData, "audit.log"), log.Replace("UnlockFailed", "Unprotect").Replace("\"Event\":2", "\"Event\":1"));
        Assert.False(AliceAudit.Verify().IsValid);
    }

    [Fact]
    public void Contact_card_rejects_tampering()
    {
        var card = Alice.ToContactCard();
        Assert.True(ContactCard.FromJson(card.ToJson()).VerifySelfSignature());
        var forged = card.Clone();
        forged.Name = "Mallory";
        Assert.Throws<InvalidDataException>(() => ContactCard.FromJson(forged.ToJson()));
    }

    [Fact]
    public void Hybrid_kem_round_trip()
    {
        var (enc, key) = HybridKem.Encapsulate(Bob.X25519Public, Bob.MlKemPublic);
        Assert.Equal(32 + 1088, enc.Length);
        Assert.Equal(key, Bob.Decapsulate(enc));
        Assert.NotEqual(key, Alice.Decapsulate(enc));
    }

    [Fact]
    public void Identity_store_persists_keys_with_protector()
    {
        var store = new IdentityStore(AppData, new XorTestProtector());
        var first = store.LoadOrCreate();
        var second = store.LoadOrCreate();
        Assert.Equal(first.Fingerprint, second.Fingerprint);
        var raw = File.ReadAllBytes(Path.Combine(AppData, "identity.bin"));
        Assert.DoesNotContain("MlDsaPrivate", System.Text.Encoding.UTF8.GetString(raw));
    }

    private sealed class XorTestProtector : ISecretProtector
    {
        public byte[] Protect(byte[] d) => d.Select(b => (byte)(b ^ 0x5A)).ToArray();
        public byte[] Unprotect(byte[] d) => Protect(d);
    }

    [Fact]
    public void Rotating_with_an_old_format_password_asks_for_a_new_one()
    {
        Owner.Protect(Dir, Pw);
        Assert.Throws<ArgumentException>(() => Owner.RotateKey(Dir, UnlockRequest.WithPassword("casazul19424")));
    }

    [Fact]
    public void Changing_the_password_upgrades_the_argon2_cost()
    {
        var cheap = new FolderProtectionService(Alice, null, new Security.KdfParams(8 * 1024, 1, 1));
        cheap.Protect(Dir, Pw);
        var stronger = new FolderProtectionService(Alice, null, new Security.KdfParams(16 * 1024, 2, 1));
        stronger.ChangePassword(Dir, UnlockRequest.WithPassword(Pw), "novasenhaforte582139");

        var meta = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(ProtectionMetadata.PathFor(Dir)))!;
        Assert.Equal(16 * 1024, meta["KdfMemoryKiB"]!.GetValue<int>());
        Assert.Equal(2, meta["KdfIterations"]!.GetValue<int>());
        stronger.Unprotect(Dir, UnlockRequest.WithPassword("novasenhaforte582139"));
        AssertOriginals();
    }

    [Fact]
    public void Each_word_can_be_any_word_of_the_list()
    {
        // Com o sorteio cobrindo a lista inteira, a mesma senha produz palavras espalhadas pela lista toda.
        var seen = new HashSet<string>();
        for (int i = 0; i < 400; i++)
            foreach (var w in Rules.RecoveryPhraseGenerator.Generate(Pw)) seen.Add(w);
        Assert.True(seen.Count > Rules.WordList.Words.Count * 0.95, $"só {seen.Count} palavras distintas");
    }
}
