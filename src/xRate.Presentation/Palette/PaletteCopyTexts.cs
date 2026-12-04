using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Palette;

/// <summary>
/// Texts put on the clipboard by the copy actions (formatted result, with code, rate, raw invariant value).
/// Culture formats have no digit grouping and the v1 decimals (2 for amounts, 4 for rates, more below 1);
/// <see cref="Raw"/> is the v1 copy (<see cref="RateFormatter.FormatRaw"/>). Empty when the value is not finite.
/// </summary>
public static class PaletteCopyTexts
{
    /// <summary>Decimals of a v1 amount copy ("91.17").</summary>
    public const int AmountDecimals = 2;

    /// <summary>Decimals of a v1 rate copy ("0.9117").</summary>
    public const int RateDecimals = AmountFormatter.RateDecimals;

    /// <summary>Result formatted for <paramref name="culture"/>.</summary>
    public static string Result(double value, CultureInfo culture) =>
        CopyTextBuilder.Amount(value, culture) ?? string.Empty;

    /// <summary>Result formatted for <paramref name="culture"/> followed by <paramref name="code"/>.</summary>
    public static string ResultWithCode(double value, CurrencyCode code, CultureInfo culture) =>
        CopyTextBuilder.AmountWithCode(value, code, culture) ?? string.Empty;

    /// <summary>Rate formatted for <paramref name="culture"/>.</summary>
    public static string Rate(double value, CultureInfo culture) =>
        CopyTextBuilder.Rate(value, culture) ?? string.Empty;

    /// <summary>Raw invariant value (no grouping), at least <paramref name="minDecimals"/> decimals.</summary>
    public static string Raw(double value, int minDecimals) =>
        double.IsFinite(value) ? RateFormatter.FormatRaw(value, minDecimals) : string.Empty;
}
