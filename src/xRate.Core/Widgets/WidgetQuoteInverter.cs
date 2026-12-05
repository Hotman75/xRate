using xRate.Core.Board;
using xRate.Core.History;

namespace xRate.Core.Widgets;

/// <summary>
/// Favorite seen the other way ("Swap" of the small card): 1 favorite = 1 / rate source, 7-day change of the inverse
/// rate, sparkline of the inverse series. Unknown or non-positive values stay unknown. Pure.
/// </summary>
internal static class WidgetQuoteInverter
{
    public static FavoriteQuote Invert(FavoriteQuote quote)
    {
        ArgumentNullException.ThrowIfNull(quote);
        double? rate = Inverse(quote.Rate);
        return quote with
        {
            Amount = rate,
            Rate = rate,
            MarketRate = Inverse(quote.MarketRate),
            ChangePercent7d = InverseChange(quote.ChangePercent7d),
            Sparkline = InverseSeries(quote.Sparkline),
        };
    }

    /// <summary>1 / <paramref name="value"/>; null when unknown, not finite or not positive.</summary>
    internal static double? Inverse(double? value) =>
        value is { } v && double.IsFinite(v) && v > 0 && double.IsFinite(1 / v) ? 1 / v : null;

    /// <summary>Change of 1 / x when x changed by <paramref name="percent"/> %: 100 / (100 + p) − 1, in %.</summary>
    internal static double? InverseChange(double? percent)
    {
        if (percent is not { } p || !double.IsFinite(p) || p <= -100) return null;
        double inverse = (100.0 / (100.0 + p) - 1.0) * 100.0;
        // Avoid "-0 %" for an unchanged rate.
        return inverse == 0 ? 0 : inverse;
    }

    private static RateSeries? InverseSeries(RateSeries? series)
    {
        if (series is null) return null;
        var points = new List<RatePoint>(series.Points.Count);
        foreach (var point in series.Points)
        {
            if (Inverse(point.Rate) is { } inverse) points.Add(point with { Rate = inverse });
        }
        return series with { Base = series.Quote, Quote = series.Base, Points = points };
    }
}
