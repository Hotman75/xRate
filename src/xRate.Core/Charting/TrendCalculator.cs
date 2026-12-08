using xRate.Core.History;
using xRate.Core.Settings;

namespace xRate.Core.Charting;

/// <summary>Change of a series (badge of the history chart and 7-day change of the favorites).</summary>
public static class TrendCalculator
{
    /// <summary>Changes smaller than 0.01 % (in absolute value) are shown as flat.</summary>
    public const double DefaultFlatTolerancePercent = 0.01;

    /// <summary>Days covered by the one-week sparklines (default trend period; always used by the extension).</summary>
    public const int SparklineDays = 7;

    /// <summary>Change between the first and the last valid point; null with fewer than 2 valid points.</summary>
    public static Trend? Compute(IReadOnlyList<RatePoint> points, double flatTolerancePercent = DefaultFlatTolerancePercent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(flatTolerancePercent);
        var data = SeriesSanitizer.CleanPoints(points);
        return data.Count < 2 ? null : Between(data[0], data[^1], flatTolerancePercent);
    }

    /// <summary>
    /// Change over the last <paramref name="days"/> days: from the latest point on or before (last date - days)
    /// — or the first point when the series is shorter — to the last point. Null with fewer than 2 valid points.
    /// </summary>
    public static Trend? ComputeOverDays(IReadOnlyList<RatePoint> points, int days, double flatTolerancePercent = DefaultFlatTolerancePercent)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(days);
        ArgumentOutOfRangeException.ThrowIfNegative(flatTolerancePercent);
        var data = SeriesSanitizer.CleanPoints(points);
        if (data.Count < 2) return null;
        return FromLimit(data, data[^1].Date.AddDays(-days), flatTolerancePercent);
    }

    /// <summary>
    /// Change over <paramref name="period"/>, as shown next to each favorite: <see cref="ComputeWeek"/> for one week;
    /// otherwise from the latest point on or before (last date - period, in calendar months or years) — or the first
    /// point when the series is shorter — to the last point. Null with fewer than 2 valid points.
    /// </summary>
    public static Trend? ComputeOver(IReadOnlyList<RatePoint> points, TrendPeriod period, double flatTolerancePercent = DefaultFlatTolerancePercent)
    {
        period = period.OrDefault();
        if (period == TrendPeriod.Week) return ComputeWeek(points, flatTolerancePercent);

        ArgumentOutOfRangeException.ThrowIfNegative(flatTolerancePercent);
        var data = SeriesSanitizer.CleanPoints(points);
        if (data.Count < 2) return null;
        return FromLimit(data, period.ToHistoryRange().From(data[^1].Date), flatTolerancePercent);
    }

    /// <summary>From the latest point on or before <paramref name="limit"/> (else the first) to the last; ≥ 2 points.</summary>
    private static Trend FromLimit(List<RatePoint> data, DateOnly limit, double flatTolerancePercent)
    {
        var last = data[^1];
        var from = data[0];
        for (int i = data.Count - 2; i >= 0; i--)
        {
            if (data[i].Date <= limit)
            {
                from = data[i];
                break;
            }
        }
        return Between(from, last, flatTolerancePercent);
    }

    /// <summary>7-day change, as shown next to each favorite with the default trend period (and in the extension).</summary>
    public static Trend? ComputeWeek(IReadOnlyList<RatePoint> points, double flatTolerancePercent = DefaultFlatTolerancePercent) =>
        ComputeOverDays(points, SparklineDays, flatTolerancePercent);

    /// <summary>Direction of a change in percent: Flat when |change| ≤ tolerance.</summary>
    public static TrendDirection DirectionOf(double changePercent, double flatTolerancePercent = DefaultFlatTolerancePercent)
    {
        if (double.IsNaN(changePercent) || Math.Abs(changePercent) <= flatTolerancePercent) return TrendDirection.Flat;
        return changePercent > 0 ? TrendDirection.Up : TrendDirection.Down;
    }

    private static Trend Between(RatePoint from, RatePoint to, double flatTolerancePercent)
    {
        double change = to.Rate - from.Rate;
        double percent = change / from.Rate * 100;
        return new Trend(from, to, change, percent, DirectionOf(percent, flatTolerancePercent));
    }
}
