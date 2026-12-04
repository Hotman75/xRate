using xRate.Core.History;

namespace xRate.Core.Charting;

/// <summary>Change of a series (badge of the history chart and 7-day change of the favorites).</summary>
public static class TrendCalculator
{
    /// <summary>Changes smaller than 0.01 % (in absolute value) are shown as flat.</summary>
    public const double DefaultFlatTolerancePercent = 0.01;

    /// <summary>Days covered by the sparklines.</summary>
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

        var last = data[^1];
        var limit = last.Date.AddDays(-days);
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

    /// <summary>7-day change, as shown next to each favorite.</summary>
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
