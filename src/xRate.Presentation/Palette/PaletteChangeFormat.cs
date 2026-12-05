using System.Globalization;
using xRate.Core.Charting;

namespace xRate.Presentation.Palette;

/// <summary>Change in percent as shown in the palette tags ("+1.24", "-0.37", "0.00", "▲ 1.24"; culture decimal separator).</summary>
internal static class PaletteChangeFormat
{
    /// <summary>Signed percentage with two decimals; "0.00" for a change rounding to zero (no "-0.00").</summary>
    public static string Percent(double percent, CultureInfo culture)
    {
        culture ??= CultureInfo.InvariantCulture;
        double rounded = Math.Round(percent, 2, MidpointRounding.AwayFromZero);
        if (rounded == 0) rounded = 0; // -0 → 0
        return rounded.ToString("+0.00;-0.00;0.00", culture);
    }

    /// <summary>
    /// Unsigned percentage with two decimals after the arrow of <paramref name="direction"/>: "▲ 1.24", "▼ 0.37";
    /// "0.00" without arrow when flat. The arrow carries the direction, so a colored tag never relies on color alone.
    /// </summary>
    public static string ArrowPercent(double percent, TrendDirection direction, CultureInfo culture)
    {
        culture ??= CultureInfo.InvariantCulture;
        double rounded = Math.Abs(Math.Round(percent, 2, MidpointRounding.AwayFromZero));
        string arrow = direction switch { TrendDirection.Up => "▲", TrendDirection.Down => "▼", _ => string.Empty };
        string number = rounded.ToString("0.00", culture);
        return arrow.Length == 0 ? number : $"{arrow} {number}";
    }
}
