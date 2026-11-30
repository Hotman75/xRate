using System.Globalization;
using xRate.Core.Charting;

namespace xRate.Presentation.Formatting;

/// <summary>7-day change of a favorite row ("0,4 %" + direction), in the culture's format.</summary>
public static class ChangeFormatter
{
    /// <summary>Change without sign, one decimal, culture's percent pattern ("0,4 %"); empty when unknown.</summary>
    public static string Format(double? changePercent, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (changePercent is not { } c || !double.IsFinite(c)) return string.Empty;
        return (Math.Abs(c) / 100).ToString("P1", culture);
    }

    /// <summary>Direction shown by the ▲▼ badge (Flat within the trend tolerance, or when unknown).</summary>
    public static TrendDirection DirectionOf(double? changePercent) =>
        changePercent is { } c && double.IsFinite(c) ? TrendCalculator.DirectionOf(c) : TrendDirection.Flat;
}
