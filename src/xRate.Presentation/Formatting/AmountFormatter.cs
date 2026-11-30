using System.Globalization;
using xRate.Core.Helpers;

namespace xRate.Presentation.Formatting;

/// <summary>
/// Amounts and rates in the culture's format, without useless decimals:
/// 2 decimals for ordinary amounts ("1 371,13"), none from <see cref="WholeAmountThreshold"/>
/// ("2 142 851"), about 4 significant digits below 1 ("0,4821", "0,00002134").
/// </summary>
public static class AmountFormatter
{
    /// <summary>Shown when a value is unknown (no rate, invalid input).</summary>
    public const string Unknown = "—";

    /// <summary>Absolute amount from which decimals are dropped.</summary>
    public const double WholeAmountThreshold = 100_000;

    /// <summary>Minimum decimals of a rate (v1.1: "1 EUR = 1.0969 USD").</summary>
    public const int RateDecimals = 4;

    private const int AmountDecimals = 2;

    /// <summary>Minimum number of decimals for <paramref name="amount"/> (more may be added below 1).</summary>
    public static int MinDecimalsFor(double amount) =>
        Math.Abs(amount) >= WholeAmountThreshold ? 0 : AmountDecimals;

    /// <summary>Display amount with digit grouping ("1 371,13"); <see cref="Unknown"/> when null or not finite.</summary>
    public static string Format(double? amount, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (amount is not { } v || !double.IsFinite(v)) return Unknown;
        return RateFormatter.Format(v, MinDecimalsFor(v), culture);
    }

    /// <summary>
    /// Amount with digit grouping and without trailing zeros ("100", "1 371,13", "12,5"): announcements.
    /// <see cref="Unknown"/> when null or not finite.
    /// </summary>
    public static string FormatCompact(double? amount, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (amount is not { } v || !double.IsFinite(v)) return Unknown;
        int decimals = RateFormatter.GetDecimals(v, MinDecimalsFor(v));
        if (decimals == 0) return v.ToString("N0", culture);
        return v.ToString("#,##0." + new string('#', decimals), culture);
    }

    /// <summary>
    /// Amount without digit grouping, same decimals as <see cref="Format"/> ("1371,13"): copy to the clipboard.
    /// Null when unknown.
    /// </summary>
    public static string? FormatPlain(double? amount, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (amount is not { } v || !double.IsFinite(v)) return null;
        return Plain(v, MinDecimalsFor(v), culture);
    }

    /// <summary>
    /// Amount put in a text box when editing starts: no grouping, trailing zeros removed
    /// ("100" rather than "100,00", "1371,13"). Empty when unknown.
    /// </summary>
    public static string FormatEditable(double? amount, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (amount is not { } v || !double.IsFinite(v)) return string.Empty;
        int decimals = RateFormatter.GetDecimals(v, MinDecimalsFor(v));
        if (decimals == 0) return v.ToString("F0", culture);
        return v.ToString("0." + new string('#', decimals), culture);
    }

    /// <summary>Display rate with digit grouping ("1,0969"); <see cref="Unknown"/> when null or not finite.</summary>
    public static string FormatRate(double? rate, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (rate is not { } r || !double.IsFinite(r)) return Unknown;
        return RateFormatter.Format(r, RateDecimals, culture);
    }

    /// <summary>Rate without digit grouping ("1,0969"): copy to the clipboard. Null when unknown.</summary>
    public static string? FormatRatePlain(double? rate, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (rate is not { } r || !double.IsFinite(r)) return null;
        return Plain(r, RateDecimals, culture);
    }

    // Standard "F" format when no extra decimal is needed (full precision on very large values,
    // custom formats stop at 15 significant digits); otherwise optional decimals beyond the minimum.
    private static string Plain(double value, int minDecimals, CultureInfo culture)
    {
        int decimals = RateFormatter.GetDecimals(value, minDecimals);
        if (decimals <= minDecimals) return value.ToString("F" + minDecimals, culture);
        string pattern = "0." + new string('0', minDecimals) + new string('#', decimals - minDecimals);
        return value.ToString(pattern, culture);
    }
}
