using xRate.Core.Services;

namespace xRate.Core.Currencies;

/// <summary>
/// Typo tolerance on currency codes and names, behind <see cref="CurrencyAliases.TryCorrectTypo"/>.
/// Only used for words that are not known as typed, so that a valid code or name is never "corrected".
/// </summary>
/// <remarks>
/// <para>Rules, chosen to avoid false positives:</para>
/// <list type="bullet">
/// <item>Words shorter than 3 letters are never corrected.</item>
/// <item>Codes (3 to 5 letters): only one swap of two adjacent letters ("uds" → USD, "gpb" → GBP, "uscd" → USDC).
/// A substitution is not tried: almost every 3-letter word is one letter away from some code ("xyz" → XTZ).</item>
/// <item>Names: one edit (insertion, deletion, substitution or adjacent swap) when both the word and the name have
/// 5+ letters ("dollr" → dollar, "bitcoim" → bitcoin); one adjacent swap for shorter names ("eruo" → euro).</item>
/// <item>The result must be unique: every match must give the same currency. A word one edit away from an
/// ambiguous word ("pesso") or from a connector is not corrected.</item>
/// </list>
/// </remarks>
internal static class CurrencyTypoMatcher
{
    private const int MinLength = 3;
    private const int FullEditMinLength = 5;

    private static readonly KeyValuePair<string, CurrencyCode>[] NameKeys = CurrencyAliases.SingleWordNames.ToArray();

    public static bool TryCorrect(string? word, out CurrencyCode code, out string suggestion)
    {
        code = default;
        suggestion = string.Empty;
        if (string.IsNullOrWhiteSpace(word)) return false;

        string trimmed = word.Trim();
        string normalized = CurrencyAliases.NormalizeWord(trimmed);
        string key = CurrencyAliases.NameKey(trimmed);
        if (normalized.Length < MinLength || key.Contains(' ', StringComparison.Ordinal)) return false;
        if (IsKnown(trimmed)) return false;
        if (IsBlocked(normalized, key)) return false;

        CurrencyCode? found = null;
        string? foundSuggestion = null;

        foreach (string swapped in CodeSwaps(normalized))
        {
            string candidate = swapped.ToUpperInvariant();
            if (!CurrencyService.IsValidCurrencyCode(candidate)) continue;
            if (!Accept(CurrencyCode.Parse(candidate), candidate, ref found, ref foundSuggestion)) return false;
        }

        foreach (var (name, currency) in NameKeys)
        {
            if (!IsClose(key, name)) continue;
            if (!Accept(currency, name, ref found, ref foundSuggestion)) return false;
        }

        if (found is not { } result) return false;
        code = result;
        suggestion = foundSuggestion!;
        return true;
    }

    /// <summary>Records a match; false when it contradicts a previous one (ambiguous correction).</summary>
    private static bool Accept(CurrencyCode currency, string text, ref CurrencyCode? found, ref string? suggestion)
    {
        if (found is { } previous && previous != currency) return false;
        if (found is null)
        {
            found = currency;
            suggestion = text;
        }
        return true;
    }

    private static bool IsKnown(string word) =>
        CurrencyService.IsValidCurrencyCode(word)
        || CurrencyAliases.TryGetCode(word, out _)
        || CurrencyAliases.IsAmbiguous(word)
        || CurrencyAliases.IsConnector(word)
        || CurrencyAliases.TryGetSymbol(word, out _);

    /// <summary>True when the word is one edit away from an ambiguous word or a connector.</summary>
    private static bool IsBlocked(string normalized, string key)
    {
        foreach (string ambiguous in CurrencyAliases.AmbiguousKeys)
        {
            if (IsClose(key, ambiguous)) return true;
        }
        foreach (string connector in CurrencyAliases.ConnectorKeys)
        {
            if (connector.Length >= MinLength && IsClose(normalized, connector)) return true;
        }
        return false;
    }

    private static bool IsClose(string typed, string name) =>
        name.Length >= MinLength
        && (Math.Min(typed.Length, name.Length) >= FullEditMinLength
            ? EditDistance.IsOneEdit(typed, name)
            : EditDistance.IsAdjacentSwap(typed, name));

    /// <summary>Adjacent swaps of a word of 3 to 5 ASCII letters ("uds" → "dus", "usd").</summary>
    private static IEnumerable<string> CodeSwaps(string word)
    {
        if (word.Length is < 3 or > 5 || !word.All(char.IsAsciiLetter)) yield break;
        char[] letters = word.ToCharArray();
        for (int i = 0; i + 1 < letters.Length; i++)
        {
            if (letters[i] == letters[i + 1]) continue;
            (letters[i], letters[i + 1]) = (letters[i + 1], letters[i]);
            yield return new string(letters);
            (letters[i], letters[i + 1]) = (letters[i + 1], letters[i]);
        }
    }
}
