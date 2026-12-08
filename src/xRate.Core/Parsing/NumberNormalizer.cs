using System.Globalization;
using System.Text;

namespace xRate.Core.Parsing;

/// <summary>
/// Turns a number typed in the user's culture into canonical invariant text
/// ("-1234.5": ASCII digits, optional leading '-', optional '.').
/// </summary>
/// <remarks>
/// <para>Separators that can only mean one thing are accepted in every culture:
/// spaces (U+0020, U+00A0, U+202F, U+2009) and apostrophes (' and ’) group thousands,
/// U+066B is the Arabic decimal separator.</para>
/// <para>Ambiguity rule for '.' and ',' (fullwidth forms included):</para>
/// <list type="number">
/// <item>Both present: the last one is the decimal separator (it must appear once), the other one groups thousands
/// ("1.234,56" and "1,234.56" both read 1234.56 in every culture).</item>
/// <item>Only one of them, at least twice: thousands separator ("1.234.567" = 1234567).</item>
/// <item>Only one of them, once:
///   <list type="bullet">
///   <item>decimal separator of the culture → decimal ("1,234" in fr-FR = 1.234);</item>
///   <item>group separator of the culture and valid grouping → thousands
///   ("1,234" in en-US = 1234, "1.234" in de-DE = 1234);</item>
///   <item>otherwise it cannot be a thousands separator, or the culture does not use it → decimal
///   ("1,5" in en-US = 1.5, "1.5" in fr-FR = 1.5, "1,5" in de-CH = 1.5).</item>
///   </list>
/// </item>
/// </list>
/// <para>Valid grouping: first group 1 to 3 digits, the others exactly 3 digits
/// (middle groups of 2 digits also accepted for cultures with Indian grouping: "1,00,000" in hi-IN).</para>
/// </remarks>
internal static class NumberNormalizer
{
    public static bool TryNormalize(ReadOnlySpan<char> text, CultureInfo culture, out string canonical)
    {
        canonical = string.Empty;
        text = text.Trim();
        if (text.IsEmpty) return false;

        bool negative = false;
        if (NumberCharacters.IsMinusSign(text[0], culture)) { negative = true; text = text[1..].TrimStart(); }
        else if (NumberCharacters.IsPlusSign(text[0])) { text = text[1..].TrimStart(); }
        if (text.IsEmpty) return false;

        // Canonical body: ASCII digits, '.', ',', group and decimal markers.
        Span<char> body = text.Length <= 256 ? stackalloc char[text.Length] : new char[text.Length];
        if (!TryCanonicalizeBody(text, culture, body)) return false;

        if (!TryFindDecimalIndex(body, culture, out int decimalIndex)) return false;

        ReadOnlySpan<char> integerPart = decimalIndex < 0 ? body : body[..decimalIndex];
        ReadOnlySpan<char> fractionPart = decimalIndex < 0 ? ReadOnlySpan<char>.Empty : body[(decimalIndex + 1)..];

        if (!AllDigits(fractionPart)) return false;
        if (!TryReadGroupedInteger(integerPart, culture, out string integerDigits)) return false;
        if (integerDigits.Length == 0 && fractionPart.IsEmpty) return false;

        var builder = new StringBuilder(integerDigits.Length + fractionPart.Length + 3);
        if (negative) builder.Append('-');
        builder.Append(integerDigits.Length == 0 ? "0" : integerDigits);
        if (!fractionPart.IsEmpty) builder.Append('.').Append(fractionPart);
        canonical = builder.ToString();
        return true;
    }

    /// <summary>
    /// Other reading of a number whose single '.' or ',' may be either a thousands or a decimal separator:
    /// "1,234" (1234 in en-US, 1.234 in fr-FR), "1.234", "12 345,678". <paramref name="alternative"/> is that other
    /// reading written so that every culture reads it the same way: ASCII digits only for a thousands reading
    /// ("1234"), U+066B as decimal separator for a decimal reading ("1٫234"). The default reading of
    /// <see cref="TryNormalize"/> is not affected.
    /// </summary>
    /// <remarks>
    /// Ambiguous only when both readings are valid: exactly one '.' or ',' (no other decimal-only separator),
    /// followed by exactly 3 digits, a valid thousands grouping, and an integer part that does not start with 0
    /// ("0.123" is never a thousands number).
    /// </remarks>
    public static bool TryGetAlternative(ReadOnlySpan<char> text, CultureInfo culture, out string alternative)
    {
        alternative = string.Empty;
        text = text.Trim();
        if (text.IsEmpty) return false;

        string sign = string.Empty;
        if (NumberCharacters.IsMinusSign(text[0], culture)) { sign = "-"; text = text[1..].TrimStart(); }
        else if (NumberCharacters.IsPlusSign(text[0])) { text = text[1..].TrimStart(); }
        if (text.IsEmpty) return false;

        Span<char> body = text.Length <= 256 ? stackalloc char[text.Length] : new char[text.Length];
        if (!TryCanonicalizeBody(text, culture, body)) return false;
        if (body.Contains(NumberCharacters.DecimalMarker) || body.Count('.') + body.Count(',') != 1) return false;

        int index = body.IndexOfAny('.', ',');
        ReadOnlySpan<char> integerPart = body[..index];
        ReadOnlySpan<char> fractionPart = body[(index + 1)..];
        if (fractionPart.Length != 3 || !AllDigits(fractionPart)) return false;
        if (integerPart.IsEmpty || integerPart[0] == '0') return false;
        if (!IsValidGrouping(body, culture)) return false; // thousands reading
        if (!TryReadGroupedInteger(integerPart, culture, out string integerDigits)) return false; // decimal reading

        if (!TryFindDecimalIndex(body, culture, out int decimalIndex)) return false;
        alternative = decimalIndex < 0
            ? sign + integerDigits + "٫" + fractionPart.ToString()   // default thousands → decimal
            : sign + integerDigits + fractionPart.ToString();        // default decimal → thousands
        return true;
    }

    /// <summary>Writes the canonical body of <paramref name="text"/> (no sign) into <paramref name="body"/>.</summary>
    private static bool TryCanonicalizeBody(ReadOnlySpan<char> text, CultureInfo culture, Span<char> body)
    {
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (NumberCharacters.IsDigit(c))
            {
                body[i] = NumberCharacters.ToAsciiDigit(c);
                continue;
            }

            char separator = NumberCharacters.Canonicalize(c, culture);
            if (separator == '\0') return false;
            body[i] = separator;
        }
        return true;
    }

    /// <summary>Index of the decimal separator in the canonical body, -1 if none.</summary>
    private static bool TryFindDecimalIndex(ReadOnlySpan<char> body, CultureInfo culture, out int decimalIndex)
    {
        decimalIndex = -1;
        int markerCount = body.Count(NumberCharacters.DecimalMarker);
        int dotCount = body.Count('.');
        int commaCount = body.Count(',');

        if (markerCount > 1) return false;
        if (markerCount == 1)
        {
            decimalIndex = body.IndexOf(NumberCharacters.DecimalMarker);
            return body[decimalIndex..].IndexOfAny('.', ',') < 0;
        }

        if (dotCount > 0 && commaCount > 0)
        {
            char last = body.LastIndexOf('.') > body.LastIndexOf(',') ? '.' : ',';
            if ((last == '.' ? dotCount : commaCount) != 1) return false;
            decimalIndex = body.LastIndexOf(last);
            return true;
        }

        int count = dotCount + commaCount;
        if (count != 1) return true; // no '.'/',' at all, or a repeated one = thousands separator

        char separator = dotCount == 1 ? '.' : ',';
        int index = body.IndexOf(separator);
        bool isCultureGroup = separator != NumberCharacters.CultureDecimal(culture)
            && separator == NumberCharacters.CultureGroup(culture)
            && IsValidGrouping(body, culture);
        decimalIndex = isCultureGroup ? -1 : index;
        return true;
    }

    private static bool TryReadGroupedInteger(ReadOnlySpan<char> integerPart, CultureInfo culture, out string digits)
    {
        digits = string.Empty;
        if (integerPart.IsEmpty) return true;
        if (AllDigits(integerPart))
        {
            digits = integerPart.ToString();
            return true;
        }
        if (!IsValidGrouping(integerPart, culture)) return false;

        var builder = new StringBuilder(integerPart.Length);
        foreach (char c in integerPart)
        {
            if (char.IsAsciiDigit(c)) builder.Append(c);
        }
        digits = builder.ToString();
        return true;
    }

    /// <summary>True when every non-digit of <paramref name="integerPart"/> is a thousands separator at a valid position.</summary>
    private static bool IsValidGrouping(ReadOnlySpan<char> integerPart, CultureInfo culture)
    {
        bool indian = NumberCharacters.UsesIndianGrouping(culture);
        int groupCount = 1;
        foreach (char c in integerPart)
        {
            if (c == NumberCharacters.DecimalMarker) return false;
            if (!char.IsAsciiDigit(c)) groupCount++;
        }

        int groupIndex = 0;
        int start = 0;
        for (int i = 0; i <= integerPart.Length; i++)
        {
            if (i < integerPart.Length && char.IsAsciiDigit(integerPart[i])) continue;

            int length = i - start;
            bool isFirst = groupIndex == 0;
            bool isLast = groupIndex == groupCount - 1;
            bool valid = isFirst
                ? length is >= 1 and <= 3
                : length == 3 || (indian && !isLast && length == 2);
            if (!valid) return false;

            groupIndex++;
            start = i + 1;
        }
        return true;
    }

    private static bool AllDigits(ReadOnlySpan<char> span)
    {
        foreach (char c in span)
        {
            if (!char.IsAsciiDigit(c)) return false;
        }
        return true;
    }
}
