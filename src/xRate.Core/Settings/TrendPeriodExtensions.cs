using xRate.Core.History;

namespace xRate.Core.Settings;

public static class TrendPeriodExtensions
{
    /// <summary>History range with the same span (daily points): 1W, 1M, 3M, 1Y; an unknown value reads as 1W.</summary>
    public static HistoryRange ToHistoryRange(this TrendPeriod period) => period switch
    {
        TrendPeriod.Month => HistoryRange.Month,
        TrendPeriod.ThreeMonths => HistoryRange.ThreeMonths,
        TrendPeriod.Year => HistoryRange.Year,
        _ => HistoryRange.Week
    };

    /// <summary><paramref name="period"/> when defined, otherwise <see cref="TrendPeriod.Week"/>.</summary>
    public static TrendPeriod OrDefault(this TrendPeriod period) => Enum.IsDefined(period) ? period : TrendPeriod.Week;
}
