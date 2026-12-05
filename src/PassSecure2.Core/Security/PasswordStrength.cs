using PassSecure2.Core.Localization;
namespace PassSecure2.Core.Security;

/// <summary>
/// Medidor de força e avisos da senha. NÃO bloqueia nada: só orienta.
/// O bloqueio continua em <see cref="PasswordPolicy"/>; a regra das palavras não muda.
/// A estimativa é conservadora: letras minúsculas podem ser palavras comuns, então valem pouco.
/// </summary>
public static class PasswordStrength
{
    public enum Level { Fraca = 0, Razoavel = 1, Forte = 2, MuitoForte = 3 }

    public sealed record Result(Level Level, string Label, double Bits, IReadOnlyList<string> Warnings);

    private const double DateBits = 15.2; // ~36.500 datas possíveis (100 anos)

    public static Result Evaluate(string password)
    {
        password ??= "";
        var warnings = new List<string>();
        var digits = new string(password.Where(char.IsAsciiDigit).ToArray());

        double bits = 0;
        int letters = 0, upper = 0;
        foreach (var c in password)
        {
            if (char.IsAsciiLetter(c)) { letters++; if (char.IsAsciiLetterUpper(c)) upper++; }
            else if (char.IsAsciiDigit(c)) bits += 3.32;
            else if (c == ' ') bits += 1;
            else bits += 5;
        }
        bool mixedCase = upper > 0 && upper < letters;
        bits += letters * (mixedCase ? 4.0 : 3.0);

        if (LooksLikeDate(password, digits, out int dateDigits))
        {
            bits -= Math.Max(0, dateDigits * 3.32 - DateBits);
            warnings.Add(L.T("Os números parecem uma data (aniversário, ano). É o primeiro palpite de quem conhece você."));
        }
        if (HasRepeatedBlock(digits))
        {
            bits -= 8;
            warnings.Add(L.T("Os números repetem um padrão (121212, 123123). Use números sem relação."));
        }
        bits = Math.Max(0, bits);
        var level = bits switch { < 50 => Level.Fraca, < 70 => Level.Razoavel, < 90 => Level.Forte, _ => Level.MuitoForte };
        if (level == Level.Fraca)
            warnings.Add(L.T("Evite nomes e palavras ligadas a você. Uma senha mais longa, com maiúsculas ou símbolos, fica mais forte."));
        var label = level switch
        {
            Level.Fraca => L.T("Fraca"), Level.Razoavel => L.T("Razoável"), Level.Forte => L.T("Forte"), _ => L.T("Muito forte")
        };
        return new Result(level, label, bits, warnings);
    }

    /// <summary>Datas: DDMMAA, MMDDAA, AAMMDD, DDMMAAAA, AAAAMMDD ou um bloco de 4 números que é um ano (1930–2039),
    /// num bloco de números seguidos ou nos números da senha juntos.</summary>
    private static bool LooksLikeDate(string password, string allDigits, out int length)
    {
        var groups = new List<string> { allDigits };
        var cur = "";
        foreach (var c in password + " ")
        {
            if (char.IsAsciiDigit(c)) cur += c;
            else { if (cur.Length >= 4) groups.Add(cur); cur = ""; }
        }
        foreach (var g in groups)
        {
            for (int i = 0; i + 8 <= g.Length; i++)
            {
                var s = g.Substring(i, 8);
                if (Valid(D(s, 0), D(s, 2), D4(s, 4)) || Valid(D(s, 6), D(s, 4), D4(s, 0)) || Valid(D(s, 2), D(s, 0), D4(s, 4)))
                { length = 8; return true; }
            }
            for (int i = 0; i + 6 <= g.Length; i++)
            {
                var s = g.Substring(i, 6);
                if (Valid(D(s, 0), D(s, 2), 2000) || Valid(D(s, 2), D(s, 0), 2000) || Valid(D(s, 4), D(s, 2), 2000))
                { length = 6; return true; }
            }
            if (g.Length == 4 && D4(g, 0) is >= 1930 and <= 2039) { length = 4; return true; }
        }
        length = 0;
        return false;

        static int D(string s, int i) => (s[i] - '0') * 10 + (s[i + 1] - '0');
        static int D4(string s, int i) => D(s, i) * 100 + D(s, i + 2);
        static bool Valid(int day, int month, int year) =>
            year is >= 1900 and <= 2099 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month);
    }

    /// <summary>Números formados por um bloco curto repetido: 121212, 123123, 4545.</summary>
    private static bool HasRepeatedBlock(string digits)
    {
        if (digits.Length < 4) return false;
        for (int size = 1; size <= digits.Length / 2; size++)
        {
            if (digits.Length % size != 0) continue;
            var block = digits[..size];
            if (string.Concat(Enumerable.Repeat(block, digits.Length / size)) == digits) return true;
        }
        return false;
    }
}
