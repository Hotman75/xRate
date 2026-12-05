using System.Globalization;
using xRate.Core.History;

namespace xRate.Presentation.Palette.Details;

/// <summary>
/// Identity of what a pair's hero image shows: the static banner without a series, otherwise the series' length, last
/// date and last rate. A hero is rendered again only when its stamp changes (new point, refreshed series). Pure.
/// </summary>
public static class PairHeroStamp
{
    /// <summary>Stamp of the static banner (no series, or a series of another pair).</summary>
    public const string Banner = "banner";

    /// <summary>Stamp of <paramref name="series"/>; <see cref="Banner"/> when it is null or has no point.</summary>
    public static string Of(RateSeries? series)
    {
        if (series is not { Points.Count: > 0 } s) return Banner;
        RatePoint last = s.Points[0];
        foreach (RatePoint point in s.Points)
        {
            if (point.Date >= last.Date) last = point;
        }
        return string.Create(
            CultureInfo.InvariantCulture, $"{s.Points.Count}|{last.Date:yyyy-MM-dd}|{last.Rate:R}");
    }

    /// <summary>Date naming the hero file: the last date of <paramref name="series"/>, otherwise <paramref name="today"/>.</summary>
    public static DateOnly DateOf(RateSeries? series, DateOnly today)
    {
        if (series is not { Points.Count: > 0 } s) return today;
        DateOnly last = s.Points[0].Date;
        foreach (RatePoint point in s.Points)
        {
            if (point.Date > last) last = point.Date;
        }
        return last;
    }
}
