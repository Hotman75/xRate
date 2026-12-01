using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette;

/// <summary>
/// v1 fallback: reads a query with the historical <see cref="InputParser"/> exactly as v1 <c>xRateExtPage</c> did
/// (culture-independent overload, codes passed through <see cref="CurrencyMapper.Normalize"/>), as a
/// <see cref="ConversionQuery"/> of one term whose missing currencies stay null (defaults applied later).
/// </summary>
internal static class LegacyQueryReader
{
    /// <summary>
    /// New-parser failures that may be rescued by the v1 parser: malformed queries v1 read anyway
    /// ("100 usd eur gbp", "usd eur 100", "1,5 usd" in en-US, "100 usd to").
    /// Precise diagnoses (unknown or ambiguous word, division by zero, amount too large) are never overridden:
    /// v1 silently ignored unknown words ("100 xyz" = 100 EUR → USD, a dated query read as 1002020).
    /// </summary>
    public static bool MayRescue(QueryParseStatus status) =>
        status is QueryParseStatus.SyntaxError or QueryParseStatus.InvalidNumber or QueryParseStatus.MissingTarget;

    /// <summary>Reads <paramref name="text"/> with the v1 parser; <paramref name="tooHigh"/>: v1 "Amount too high" (limit exceeded).</summary>
    public static bool TryRead(string text, out ConversionQuery? query, out bool tooHigh)
    {
        query = null;
        ParseResult status = InputParser.TryParse(text, out double amount, out string fromRaw, out string toRaw);
        tooHigh = status == ParseResult.InvalidAmount && amount != 0 && !AmountLimits.IsWithinLimit(amount);
        if (status is not (ParseResult.Success or ParseResult.AmountOnly or ParseResult.CurrencyOnly)) return false;

        CurrencyCode? from = ToCode(fromRaw);
        CurrencyCode? to = ToCode(toRaw);
        query = new ConversionQuery([new ConversionTerm(amount, from)], to, text);
        return true;
    }

    private static CurrencyCode? ToCode(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return CurrencyCode.TryParse(CurrencyMapper.Normalize(raw), out CurrencyCode code) ? code : null;
    }
}
