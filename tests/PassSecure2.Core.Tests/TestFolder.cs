using PassSecure2.Core.Audit;
using PassSecure2.Core.Identity;
using PassSecure2.Core.Protection;
using PassSecure2.Core.Security;
using Xunit;

namespace PassSecure2.Core.Tests;

/// <summary>Pasta temporária com arquivos de exemplo + serviço com Argon2 leve (só para os testes rodarem rápido).</summary>
public abstract class TestFolder : IDisposable
{
    protected const string Pw = "casazulverde194258";
    protected static readonly KdfParams FastKdf = new(8 * 1024, 1, 1);
    protected static readonly DeviceIdentity Alice = DeviceIdentity.Create("Alice");
    protected static readonly DeviceIdentity Bob = DeviceIdentity.Create("Bob");

    protected readonly string Dir = Path.Combine(Path.GetTempPath(), "pss-test-" + Guid.NewGuid());
    protected readonly string AppData = Path.Combine(Path.GetTempPath(), "pss-appdata-" + Guid.NewGuid());
    protected readonly AuditLog AliceAudit;
    protected readonly FolderProtectionService Owner;
    protected readonly FolderProtectionService BobService;

    protected TestFolder()
    {
        Directory.CreateDirectory(Path.Combine(Dir, "sub"));
        File.WriteAllText(Path.Combine(Dir, "a.txt"), "conteudo A");
        File.WriteAllBytes(Path.Combine(Dir, "sub", "b.bin"), new byte[] { 1, 2, 3, 4, 5 });
        File.WriteAllBytes(Path.Combine(Dir, "vazio.dat"), Array.Empty<byte>());
        File.WriteAllBytes(Path.Combine(Dir, "grande.bin"), BigContent());
        AliceAudit = new AuditLog(AppData, Alice);
        Owner = new FolderProtectionService(Alice, AliceAudit, FastKdf);
        BobService = new FolderProtectionService(Bob, null, FastKdf);
    }

    private static byte[] BigContent()
    {
        var big = new byte[3 * 1024 * 1024 + 7];
        new Random(1).NextBytes(big);
        return big;
    }

    /// <summary>Arquivos criptografados (nomes aleatórios quando a pasta esconde os nomes).</summary>
    protected string[] PssFiles() =>
        Directory.EnumerateFiles(Dir, "*.pss", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();

    protected byte[] FirstPss() => File.ReadAllBytes(PssFiles()[0]);

    protected void AssertOriginals()
    {
        Assert.Equal("conteudo A", File.ReadAllText(Path.Combine(Dir, "a.txt")));
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, File.ReadAllBytes(Path.Combine(Dir, "sub", "b.bin")));
        Assert.Empty(File.ReadAllBytes(Path.Combine(Dir, "vazio.dat")));
        Assert.Equal(BigContent(), File.ReadAllBytes(Path.Combine(Dir, "grande.bin")));
        Assert.Empty(Directory.EnumerateFiles(Dir, "*.pss", SearchOption.AllDirectories));
        Assert.Empty(Directory.EnumerateFiles(Dir, "*.tmp", SearchOption.AllDirectories));
    }

    public void Dispose()
    {
        foreach (var d in new[] { Dir, AppData })
        {
            if (!Directory.Exists(d)) continue;
            foreach (var f in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))
                File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(d, true);
        }
    }
}
