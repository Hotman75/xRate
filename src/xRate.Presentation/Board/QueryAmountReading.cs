using System.Text.RegularExpressions;
using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Board;

/// <summary>
/// Single-currency input whose amount only <see cref="QueryParser"/> reads right: a k/m magnitude ("2k eur",
/// "1.5m usd", "2k") and a leading percentage ("15% of 200 eur", "15%200eur"). The v1 reader
/// (<see cref="InputParser"/>) strips letters and '%' and would read 2 (currency "K") or 15. Every other input keeps
/// its v1 reading ("1.234", "1,234", "1 234" follow the v1 culture rules): the parser reading is used only for these
/// two shapes, when both readers succeed and their amounts differ.
/// </summary>
internal static partial class QueryAmountReading
{
    // Relative tolerance: both readers compute the same expression with doubles ("100/3").
    private const double Tolerance = 1e-9;

    /// <summary>
    /// Source input read from <paramref name="query"/> (sum of the terms, single explicit currency or none) when the
    /// query has a k/m magnitude or a leading percentage and disagrees with the v1 reading <paramref name="v1"/>;
    /// otherwise <paramref name="v1"/> unchanged. The query must not be multi-currency (handled as a
    /// <see cref="BoardQuerySummary"/>).
    /// </summary>
    public static SourceInput Correct(ConversionQuery? query, SourceInput v1)
    {
        if (query is null || v1.Amount is not { } v1Amount || query.Terms.Count == 0) return v1;
        if (!OnlyParserReads(query.Expression)) return v1;

        double total = 0;
        CurrencyCode? currency = null;
        foreach (ConversionTerm term in query.Terms)
        {
            total += term.Amount;
            if (term.Currency is { IsEmpty: false } code)
            {
                if (currency is { } known && known != code) return v1; // multi-currency: not a simple input
                currency = code;
            }
        }

        if (AreClose(total, v1Amount)) return v1;
        if (!AmountLimits.IsWithinLimit(total)) return new SourceInput(null, BoardInputError.AmountTooHigh, null);
        return new SourceInput(total, BoardInputError.None, currency?.Value);
    }

    /// <summary>True for a text with a k/m magnitude after a number ("2k", "1.5 m usd") or a leading percentage ("15% of").</summary>
    internal static bool OnlyParserReads(string? text) =>
        !string.IsNullOrEmpty(text) && (MagnitudePattern().IsMatch(text) || LeadingPercentPattern().IsMatch(text));

    private static bool AreClose(double a, double b) =>
        a == b || Math.Abs(a - b) <= Tolerance * Math.Max(Math.Abs(a), Math.Abs(b));

    /// <summary>A number followed by k or m (optionally after a space), not followed by another letter.</summary>
    [GeneratedRegex(@"\d\s?[kKmM](?!\p{L})")]
    private static partial Regex MagnitudePattern();

    /// <summary>A number then '%' at the start of the text.</summary>
    [GeneratedRegex(@"^\s*\d[\d.,' ]*\s?%")]
    private static partial Regex LeadingPercentPattern();
}
