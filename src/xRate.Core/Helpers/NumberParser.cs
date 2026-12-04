using System.Globalization;
using xRate.Core.Parsing;

namespace xRate.Core.Helpers;

/// <summary>
/// Culture-aware number parser: decimal and thousands separators of the culture
/// (no-break and narrow no-break spaces in fr-FR, apostrophe in de-CH, dot in de-DE and pt-BR),
/// Unicode digits (Arabic-Indic, Devanagari, fullwidth…). No reflection (trim/AOT safe).
/// </summary>
/// <remarks>
/// Ambiguous inputs follow the rule documented on <c>NumberNormalizer</c>:
/// "1,234" is 1234 in en-US and 1.234 in fr-FR; "1,5" is 1.5 everywhere;
/// when both '.' and ',' appear, the last one is the decimal separator.
/// NaN, infinity and out-of-range values are rejected.
/// </remarks>
public sealed class NumberParser : INumberParser
{
    private const NumberStyles CanonicalStyles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    /// <summary>Shared stateless instance.</summary>
    public static NumberParser Instance { get; } = new();

    public bool TryParse(string text, CultureInfo culture, out double value)
    {
        ArgumentNullException.ThrowIfNull(culture);
        value = 0;
        if (string.IsNullOrWhiteSpace(text)) return false;
        return TryParse(text.AsSpan(), culture, out value);
    }

    /// <summary>Span overload of <see cref="TryParse(string, CultureInfo, out double)"/>.</summary>
    public static bool TryParse(ReadOnlySpan<char> text, CultureInfo culture, out double value)
    {
        ArgumentNullException.ThrowIfNull(culture);
        value = 0;
        if (!NumberNormalizer.TryNormalize(text, culture, out string canonical)) return false;
        if (!double.TryParse(canonical, CanonicalStyles, CultureInfo.InvariantCulture, out double parsed)
            || !double.IsFinite(parsed))
        {
            return false;
        }
        value = parsed;
        return true;
    }

    /// <summary>Same rules with an exact decimal result (used by the expression evaluator).</summary>
    internal static NumberParseOutcome TryParseDecimal(ReadOnlySpan<char> text, CultureInfo culture, out decimal value)
    {
        value = 0;
        if (!NumberNormalizer.TryNormalize(text, culture, out string canonical)) return NumberParseOutcome.Invalid;
        return decimal.TryParse(canonical, CanonicalStyles, CultureInfo.InvariantCulture, out value)
            ? NumberParseOutcome.Success
            : NumberParseOutcome.OutOfRange;
    }
}
