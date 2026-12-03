using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Core.Rates;

/// <summary>Builds Frankfurter v2 request URLs (relative to <c>https://api.frankfurter.dev/v2/</c>) and reads its errors.</summary>
internal static class FrankfurterQuery
{
    private const string InvalidCurrencyPrefix = "invalid currency:";

    public const string Currencies = "currencies";

    /// <summary>
    /// <c>rates</c> for all EUR rates (same URL as v1.x: shared CDN cache), otherwise
    /// <c>rates?base=X[&amp;quotes=A,B]</c>. Quotes should be sorted for a stable, cacheable URL.
    /// </summary>
    public static string Latest(CurrencyCode @base, IReadOnlyList<string>? sortedQuotes)
    {
        if (sortedQuotes is null && @base.Value == "EUR") return "rates";

        string url = $"rates?base={@base.Value}";
        return sortedQuotes is null ? url : $"{url}&quotes={string.Join(',', sortedQuotes)}";
    }

    /// <summary><c>rates?from=&amp;to=&amp;base=&amp;quotes=[&amp;group=week|month]</c>.</summary>
    public static string Series(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, SeriesGrouping grouping) =>
        MultiSeries(@base, [quote.Value], from, to, grouping);

    /// <summary>
    /// <c>rates?from=&amp;to=&amp;base=&amp;quotes=A,B,C[&amp;group=week|month]</c> (phase 11, grouped series).
    /// <paramref name="sortedQuotes"/> should be sorted for a stable, cacheable URL.
    /// </summary>
    public static string MultiSeries(CurrencyCode @base, IReadOnlyList<string> sortedQuotes, DateOnly from, DateOnly to, SeriesGrouping grouping)
    {
        string url = $"rates?from={Format(from)}&to={Format(to)}&base={@base.Value}&quotes={string.Join(',', sortedQuotes)}";
        return grouping switch
        {
            SeriesGrouping.Week => url + "&group=week",
            SeriesGrouping.Month => url + "&group=month",
            _ => url
        };
    }

    public static string Format(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static bool TryParseDate(string? text, out DateOnly date) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    /// <summary>Code named by a 422 <c>invalid currency: ZZZ</c> message (uppercase), or null.</summary>
    public static string? InvalidCurrency(string? message)
    {
        if (message is null) return null;
        string trimmed = message.Trim();
        if (!trimmed.StartsWith(InvalidCurrencyPrefix, StringComparison.OrdinalIgnoreCase)) return null;

        string code = trimmed[InvalidCurrencyPrefix.Length..].Trim();
        return CurrencyCode.TryParse(code, out var parsed) ? parsed.Value : null;
    }
}
