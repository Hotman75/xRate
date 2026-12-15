using xRate.Core.Board;
using xRate.Core.Currencies;

namespace xRate.Presentation.Board;

/// <summary>Immutable state of the conversion board.</summary>
/// <param name="Source">Devise source.</param>
/// <param name="SourceText">Text typed for the source amount.</param>
/// <param name="Amount">Interpreted source amount; null if the input is invalid.</param>
/// <param name="Driver">What drives the amount (source or pinned row).</param>
/// <param name="Quotes">Rows: temporary currencies first (most recent first), then the favorites.</param>
/// <param name="Selected">Selected currency (detail, curve); null if none.</param>
/// <param name="Error">Error message to display; null if none.</param>
/// <param name="ErrorKind">Cause of <paramref name="Error"/>; <see cref="BoardInputError.None"/> without error.</param>
public sealed record BoardState(
    CurrencyCode Source,
    string SourceText,
    double? Amount,
    AmountDriver Driver,
    IReadOnlyList<FavoriteQuote> Quotes,
    CurrencyCode? Selected,
    string? Error,
    BoardInputError ErrorKind = BoardInputError.None)
{
    /// <summary>Rates context (fees, past date); <see cref="BoardRateContext.None"/> by default.</summary>
    public BoardRateContext Context { get; init; } = BoardRateContext.None;

    /// <summary>Multi-currency total typed in the source amount; null for a simple input.</summary>
    public BoardQuerySummary? Query { get; init; }

    /// <summary>True when <see cref="Amount"/> was computed from the typed text ("120+35*2", "2k"), not just typed.</summary>
    public bool IsComputed { get; init; }

    /// <summary>
    /// True when a target typed in the source text could not be shown: temporary currencies full
    /// Cleared when the typed target changes or a temporary currency leaves.
    /// </summary>
    public bool TemporaryLimitReached { get; init; }

    /// <summary>Number of favorite rows in <see cref="Quotes"/> (temporary currencies excluded).</summary>
    public int FavoriteCount => Quotes.Count - TemporaryCount;

    /// <summary>Number of temporary rows in <see cref="Quotes"/> (<see cref="FavoriteQuote.IsTemporary"/>).</summary>
    public int TemporaryCount
    {
        get
        {
            int count = 0;
            foreach (var quote in Quotes)
            {
                if (quote.IsTemporary) count++;
            }
            return count;
        }
    }
}
