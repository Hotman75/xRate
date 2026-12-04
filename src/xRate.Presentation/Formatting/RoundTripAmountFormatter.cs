using System.Globalization;

namespace xRate.Presentation.Formatting;

/// <summary>
/// Exact amount text, re-read identically by the row evaluator (<c>AmountInputEvaluator.EvaluateRow</c>):
/// shortest round-trip digits ("R"), always in fixed notation (the evaluator does not read "1E-05"),
/// without digit grouping, with the decimal separator of the culture.
/// </summary>
public static class RoundTripAmountFormatter
{
    /// <summary>Formats <paramref name="amount"/> (finite) for <paramref name="culture"/>: "17.5", "0,00001".</summary>
    public static string Format(double amount, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (!double.IsFinite(amount)) throw new ArgumentOutOfRangeException(nameof(amount), "Amount must be finite.");

        string text = ExpandExponent(amount.ToString("R", CultureInfo.InvariantCulture));
        string separator = culture.NumberFormat.NumberDecimalSeparator;
        return separator == "." ? text : text.Replace(".", separator, StringComparison.Ordinal);
    }

    /// <summary>"1.5E-05" → "0.000015", "1E+20" → "100000000000000000000"; unchanged without exponent.</summary>
    private static string ExpandExponent(string text)
    {
        int e = text.IndexOfAny(['E', 'e']);
        if (e < 0) return text;

        bool negative = text[0] == '-';
        int start = negative ? 1 : 0;
        string mantissa = text[start..e];
        int exponent = int.Parse(text.AsSpan(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

        int dot = mantissa.IndexOf('.');
        string digits = dot < 0 ? mantissa : mantissa.Remove(dot, 1);
        int point = (dot < 0 ? mantissa.Length : dot) + exponent;

        string result;
        if (point <= 0) result = "0." + new string('0', -point) + digits;
        else if (point >= digits.Length) result = digits + new string('0', point - digits.Length);
        else result = digits[..point] + "." + digits[point..];

        return negative ? "-" + result : result;
    }
}
