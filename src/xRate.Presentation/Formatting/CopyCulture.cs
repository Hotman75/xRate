using System.Globalization;
using xRate.Core.Settings;

namespace xRate.Presentation.Formatting;

/// <summary>
/// Culture of the formatted copies (<see cref="CopyTextBuilder"/>, palette "Copy result" / "Copy rate"): the display
/// culture with the decimal separator chosen in the preferences (<see cref="AppPreferences.CopyDecimalSeparator"/>).
/// Only the plain formats (<see cref="AmountFormatter.FormatPlain"/>, <see cref="AmountFormatter.FormatRatePlain"/>)
/// go through it: they never group digits, so a copy holds at most one separator and "1234,56" can never be read as
/// "1234 thousand 56". Display, editing, raw copies (invariant) and the grouped texts (sentence, receipt) keep the
/// display culture.
/// </summary>
public static class CopyCulture
{
    // Never used by the plain formats; replaces a group separator equal to the forced decimal one so that the returned
    // culture stays unambiguous even if a grouped format were used with it by mistake.
    private const string NeutralGroupSeparator = " ";

    /// <summary>
    /// <paramref name="culture"/> itself for <see cref="CopyDecimalSeparator.Automatic"/>, an unknown value, or when its
    /// decimal separator already is the requested one; otherwise a read-only copy whose decimal separator (number,
    /// currency and percent) is "." (<see cref="CopyDecimalSeparator.Period"/>) or "," (<see cref="CopyDecimalSeparator.Comma"/>).
    /// </summary>
    public static CultureInfo Resolve(CultureInfo culture, CopyDecimalSeparator separator)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (SeparatorOf(separator) is not { } decimalSeparator) return culture;

        NumberFormatInfo source = culture.NumberFormat;
        if (source.NumberDecimalSeparator == decimalSeparator && source.NumberGroupSeparator != decimalSeparator) return culture;

        var copy = (CultureInfo)culture.Clone();
        NumberFormatInfo format = copy.NumberFormat;
        format.NumberDecimalSeparator = decimalSeparator;
        format.CurrencyDecimalSeparator = decimalSeparator;
        format.PercentDecimalSeparator = decimalSeparator;
        if (format.NumberGroupSeparator == decimalSeparator) format.NumberGroupSeparator = NeutralGroupSeparator;
        if (format.CurrencyGroupSeparator == decimalSeparator) format.CurrencyGroupSeparator = NeutralGroupSeparator;
        if (format.PercentGroupSeparator == decimalSeparator) format.PercentGroupSeparator = NeutralGroupSeparator;
        return CultureInfo.ReadOnly(copy);
    }

    /// <summary>Forced decimal separator; null for Automatic or an unknown value (the culture's own separator).</summary>
    private static string? SeparatorOf(CopyDecimalSeparator separator) => separator switch
    {
        CopyDecimalSeparator.Period => ".",
        CopyDecimalSeparator.Comma => ",",
        _ => null,
    };
}
