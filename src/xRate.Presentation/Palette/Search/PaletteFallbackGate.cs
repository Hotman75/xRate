using System.Globalization;

namespace xRate.Presentation.Palette.Search;

/// <summary>
/// Cheap pre-check of the Command Palette root search before the conversion fallback looks at it (called on every
/// keystroke, for every query typed in the palette): no disk access, no allocation. A query passes only if it may be a
/// conversion with an amount: at least one digit or currency symbol, a currency hint (letter or symbol), a reasonable
/// length, at most one "=" (bank markup) and none of the characters the query grammar never uses (paths, URLs,
/// commands). The interpreter then decides (explicit currency required).
/// </summary>
public static class PaletteFallbackGate
{
    /// <summary>Longest query considered (a conversion with several terms stays far below).</summary>
    public const int MaxLength = 120;

    /// <summary>True when <paramref name="query"/> may be a conversion worth interpreting.</summary>
    public static bool MayBeConversion(string? query)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length > MaxLength) return false;

        bool hasAmountHint = false;
        bool hasCurrencyHint = false;
        bool hasEquals = false;
        foreach (char c in query)
        {
            if (char.IsDigit(c))
            {
                hasAmountHint = true;
            }
            else if (char.GetUnicodeCategory(c) == UnicodeCategory.CurrencySymbol)
            {
                hasAmountHint = true;
                hasCurrencyHint = true;
            }
            else if (char.IsLetter(c))
            {
                hasCurrencyHint = true;
            }
            else if (c == '=')
            {
                // Bank markup "112 eur = 120 usd": one "=" only, as BankMarkupReader requires.
                if (hasEquals) return false;
                hasEquals = true;
            }
            else if (IsNeverInQuery(c))
            {
                return false;
            }
        }

        return hasAmountHint && hasCurrencyHint;
    }

    /// <summary>Characters of paths, URLs and commands that no conversion query contains.</summary>
    private static bool IsNeverInQuery(char c) => c is '\\' or ':' or '@' or '#' or '"' or '<' or '>' or '|' or '?' or '!'
        or '&' or '{' or '}' or '[' or ']' or '~' or '`';
}
