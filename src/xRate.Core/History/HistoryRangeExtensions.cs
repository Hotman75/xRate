using xRate.Core.Rates;

namespace xRate.Core.History;

public static class HistoryRangeExtensions
{
    /// <summary>First date of the range ending on <paramref name="today"/>.</summary>
    public static DateOnly From(this HistoryRange range, DateOnly today) => range switch
    {
        HistoryRange.Week => today.AddDays(-7),
        HistoryRange.Month => today.AddMonths(-1),
        HistoryRange.Year => today.AddYears(-1),
        HistoryRange.FiveYears => today.AddYears(-5),
        _ => throw new ArgumentOutOfRangeException(nameof(range), range, null)
    };

    /// <summary>Series granularity for the range: monthly for 5 years, daily otherwise.</summary>
    public static SeriesGrouping Grouping(this HistoryRange range) =>
        range == HistoryRange.FiveYears ? SeriesGrouping.Month : SeriesGrouping.Day;
}
