using System.Globalization;

namespace PassSecure2.Core.Localization;

/// <summary>
/// Idiomas do app: inglês (padrão), português e espanhol.
/// O texto em português do código é a chave; <see cref="Translations"/> tem o inglês e o espanhol de cada um.
/// Texto sem tradução cai no original (o teste de cobertura impede que isso chegue a uma versão publicada).
/// </summary>
public static class L
{
    public const string English = "en", Portuguese = "pt", Spanish = "es";
    public const string Default = English;

    /// <summary>Código e nome de cada idioma, na ordem do seletor.</summary>
    public static readonly IReadOnlyList<(string Code, string Name)> Languages =
        [(English, "English"), (Portuguese, "Português"), (Spanish, "Español")];

    public static string Current { get; private set; } = Default;

    /// <summary>Avisa as telas abertas para refazerem os textos.</summary>
    public static event Action? Changed;

    public static void Set(string? code)
    {
        var next = Normalize(code);
        if (next == Current) return;
        Current = next;
        Changed?.Invoke();
    }

    public static string Normalize(string? code) =>
        code is Portuguese or Spanish or English ? code : Default;

    /// <summary>Traduz um texto (a chave é o texto em português).</summary>
    public static string T(string pt) => T(pt, Current);

    /// <summary>Traduz para um idioma específico (sem mudar o idioma do app).</summary>
    public static string T(string pt, string language)
    {
        if (language == Portuguese) return pt;
        if (!Translations.All.TryGetValue(pt, out var t)) return pt;
        return language == Spanish ? t.Es : t.En;
    }

    /// <summary>Existe tradução em inglês e espanhol para este texto?</summary>
    public static bool HasTranslation(string pt) => Translations.All.ContainsKey(pt);

    /// <summary>Traduz e preenche {0}, {1}...</summary>
    public static string F(string pt, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, T(pt), args);

    /// <summary>Nome do aparelho na tela. Nomes gerados pelo app ("Aparelho 4F2A9C" / "Device 4F2A9C")
    /// aparecem no idioma atual; nomes antigos personalizados ficam como estão.</summary>
    public static string DeviceName(string stored)
    {
        var m = System.Text.RegularExpressions.Regex.Match(stored, "^(?:Aparelho|Device|Equipo) ([0-9A-F]{6})$");
        return m.Success ? F("Aparelho {0}", m.Groups[1].Value) : stored;
    }

    /// <summary>Data e hora no formato do idioma escolhido.</summary>
    public static string FormatDateTime(System.DateTime value) => Current switch
    {
        Portuguese or Spanish => value.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture),
        _ => value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
    };
}
