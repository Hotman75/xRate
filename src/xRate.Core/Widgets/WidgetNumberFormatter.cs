using System.Globalization;
using xRate.Core.Charting;
using xRate.Core.Helpers;

namespace xRate.Core.Widgets;

/// <summary>Numbers of the widget cards, in the culture's format.</summary>
internal static class WidgetNumberFormatter
{
    /// <summary>Shown when a value is unknown.</summary>
    public const string Unknown = "—";

    /// <summary>
    /// Converted amount: 4 decimals below 100 ("1,0969"), 2 up to 1,000 ("164,25"), none beyond ("1 525");
    /// more significant digits for very small values (gold: "0,0003857").
    /// </summary>
    public static string Value(double? value, CultureInfo culture)
    {
        if (value is not { } v || !double.IsFinite(v)) return Unknown;
        double abs = Math.Abs(v);
        int decimals = abs >= 1000 ? 0 : abs >= 100 ? 2 : 4;
        return RateFormatter.Format(v, decimals, culture);
    }

    /// <summary>Source amount: no decimals for whole amounts ("1"), otherwise 2 ("12,50").</summary>
    public static string Amount(double amount, CultureInfo culture) =>
        RateFormatter.Format(amount, amount == Math.Floor(amount) ? 0 : 2, culture);

    /// <summary>Change without sign, one decimal, culture's percent pattern ("0,4 %").</summary>
    public static string Percent(double changePercent, CultureInfo culture) =>
        (Math.Abs(changePercent) / 100).ToString("P1", culture);

    /// <summary>"up" / "down" / "flat".</summary>
    public static string Trend(TrendDirection direction) => direction switch
    {
        TrendDirection.Up => "up",
        TrendDirection.Down => "down",
        _ => "flat"
    };

    /// <summary>"▲" / "▼", empty when flat.</summary>
    public static string Arrow(TrendDirection direction) => direction switch
    {
        TrendDirection.Up => "▲",
        TrendDirection.Down => "▼",
        _ => string.Empty
    };

    /// <summary>Adaptive Card color: green up, red down.</summary>
    public static string Color(TrendDirection direction) => direction switch
    {
        TrendDirection.Up => "Good",
        TrendDirection.Down => "Attention",
        _ => "Default"
    };
}
