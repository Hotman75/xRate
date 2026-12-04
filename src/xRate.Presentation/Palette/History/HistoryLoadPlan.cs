using xRate.Core.History;

namespace xRate.Presentation.Palette.History;

/// <summary>
/// Order of the loads of the extension history page (phase 11 review): instead of one request (and one cache write) per
/// range at once, two sequential chains run side by side.
/// <list type="bullet">
/// <item><see cref="YearChain"/>: <see cref="HistoryRange.Year"/> first, then the shorter ranges (Week, Month, ThreeMonths),
/// served from the history cache the year just filled.</item>
/// <item><see cref="LongChain"/>: the ranges longer than a year, longest first (Max, then FiveYears, a slice of it).</item>
/// </list>
/// Without <see cref="HistoryRange.Year"/> among the ranges: a single chain in the given order. Pure.
/// </summary>
public sealed record HistoryLoadPlan(IReadOnlyList<HistoryRange> YearChain, IReadOnlyList<HistoryRange> LongChain)
{
    /// <summary>Number of ranges to load.</summary>
    public int Count => YearChain.Count + LongChain.Count;

    /// <summary>
    /// Plan of <paramref name="ranges"/>, given shortest first (<see cref="HistoryRowComposer.Ranges"/>). Every range
    /// appears once, duplicates dropped.
    /// </summary>
    public static HistoryLoadPlan Of(IReadOnlyList<HistoryRange> ranges)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        List<HistoryRange> distinct = ranges.Distinct().ToList();

        int year = distinct.IndexOf(HistoryRange.Year);
        if (year < 0) return new HistoryLoadPlan(distinct, []);

        var shortChain = new List<HistoryRange>(year + 1) { HistoryRange.Year };
        shortChain.AddRange(distinct.Take(year));

        var longChain = distinct.Skip(year + 1).ToList();
        longChain.Reverse();

        return new HistoryLoadPlan(shortChain, longChain);
    }
}
