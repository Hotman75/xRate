using System.Globalization;

namespace xRate.Presentation.Palette;

/// <summary>Signed change in percent as shown in the palette tags ("+1.24", "-0.37", "0.00"; culture decimal separator).</summary>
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
}
