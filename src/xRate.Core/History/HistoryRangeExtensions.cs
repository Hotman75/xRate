using xRate.Core.Parsing;
using xRate.Core.Rates;

namespace xRate.Core.History;

public static class HistoryRangeExtensions
{
    /// <summary>
    /// First date of the range ending on <paramref name="today"/>. <see cref="HistoryRange.Max"/> starts at
    /// <see cref="QueryDateParser.MinDate"/> (first rates of the sources, 1999-01-04).
    /// </summary>
    public static DateOnly From(this HistoryRange range, DateOnly today) => range switch
    {
        HistoryRange.Week => today.AddDays(-7),
        HistoryRange.Month => today.AddMonths(-1),
        HistoryRange.ThreeMonths => today.AddMonths(-3),
        HistoryRange.Year => today.AddYears(-1),
        HistoryRange.FiveYears => today.AddYears(-5),
        HistoryRange.Max => QueryDateParser.MinDate,
        _ => throw new ArgumentOutOfRangeException(nameof(range), range, null)
    };

    /// <summary>Series granularity for the range: monthly for 5 years and Max, daily otherwise (unknown value: daily).</summary>
    public static SeriesGrouping Grouping(this HistoryRange range) => range switch
    {
        HistoryRange.Week or HistoryRange.Month or HistoryRange.ThreeMonths or HistoryRange.Year => SeriesGrouping.Day,
        HistoryRange.FiveYears or HistoryRange.Max => SeriesGrouping.Month,
        _ => SeriesGrouping.Day
    };
}
