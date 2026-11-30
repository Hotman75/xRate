using System.Globalization;

namespace xRate.Core.Parsing;

/// <summary>
/// Classification of the characters that can appear in a typed number:
/// Unicode digits, ambiguous separators ('.' and ','), group-only and decimal-only separators.
/// </summary>
internal static class NumberCharacters
{
    /// <summary>Canonical marker for a separator that can only be a thousands separator.</summary>
    public const char GroupMarker = '_';

    /// <summary>Canonical marker for a separator that can only be a decimal separator.</summary>
    public const char DecimalMarker = ';';

    /// <summary>Any Unicode decimal digit (ASCII, Arabic-Indic, Devanagari, fullwidth…).</summary>
    public static bool IsDigit(char c) => char.IsDigit(c);

    /// <summary>ASCII value of a Unicode decimal digit ('٣' → '3', '３' → '3').</summary>
    public static char ToAsciiDigit(char c)
    {
        if (char.IsAsciiDigit(c)) return c;
        int value = (int)char.GetNumericValue(c);
        return (char)('0' + value);
    }

    /// <summary>
    /// Canonical form of a separator: '.', ',', <see cref="GroupMarker"/>, <see cref="DecimalMarker"/>;
    /// '\0' when <paramref name="c"/> is not a number separator.
    /// </summary>
    public static char Canonicalize(char c, CultureInfo culture)
    {
        switch (c)
        {
            case '.':
            case '．': // fullwidth full stop
                return '.';
            case ',':
            case '，': // fullwidth comma
                return ',';
            case ' ':
            case ' ': // no-break space
            case ' ': // narrow no-break space (fr-FR)
            case ' ': // thin space
            case '\'':
            case '’': // right single quotation mark (de-CH)
            case '٬': // Arabic thousands separator
                return GroupMarker;
            case '٫': // Arabic decimal separator
                return DecimalMarker;
        }

        // Unusual single-character separators declared by the culture.
        NumberFormatInfo format = culture.NumberFormat;
        if (format.NumberDecimalSeparator.Length == 1 && format.NumberDecimalSeparator[0] == c) return DecimalMarker;
        if (format.NumberGroupSeparator.Length == 1 && format.NumberGroupSeparator[0] == c) return GroupMarker;
        return '\0';
    }

    /// <summary>True for a separator that may sit between two digits of a number.</summary>
    public static bool IsSeparator(char c, CultureInfo culture) => Canonicalize(c, culture) != '\0';

    /// <summary>Canonical decimal separator of the culture ('.' or ','; a marker otherwise).</summary>
    public static char CultureDecimal(CultureInfo culture) =>
        CanonicalCultureSeparator(culture.NumberFormat.NumberDecimalSeparator, culture);

    /// <summary>Canonical group separator of the culture ('.' or ','; a marker otherwise).</summary>
    public static char CultureGroup(CultureInfo culture) =>
        CanonicalCultureSeparator(culture.NumberFormat.NumberGroupSeparator, culture);

    /// <summary>True when the culture groups digits by 3 then 2 (hi-IN, en-IN: "1,00,000").</summary>
    public static bool UsesIndianGrouping(CultureInfo culture) => culture.NumberFormat.NumberGroupSizes is [3, 2, ..];

    /// <summary>True for a minus sign ('-', '−', fullwidth '－', culture sign).</summary>
    public static bool IsMinusSign(char c, CultureInfo culture) =>
        c is '-' or '−' or '－'
        || (culture.NumberFormat.NegativeSign.Length == 1 && culture.NumberFormat.NegativeSign[0] == c);

    /// <summary>True for a plus sign ('+', fullwidth '＋').</summary>
    public static bool IsPlusSign(char c) => c is '+' or '＋';

    private static char CanonicalCultureSeparator(string separator, CultureInfo culture) =>
        separator.Length == 1 ? Canonicalize(separator[0], culture) : '\0';
}
