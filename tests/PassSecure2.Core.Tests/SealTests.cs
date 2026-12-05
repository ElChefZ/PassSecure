using System.Text.Json.Nodes;
using PassSecure2.Core.Protection;
using Xunit;

namespace PassSecure2.Core.Tests;

/// <summary>Abrir a pasta para uso e trancar de novo sem senha (chave pública da pasta).</summary>
public class SealTests : TestFolder
{
    [Fact]
    public void Unlock_opens_files_but_folder_stays_protected()
    {
        Owner.Protect(Dir, Pw);
        Assert.Equal(new UnlockResult(4, 0), Owner.Unlock(Dir, UnlockRequest.WithPassword(Pw)));

        Assert.True(Owner.IsProtected(Dir));
        AssertOriginals();
        Assert.Equal(4, Owner.CountUnprotectedFiles(Dir));
    }

    [Fact]
    public void Seal_locks_everything_without_password_and_password_opens_again()
    {
        var words = Owner.Protect(Dir, Pw);
        Owner.Unlock(Dir, UnlockRequest.WithPassword(Pw));
        File.WriteAllText(Path.Combine(Dir, "sub", "novo.txt"), "criado com a pasta aberta");

        Assert.True(Owner.CanSeal(Dir));
        Assert.Equal(new SealResult(5, 0), Owner.Seal(Dir));

        Assert.Equal(0, Owner.CountUnprotectedFiles(Dir));
        Assert.Empty(Directory.EnumerateDirectories(Dir));
        Assert.Equal(5, PssFiles().Length);
        Assert.All(PssFiles(), f => Assert.Equal("PSK2"u8.ToArray(), File.ReadAllBytes(f)[..4]));

        Owner.Unlock(Dir, UnlockRequest.WithPhrase(string.Join(" ", words)));
        Assert.Equal("criado com a pasta aberta", File.ReadAllText(Path.Combine(Dir, "sub", "novo.txt")));
        File.Delete(Path.Combine(Dir, "sub", "novo.txt"));
        AssertOriginals();

        Owner.Seal(Dir);
        Owner.Unprotect(Dir, UnlockRequest.WithPassword(Pw));
        AssertOriginals();
        Assert.False(Owner.IsProtected(Dir));
    }

    [Fact]
    public void Wrong_password_does_not_open_sealed_files()
    {
        Owner.Protect(Dir, Pw);
        Owner.Unlock(Dir, UnlockRequest.WithPassword(Pw));
        Owner.Seal(Dir);
        Assert.Throws<UnauthorizedAccessException>(() => Owner.Unlock(Dir, UnlockRequest.WithPassword("casazul19425")));
        Assert.Equal(4, PssFiles().Length);
    }

    [Fact]
    public void New_file_in_locked_folder_is_sealed_without_password()
    {
        Owner.Protect(Dir, Pw);
        File.WriteAllText(Path.Combine(Dir, "entrou.txt"), "entrou depois");

        Assert.Equal(new SealResult(1, 0), Owner.Seal(Dir));
        Assert.False(File.Exists(Path.Combine(Dir, "entrou.txt")));

        Owner.Unprotect(Dir, UnlockRequest.WithPassword(Pw));
        Assert.Equal("entrou depois", File.ReadAllText(Path.Combine(Dir, "entrou.txt")));
        AssertOriginals();
    }

    [Fact]
    public void Seal_waits_for_files_that_were_just_modified()
    {
        Owner.Protect(Dir, Pw);
        File.WriteAllText(Path.Combine(Dir, "copiando.txt"), "ainda chegando");

        Assert.Equal(new SealResult(0, 1), Owner.Seal(Dir, minAge: TimeSpan.FromMinutes(5)));
        Assert.True(File.Exists(Path.Combine(Dir, "copiando.txt")));

        File.SetLastWriteTimeUtc(Path.Combine(Dir, "copiando.txt"), DateTime.UtcNow.AddHours(-1));
        Assert.Equal(new SealResult(1, 0), Owner.Seal(Dir, minAge: TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void Rotate_key_keeps_sealed_files_readable_and_changes_the_folder_key_pair()
    {
        Owner.Protect(Dir, Pw);
        Owner.Unlock(Dir, UnlockRequest.WithPassword(Pw));
        Owner.Seal(Dir);
        var before = File.ReadAllText(ProtectionMetadata.PathFor(Dir));

        var words = Owner.RotateKey(Dir, UnlockRequest.WithPassword(Pw));

        var after = JsonNode.Parse(File.ReadAllText(ProtectionMetadata.PathFor(Dir)))!;
        Assert.DoesNotContain(after["SealX25519"]!.GetValue<string>(), before);
        File.WriteAllText(Path.Combine(Dir, "depois.txt"), "depois da troca");
        Assert.Equal(new SealResult(1, 0), Owner.Seal(Dir));

        Owner.Unprotect(Dir, UnlockRequest.WithPhrase(string.Join(" ", words)));
        Assert.Equal("depois da troca", File.ReadAllText(Path.Combine(Dir, "depois.txt")));
        AssertOriginals();
    }

    [Fact]
    public void Another_device_cannot_seal_until_it_opens_with_the_password()
    {
        Owner.Protect(Dir, Pw);
        File.WriteAllText(Path.Combine(Dir, "novo.txt"), "x");

        Assert.False(BobService.CanSeal(Dir));
        Assert.Throws<InvalidOperationException>(() => BobService.Seal(Dir));
        Assert.True(File.Exists(Path.Combine(Dir, "novo.txt")));

        BobService.Unlock(Dir, UnlockRequest.WithPassword(Pw));
        Assert.True(BobService.CanSeal(Dir));
        Assert.Equal(5, BobService.Seal(Dir).Sealed);
        BobService.Unprotect(Dir, UnlockRequest.WithPassword(Pw));
        AssertOriginals();
    }

    [Fact]
    public void Sealed_file_without_a_trusted_signature_goes_to_quarantine()
    {
        Owner.Protect(Dir, Pw);
        File.WriteAllText(Path.Combine(Dir, "novo.txt"), "plantado?");
        Owner.Seal(Dir);

        // Estraga a assinatura do arquivo trancado: é o que um terceiro produziria, pois ele conhece a
        // chave pública da pasta mas não tem a chave de assinatura deste aparelho.
        var sealedFile = PssFiles().Single(f => File.ReadAllBytes(f).AsSpan(0, 4).SequenceEqual("PSK2"u8));
        var bytes = File.ReadAllBytes(sealedFile);
        int encapsulationLength = (bytes[4] << 8) | bytes[5];
        bytes[6 + encapsulationLength + 2 + 10] ^= 0xFF;
        File.WriteAllBytes(sealedFile, bytes);

        var result = Owner.Unlock(Dir, UnlockRequest.WithPassword(Pw));

        Assert.Equal(new UnlockResult(5, 1), result);
        Assert.False(File.Exists(Path.Combine(Dir, "novo.txt")));
        Assert.Equal("plantado?", File.ReadAllText(Path.Combine(Dir, FolderProtectionService.QuarantineFolder, "novo.txt")));
        AssertOriginals();
    }

    [Fact]
    public void Key_rotation_refuses_to_launder_unverified_files()
    {
        Owner.Protect(Dir, Pw);
        File.WriteAllText(Path.Combine(Dir, "novo.txt"), "x");
        Owner.Seal(Dir);
        var sealedFile = PssFiles().Single(f => File.ReadAllBytes(f).AsSpan(0, 4).SequenceEqual("PSK2"u8));
        var bytes = File.ReadAllBytes(sealedFile);
        int encapsulationLength = (bytes[4] << 8) | bytes[5];
        bytes[6 + encapsulationLength + 2 + 10] ^= 0xFF;
        File.WriteAllBytes(sealedFile, bytes);

        Assert.Throws<InvalidOperationException>(() => Owner.RotateKey(Dir, UnlockRequest.WithPassword(Pw)));
    }

    [Fact]
    public void Leftover_temporary_files_are_removed_when_locking()
    {
        Owner.Protect(Dir, Pw);
        var leftover = Path.Combine(Dir, "0123456789abcdef0123456789abcdef.pss.tmp");
        File.WriteAllText(leftover, "conteudo aberto que sobrou de uma queda de energia");

        Owner.Seal(Dir);

        Assert.False(File.Exists(leftover));
        Assert.Equal(4, PssFiles().Length);
    }

    [Fact]
    public void Protecting_never_follows_a_folder_link_to_outside()
    {
        var outside = Path.Combine(Path.GetTempPath(), "pss-outside-" + Guid.NewGuid());
        Directory.CreateDirectory(outside);
        var outsideFile = Path.Combine(outside, "nao-toque.txt");
        File.WriteAllText(outsideFile, "fora da pasta protegida");
        var link = Path.Combine(Dir, "atalho");
        try
        {
            try { Directory.CreateSymbolicLink(link, outside); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; } // sem permissão para criar atalho neste PC

            Owner.Protect(Dir, Pw);
            File.WriteAllText(Path.Combine(outside, "outro.txt"), "tambem fora");
            Owner.Seal(Dir);

            Assert.Equal("fora da pasta protegida", File.ReadAllText(outsideFile));
            Assert.Equal("tambem fora", File.ReadAllText(Path.Combine(outside, "outro.txt")));
            Assert.Equal(4, PssFiles().Length);
        }
        finally
        {
            if (Directory.Exists(link)) Directory.Delete(link);
            Directory.Delete(outside, true);
        }
    }
}
