using System.Text;
using PassSecure2.Core.Protection;
using Xunit;

namespace PassSecure2.Core.Tests;

public class NameHidingTests : TestFolder
{
    [Fact]
    public void Protect_hides_file_names_and_subfolders()
    {
        Owner.Protect(Dir, Pw);

        Assert.True(Owner.GetInfo(Dir).NamesHidden);
        Assert.Empty(Directory.EnumerateDirectories(Dir));
        var entries = Directory.EnumerateFiles(Dir, "*", SearchOption.AllDirectories).Select(f => Path.GetFileName(f)).ToList();
        Assert.Equal(5, entries.Count); // 4 arquivos + .passsecure
        Assert.All(entries.Where(n => n != ProtectionMetadata.FileName), n => Assert.Matches("^[0-9a-f]{32}\\.pss$", n));

        // O nome verdadeiro não aparece em claro em lugar nenhum.
        foreach (var f in Directory.EnumerateFiles(Dir))
        {
            var raw = Encoding.Latin1.GetString(File.ReadAllBytes(f));
            Assert.DoesNotContain("a.txt", raw);
            Assert.DoesNotContain("b.bin", raw);
            Assert.DoesNotContain("grande", raw);
        }
    }

    [Fact]
    public void Unprotect_restores_names_subfolders_and_dates()
    {
        var stamp = new DateTime(2020, 5, 17, 10, 30, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(Path.Combine(Dir, "sub", "b.bin"), stamp);

        Owner.Protect(Dir, Pw);
        Owner.Unprotect(Dir, UnlockRequest.WithPassword(Pw));

        AssertOriginals();
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(Path.Combine(Dir, "sub", "b.bin")));
    }

    [Fact]
    public void New_files_are_counted_and_protected_keeping_password_and_words()
    {
        var words = Owner.Protect(Dir, Pw);
        Assert.Equal(0, Owner.CountUnprotectedFiles(Dir));

        Directory.CreateDirectory(Path.Combine(Dir, "novos"));
        File.WriteAllText(Path.Combine(Dir, "novos", "segredo.txt"), "novo conteudo");
        File.WriteAllText(Path.Combine(Dir, "outro.txt"), "outro");
        Assert.Equal(2, Owner.CountUnprotectedFiles(Dir));

        Assert.Equal(2, Owner.ProtectNewFiles(Dir, UnlockRequest.WithPassword(Pw)));
        Assert.Equal(0, Owner.CountUnprotectedFiles(Dir));
        Assert.Equal(6, PssFiles().Length);
        Assert.False(Directory.Exists(Path.Combine(Dir, "novos")));
        Assert.Equal(0, Owner.ProtectNewFiles(Dir, UnlockRequest.WithPassword(Pw)));

        Owner.Unprotect(Dir, UnlockRequest.WithPhrase(string.Join(" ", words)));
        Assert.Equal("novo conteudo", File.ReadAllText(Path.Combine(Dir, "novos", "segredo.txt")));
        Assert.Equal("outro", File.ReadAllText(Path.Combine(Dir, "outro.txt")));
        AssertOriginals();
    }

    [Fact]
    public void New_files_need_the_right_password()
    {
        Owner.Protect(Dir, Pw);
        File.WriteAllText(Path.Combine(Dir, "novo.txt"), "x");
        Assert.Throws<UnauthorizedAccessException>(() => Owner.ProtectNewFiles(Dir, UnlockRequest.WithPassword("casazul19425")));
        Assert.Equal("x", File.ReadAllText(Path.Combine(Dir, "novo.txt")));
    }

    [Fact]
    public void New_file_with_same_name_does_not_overwrite_the_protected_one()
    {
        Owner.Protect(Dir, Pw);
        File.WriteAllText(Path.Combine(Dir, "a.txt"), "segundo A");
        Owner.ProtectNewFiles(Dir, UnlockRequest.WithPassword(Pw));

        Owner.Unprotect(Dir, UnlockRequest.WithPassword(Pw));

        var contents = new[] { "a.txt", "a (2).txt" }.Select(n => File.ReadAllText(Path.Combine(Dir, n))).OrderBy(c => c).ToArray();
        Assert.Equal(new[] { "conteudo A", "segundo A" }, contents);
    }

    [Fact]
    public void Rotate_key_keeps_hidden_names_working()
    {
        Owner.Protect(Dir, Pw);
        var words = Owner.RotateKey(Dir, UnlockRequest.WithPassword(Pw));
        File.WriteAllText(Path.Combine(Dir, "depois.txt"), "depois");
        Owner.ProtectNewFiles(Dir, UnlockRequest.WithPhrase(string.Join(" ", words)));

        Owner.Unprotect(Dir, UnlockRequest.WithPassword(Pw));

        Assert.Equal("depois", File.ReadAllText(Path.Combine(Dir, "depois.txt")));
        AssertOriginals();
    }

    [Fact]
    public void Old_format_with_visible_names_still_works()
    {
        Owner.Protect(Dir, Pw, hideNames: false);
        Assert.False(Owner.GetInfo(Dir).NamesHidden);
        Assert.True(File.Exists(Path.Combine(Dir, "a.txt.pss")));
        Assert.True(File.Exists(Path.Combine(Dir, "sub", "b.bin.pss")));
        Assert.DoesNotContain("HideNames", File.ReadAllText(ProtectionMetadata.PathFor(Dir)));

        File.WriteAllText(Path.Combine(Dir, "novo.txt"), "novo");
        Assert.Equal(1, Owner.ProtectNewFiles(Dir, UnlockRequest.WithPassword(Pw)));
        Assert.True(File.Exists(Path.Combine(Dir, "novo.txt.pss")));
        Assert.False(File.Exists(Path.Combine(Dir, "novo.txt")));

        Owner.Unprotect(Dir, UnlockRequest.WithPassword(Pw));
        Assert.Equal("novo", File.ReadAllText(Path.Combine(Dir, "novo.txt")));
        AssertOriginals();
    }
}
