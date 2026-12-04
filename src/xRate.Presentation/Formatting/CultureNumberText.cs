using System.Globalization;
using xRate.Core.Helpers;
using xRate.Presentation.Board;

namespace xRate.Presentation.Formatting;

/// <summary>
/// Number typed in an edit box (custom rate, fee in percent: <c>NumberBox</c> of the app, phase 8 §2.8), in the
/// culture of the numbers:
/// <list type="bullet">
/// <item><see cref="Format"/>: no digit grouping, decimal separator of the culture, up to
/// <see cref="SignificantDigits"/> significant digits (never the 0.001 rounding of the WinUI default formatter, at
/// least the precision of <see cref="AmountFormatter.FormatRate"/>);</item>
/// <item><see cref="Parse"/>: the tolerant reader of the rows (<see cref="NumberParser"/>, rule of
/// <c>NumberNormalizer</c>: "1,5" and "1.5" both read 1.5 in fr-FR, groups, no-break spaces, fullwidth digits), then
/// a simple expression ("2+0.5") like a row amount.</item>
/// </list>
/// A value displayed by <see cref="AmountFormatter"/> (grouped, plain or editable) and pasted back reads the same value.
/// </summary>
public static class CultureNumberText
{
    /// <summary>Significant digits kept by <see cref="Format"/> (a typed value of up to 10 significant digits round-trips exactly; longer values are rounded, which is far below
    /// the precision of a rate or a fee).</summary>
    public const int SignificantDigits = 10;

    /// <summary>
    /// <paramref name="value"/> for an edit box ("0,9241", "-2,5", "1234,5"); empty when not finite.
    /// </summary>
    public static string Format(double value, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (!double.IsFinite(value)) return string.Empty;

        // "G10" rounds to 10 significant digits (1 / 1.0821... is not shown with 17 digits); a typed value is
        // unchanged. The shortest round-trip text of the rounded value is then written in fixed notation.
        double rounded = double.Parse(
            value.ToString("G" + SignificantDigits, CultureInfo.InvariantCulture),
            NumberStyles.Float,
            CultureInfo.InvariantCulture);
        if (rounded == 0) rounded = 0; // no "-0"

        string text = RoundTripAmountFormatter.Format(rounded, culture);
        string negative = culture.NumberFormat.NegativeSign;
        return text.StartsWith('-') && negative.Length == 1 && negative != "-"
            ? negative + text[1..]
            : text;
    }

    /// <summary>Integer for an edit box, without grouping ("-12", "1234").</summary>
    public static string FormatInteger(long value, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return value.ToString("0", culture);
    }

    /// <summary>
    /// Number read from <paramref name="text"/> in <paramref name="culture"/>; null when empty or invalid
    /// (the <c>NumberBox</c> then puts back its previous value).
    /// </summary>
    public static double? Parse(string? text, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (string.IsNullOrWhiteSpace(text)) return null;

        if (NumberParser.Instance.TryParse(text, culture, out double value)) return value;

        // Not a plain number: a simple expression, read like a row amount (within the amount limits).
        return AmountInputEvaluator.EvaluateRow(text, culture) is { } evaluated && double.IsFinite(evaluated)
            ? evaluated
            : null;
    }
}
