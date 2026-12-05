using PassSecure2.Core.Localization;
namespace PassSecure2.Core.Security;

/// <summary>
/// Senha: no mínimo 18 caracteres, com pelo menos 12 letras e 6 números, em qualquer ordem.
/// Pode ser bem mais longa e ter símbolos e espaços (uma frase inteira, por exemplo).
/// Senhas óbvias são recusadas: sequências (12345, abcde, qwert), o mesmo caractere repetido e
/// pouca variedade de caracteres.
/// A regra das palavras de recuperação usa as 12 PRIMEIRAS letras (uma palavra para cada) e os
/// 6 PRIMEIROS números da senha, na ordem em que aparecem.
/// </summary>
public static class PasswordPolicy
{
    public const int LetterCount = 12;
    public const int DigitCount = 6;
    public const int MinLength = LetterCount + DigitCount;
    public const int MaxLength = 64;
    public const int Length = MinLength; // nome antigo, mantido para quem já usava
    public const string Example = "casazulverde739461";

    private const int MinDistinct = 6;
    private const int RunLength = 5;
    private static readonly string[] KeyboardRows = ["qwertyuiop", "asdfghjkl", "zxcvbnm"];

    private static bool IsRuleLetter(char c) => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z');
    private static bool IsRuleDigit(char c) => c is >= '0' and <= '9';

    /// <returns>null se a senha é válida; senão a mensagem de erro.</returns>
    public static string? Validate(string password, string confirmation)
    {
        if (string.IsNullOrEmpty(password)) return L.T("Digite uma senha.");
        var error = FormatError(password) ?? WeaknessError(password);
        if (error != null) return error;
        if (password != confirmation) return L.T("As senhas não conferem.");
        return null;
    }

    private static string? FormatError(string password)
    {
        if (password.Length > MaxLength) return L.F("A senha pode ter no máximo {0} caracteres.", MaxLength);
        if (password.Any(char.IsControl)) return L.T("A senha tem um caractere inválido.");
        if (password.Length < MinLength || password.Count(IsRuleLetter) < LetterCount || password.Count(IsRuleDigit) < DigitCount)
            return L.F("A senha precisa de pelo menos {0} caracteres, com no mínimo {1} letras (sem acento) e {2} números. Pode ser mais longa e ter símbolos e espaços.",
                       MinLength, LetterCount, DigitCount);
        return null;
    }

    /// <summary>Recusa as senhas que um atacante testa primeiro.</summary>
    private static string? WeaknessError(string password)
    {
        var lower = password.ToLowerInvariant();
        var message = L.T("Senha fácil de adivinhar: evite sequências (12345, abcde, qwert) e caracteres repetidos.");
        if (lower.Distinct().Count() < MinDistinct) return message;
        if (HasRun(lower)) return message;
        foreach (var row in KeyboardRows)
            for (int i = 0; i + RunLength <= row.Length; i++)
            {
                var piece = row.Substring(i, RunLength);
                if (lower.Contains(piece) || lower.Contains(new string(piece.Reverse().ToArray()))) return message;
            }
        return null;
    }

    /// <summary>Há 5 caracteres seguidos iguais, ou em ordem crescente/decrescente (12345, edcba)?</summary>
    private static bool HasRun(string text)
    {
        int same = 1, up = 1, down = 1;
        for (int i = 1; i < text.Length; i++)
        {
            bool alnum = char.IsAsciiLetterOrDigit(text[i]) && char.IsAsciiLetterOrDigit(text[i - 1]);
            same = text[i] == text[i - 1] ? same + 1 : 1;
            up = alnum && text[i] == text[i - 1] + 1 ? up + 1 : 1;
            down = alnum && text[i] == text[i - 1] - 1 ? down + 1 : 1;
            if (same >= RunLength || up >= RunLength || down >= RunLength) return true;
        }
        return false;
    }

    /// <summary>A senha tem o formato atual (quantidade mínima de letras e números)? Não avalia a força.</summary>
    public static bool MeetsFormat(string password) => FormatError(password) == null;

    /// <summary>As 12 primeiras letras e os 6 primeiros números da senha (entrada da regra das palavras).
    /// Não avalia a força: senhas criadas antes desta regra continuam abrindo e trocando de chave.</summary>
    public static (string Letters, int Number) Split(string password)
    {
        if (FormatError(password) != null)
            throw new ArgumentException(L.F("Senha fora do formato: mínimo de {0} letras e {1} números.", LetterCount, DigitCount));
        var letters = new string(password.Where(IsRuleLetter).Take(LetterCount).ToArray());
        var digits = new string(password.Where(IsRuleDigit).Take(DigitCount).ToArray());
        return (letters, int.Parse(digits));
    }
}
