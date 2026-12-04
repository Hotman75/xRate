using xRate.Core.Settings;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Currencies of the board offered to the Compare chart (docs/v2/RETOURS-TESTS.md §1.2): every row shown (temporary
/// currencies, then favorites), in list order, source excluded. Shared by the chart and the favorites list.
/// </summary>
internal static class CompareCandidates
{
    /// <summary>Candidates of <paramref name="state"/>, in list order, source excluded.</summary>
    public static IReadOnlyList<CompareCandidate> Of(BoardState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var candidates = new List<CompareCandidate>(state.Quotes.Count);
        foreach (var quote in state.Quotes)
        {
            if (quote.Currency.Code != state.Source) candidates.Add(new CompareCandidate(quote.Currency.Code.Value, quote.IsTemporary));
        }
        return candidates;
    }
}
