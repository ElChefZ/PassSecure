using System.Security.Cryptography;

namespace PassSecure2.Core.Rules;

/// <summary>
/// Regra do usuário para gerar as palavras de recuperação:
///   para cada uma das 12 primeiras letras da senha (os "6 números" são os 6 primeiros números dela):
///     valor = (quantidade dessa letra em toda a lista) × (os 6 números da senha) + aleatório(1..tamanho da lista)
///     palavra = lista[valor mod tamanho da lista]
/// São 12 palavras. Como o sorteio cobre a lista inteira, cada palavra sai com a mesma chance.
/// O valor calculado NUNCA é exposto: não vai para log, arquivo, tela nem exceção.
/// O número aleatório também não é guardado; as palavras são mostradas uma única vez.
/// </summary>
public static class RecoveryPhraseGenerator
{
    public const int RandomMin = 1; // o máximo é o tamanho da lista (o sorteio alcança todas as palavras)

    public static string[] Generate(string password)
    {
        var (letters, number) = Security.PasswordPolicy.Split(password);
        var words = WordList.Words;
        var result = new string[letters.Length];

        for (int i = 0; i < letters.Length; i++)
        {
            long value = (long)WordList.CountLetter(letters[i]) * number
                         + RandomNumberGenerator.GetInt32(RandomMin, words.Count + 1);
            result[i] = words[(int)(value % words.Count)];
            value = 0;
        }
        return result;
    }

    /// <summary>Padroniza o que o usuário digita: minúsculas, espaço simples entre palavras.</summary>
    public static string Normalize(string phrase) =>
        string.Join(' ', phrase.ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
