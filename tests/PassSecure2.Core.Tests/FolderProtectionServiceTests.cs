using System.Text.Json.Nodes;
using PassSecure2.Core.Protection;
using PassSecure2.Core.Rules;
using PassSecure2.Core.Security;
using Xunit;

namespace PassSecure2.Core.Tests;

public class FolderProtectionServiceTests : TestFolder
{
    [Fact]
    public void Protect_returns_twelve_words_from_list()
    {
        var words = Owner.Protect(Dir, Pw);
        Assert.Equal(12, words.Length);
        Assert.All(words, w => Assert.Contains(w, WordList.Words));
        Assert.False(File.Exists(Path.Combine(Dir, "a.txt")));
        Assert.Equal(4, PssFiles().Length);
    }

    [Fact]
    public void Unprotect_with_password_restores_files()
    {
        Owner.Protect(Dir, Pw);
        Owner.Unprotect(Dir, UnlockRequest.WithPassword(Pw));
        Assert.False(Owner.IsProtected(Dir));
        AssertOriginals();
    }

    [Fact]
    public void Unprotect_with_words_restores_files()
    {
        var words = Owner.Protect(Dir, Pw);
        Owner.Unprotect(Dir, UnlockRequest.WithPhrase("  " + string.Join("   ", words).ToUpperInvariant() + " "));
        AssertOriginals();
    }

    [Fact]
    public void Wrong_password_or_words_fail_and_keep_files_encrypted()
    {
        Owner.Protect(Dir, Pw);
        Assert.Throws<UnauthorizedAccessException>(() => Owner.Unprotect(Dir, UnlockRequest.WithPassword("casazul19425")));
        Assert.Throws<UnauthorizedAccessException>(() => Owner.Unprotect(Dir, UnlockRequest.WithPhrase("search search search search search search search")));
        Assert.False(File.Exists(Path.Combine(Dir, "a.txt")));
        Assert.Equal(4, PssFiles().Length);
    }

    [Fact]
    public void Metadata_does_not_contain_password_or_words()
    {
        var words = Owner.Protect(Dir, Pw);
        var meta = File.ReadAllText(ProtectionMetadata.PathFor(Dir));
        Assert.DoesNotContain(Pw, meta);
        Assert.DoesNotContain(string.Join(" ", words), meta);
    }

    [Fact]
    public void Too_many_wrong_attempts_are_throttled()
    {
        Owner.Protect(Dir, Pw);
        for (int i = 0; i < 4; i++)
            Assert.Throws<UnauthorizedAccessException>(() => Owner.Unprotect(Dir, UnlockRequest.WithPassword("errada12345x")));
        var ex = Assert.Throws<UnauthorizedAccessException>(() => Owner.Unprotect(Dir, UnlockRequest.WithPassword(Pw)));
        Assert.Contains("Aguarde", ex.Message);
    }

    [Fact]
    public void Old_unsigned_metadata_format_is_rejected()
    {
        // O formato 2 não tinha assinatura nem selo: aceitar deixaria qualquer um trocar campos dos metadados.
        Owner.Protect(Dir, Pw);
        var path = ProtectionMetadata.PathFor(Dir);
        File.SetAttributes(path, FileAttributes.Normal);
        var json = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        json["FormatVersion"] = 2;
        foreach (var k in new[] { "Signer", "IntegrityTag", "Signature" }) json.Remove(k);
        File.WriteAllText(path, json.ToJsonString());

        Assert.Throws<InvalidDataException>(() => Owner.Unprotect(Dir, UnlockRequest.WithPassword(Pw)));
        Assert.False(Owner.CanSeal(Dir));
        Assert.Equal(4, PssFiles().Length);
    }

    [Theory]
    [InlineData("casazulverde194258", true)]
    [InlineData("908172 lbmzkrpqtgvx", true)]                 // números antes das letras também vale
    [InlineData("Minha frase longa de 2026, numero 19!", true)]
    [InlineData("casazul19424", false)]                       // formato antigo: poucas letras e números
    [InlineData("casazulverde19425", false)]                  // só 5 números
    [InlineData("casazulverd194258", false)]                  // só 11 letras
    [InlineData("abcdefghijkl938271", false)]                 // sequência óbvia
    [InlineData("aaaaaaaaaaaa938271", false)]                 // repetição
    [InlineData("qwertyuiopkm938271", false)]                 // fileira do teclado
    [InlineData("abababababab121212", false)]                 // pouca variedade
    [InlineData("so letras e nenhum numero aqui", false)]
    [InlineData("1234567890123456789", false)]
    public void Password_needs_twelve_letters_and_six_digits(string pw, bool ok) =>
        Assert.Equal(ok, PasswordPolicy.Validate(pw, pw) is null);

    [Fact]
    public void Password_longer_than_the_limit_is_rejected() =>
        Assert.NotNull(PasswordPolicy.Validate(new string('a', 60) + "12345", new string('a', 60) + "12345"));

    [Fact]
    public void Word_rule_uses_the_first_twelve_letters_and_first_six_digits()
    {
        Assert.Equal(("casazulverde", 194258), PasswordPolicy.Split("casazulverde194258"));
        Assert.Equal(("MinhaSenhamu", 421999), PasswordPolicy.Split("Minha-Senha_42 muito longa 1999"));
    }

    [Fact]
    public void Long_password_with_symbols_protects_and_opens_the_folder()
    {
        const string longPw = "Minha frase longa de 2026, numero 19!";
        var words = Owner.Protect(Dir, longPw);
        Assert.Equal(12, words.Length);
        Assert.Throws<UnauthorizedAccessException>(() => Owner.Unlock(Dir, UnlockRequest.WithPassword("Minha frase longa de 2026, numero 18!")));
        Owner.Unprotect(Dir, UnlockRequest.WithPassword(longPw));
        AssertOriginals();
    }
}
