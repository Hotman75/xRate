using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>
/// Natural-language conversion queries, for the Command Palette extension and the app input:
/// "100 usd + 50 eur in gbp", "50 € en yens", "1 btc", "20 usdt eur", "$100", "10+5% usd to eur", "2*(3+4) eur".
/// No reflection (trim/AOT safe).
/// </summary>
/// <remarks>
/// <para>Steps: <see cref="QueryDateParser"/> (final date clause "on 2024-03-01", additive) → <see cref="QueryLexer"/> (numbers in the given culture, operators, words, symbols) →
/// <see cref="QueryCurrencyResolver"/> (names, codes, connectors: see <see cref="CurrencyAliases"/>) →
/// target → <see cref="QuerySegmenter"/> (terms) → <see cref="QueryTermBuilder"/> (amounts via <c>ExpressionEvaluator</c>).</para>
/// <para>Target: the currency after the connector ("to", "en", "→"…, at most one connector), or, without connector,
/// a last currency that follows another one ("100 usd eur", the historical format). Absent otherwise (null).</para>
/// <para>A currency without amount means 1 when it is the only term ("btc", "usd eur"). A query without any
/// currency gives a single term whose currency is null ("100", "100 to eur").</para>
/// <para><c>InputParser.TryParse</c> is unchanged and keeps its own historical rules.</para>
/// </remarks>
public static class QueryParser
{
    /// <summary>Parses <paramref name="text"/>, reading numbers in <paramref name="culture"/>. Today = local date.</summary>
    public static bool TryParse(string? text, CultureInfo culture, [NotNullWhen(true)] out ConversionQuery? query) =>
        TryParse(text, culture, LocalToday(), out query);

    /// <summary><see cref="TryParse(string?, CultureInfo, out ConversionQuery?)"/> with an explicit today (date clause).</summary>
    public static bool TryParse(string? text, CultureInfo culture, DateOnly today, [NotNullWhen(true)] out ConversionQuery? query)
    {
        QueryParseResult result = Parse(text, culture, today);
        query = result.Query;
        return result.IsSuccess;
    }

    /// <summary>
    /// Same as <see cref="TryParse(string?, CultureInfo, out ConversionQuery?)"/>, with the reason of a failure.
    /// Today = local date.
    /// </summary>
    public static QueryParseResult Parse(string? text, CultureInfo culture) => Parse(text, culture, LocalToday());

    /// <summary>
    /// Same as <see cref="Parse(string?, CultureInfo)"/> with an explicit <paramref name="today"/>, used by the final
    /// date clause ("… on 2024-03-01", <see cref="QueryDateParser"/>): sets <see cref="ConversionQuery.AsOf"/>, or fails
    /// with <see cref="QueryParseStatus.InvalidDate"/>, <see cref="QueryParseStatus.DateInFuture"/> or
    /// <see cref="QueryParseStatus.DateTooOld"/>. <see cref="ConversionQuery.Expression"/> keeps the whole text.
    /// </summary>
    public static QueryParseResult Parse(string? text, CultureInfo culture, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (string.IsNullOrWhiteSpace(text)) return QueryParseResult.Failure(QueryParseStatus.Empty);

        // Final date clause, removed only when it is entirely a date (otherwise the text is unchanged).
        QueryDateResult dated = QueryDateParser.Extract(text, culture, today);
        if (!dated.IsSuccess) return QueryParseResult.Failure(dated.Status, dated.Detail);

        var lexed = new List<QueryToken>();
        QueryParseStatus status = QueryLexer.Tokenize(dated.Text, culture, lexed, out string? detail);
        if (status != QueryParseStatus.Success) return QueryParseResult.Failure(status, detail);

        var tokens = new List<QueryToken>(lexed.Count);
        var corrections = new List<QueryCorrection>();
        status = QueryCurrencyResolver.Resolve(lexed, tokens, culture, corrections, out detail);
        if (status != QueryParseStatus.Success) return QueryParseResult.Failure(status, detail);

        status = SplitTarget(tokens, out List<QueryToken> body, out CurrencyCode? target, out detail);
        if (status != QueryParseStatus.Success) return QueryParseResult.Failure(status, detail);

        List<List<QueryToken>> segments = QuerySegmenter.Split(body);
        if (target is null) target = TakeImplicitTarget(segments);

        var terms = new List<ConversionTerm>(segments.Count);
        for (int s = 0; s < segments.Count; s++)
        {
            status = QueryTermBuilder.TryBuild(
                segments[s],
                hasSign: s > 0,
                allowImplicitOne: segments.Count == 1,
                culture,
                out ConversionTerm? term,
                out detail);
            if (status != QueryParseStatus.Success) return QueryParseResult.Failure(status, detail);
            terms.Add(term!);
        }

        var query = new ConversionQuery(terms, target, text) { AsOf = dated.AsOf, Corrections = corrections.Count > 0 ? corrections : Array.Empty<QueryCorrection>() };
        return new QueryParseResult(QueryParseStatus.Success, QueryNumberAmbiguity.WithAlternative(query, dated.Text, culture, today));
    }

    private static DateOnly LocalToday() => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>Explicit target: "… to eur". At most one connector, followed by exactly one currency.</summary>
    private static QueryParseStatus SplitTarget(
        List<QueryToken> tokens, out List<QueryToken> body, out CurrencyCode? target, out string? detail)
    {
        body = tokens;
        target = null;
        detail = null;

        int connector = -1;
        for (int k = 0; k < tokens.Count; k++)
        {
            if (tokens[k].Kind != QueryTokenKind.Connector) continue;
            if (connector >= 0)
            {
                detail = tokens[k].Text;
                return QueryParseStatus.SyntaxError;
            }
            connector = k;
        }

        if (connector < 0) return tokens.Count > 0 ? QueryParseStatus.Success : QueryParseStatus.Empty;

        int after = tokens.Count - connector - 1;
        if (after == 0) return QueryParseStatus.MissingTarget;
        if (after > 1 || tokens[connector + 1].Kind != QueryTokenKind.Currency)
        {
            detail = tokens[connector + 1].Text;
            return QueryParseStatus.SyntaxError;
        }
        if (connector == 0) return QueryParseStatus.SyntaxError; // "to eur": nothing to convert

        target = tokens[connector + 1].Currency;
        body = tokens.GetRange(0, connector);
        return QueryParseStatus.Success;
    }

    /// <summary>Implicit target: the last token is a currency and the last term already has one ("100 usd eur").</summary>
    private static CurrencyCode? TakeImplicitTarget(List<List<QueryToken>> segments)
    {
        List<QueryToken> last = segments[^1];
        if (last.Count == 0 || last[^1].Kind != QueryTokenKind.Currency) return null;
        if (last.Count(t => t.Kind == QueryTokenKind.Currency) < 2) return null;

        CurrencyCode target = last[^1].Currency;
        last.RemoveAt(last.Count - 1);
        return target;
    }
}
