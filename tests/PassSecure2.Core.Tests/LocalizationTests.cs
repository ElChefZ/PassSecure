using System.Text.RegularExpressions;
using PassSecure2.Core.Localization;
using Xunit;

namespace PassSecure2.Core.Tests;

/// <summary>Idiomas: inglês é o padrão e todo texto da interface tem inglês e espanhol.</summary>
public class LocalizationTests
{
    [Fact]
    public void English_is_the_default() => Assert.Equal("en", L.Default);

    [Fact]
    public void Translates_to_each_language()
    {
        Assert.Equal("Wrong password.", L.T("Senha incorreta.", L.English));
        Assert.Equal("Contraseña incorrecta.", L.T("Senha incorreta.", L.Spanish));
        Assert.Equal("Senha incorreta.", L.T("Senha incorreta.", L.Portuguese));
    }

    [Fact]
    public void Generated_device_names_follow_the_language_but_custom_names_do_not()
    {
        Assert.Equal("Device 4F2A9C", L.DeviceName("Aparelho 4F2A9C")); // padrão: inglês
        Assert.Equal("Meu PC", L.DeviceName("Meu PC"));
    }

    [Fact]
    public void Unknown_language_falls_back_to_english() => Assert.Equal("en", L.Normalize("fr"));

    /// <summary>Varre o código das telas (Windows e Linux) e o núcleo: cada texto marcado precisa de tradução.</summary>
    [Fact]
    public void Every_interface_text_has_a_translation()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "PassSecure2.sln"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var src = Path.Combine(dir!.FullName, "src");
        var missing = new List<string>();
        var files = Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories)
            .Where(f => (f.EndsWith(".cs") || f.EndsWith(".xaml") || f.EndsWith(".axaml"))
                        && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")
                        && !f.EndsWith("Translations.cs"));
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(text, @"L\.[TF]\(""((?:[^""\\]|\\.)*)"""))
                if (!L.HasTranslation(Regex.Unescape(m.Groups[1].Value)) && !L.HasTranslation(m.Groups[1].Value))
                    missing.Add($"{Path.GetFileName(file)}: {m.Groups[1].Value}");
            foreach (Match m in Regex.Matches(text, @"\{l:T '([^']*)'\}"))
                if (!L.HasTranslation(m.Groups[1].Value)) missing.Add($"{Path.GetFileName(file)}: {m.Groups[1].Value}");
        }
        Assert.True(missing.Count == 0, "Sem tradução:\n" + string.Join("\n", missing));
    }
}
