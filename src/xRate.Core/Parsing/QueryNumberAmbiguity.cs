using System.Globalization;
using System.Text;

namespace xRate.Core.Parsing;

/// <summary>
/// Second reading of a query whose numbers are ambiguous ("1,234 usd": 1234 or 1.234, see
/// <see cref="NumberNormalizer.TryGetAlternative"/>). Sets <see cref="ConversionQuery.AlternativeReading"/>;
/// the default reading is never changed.
/// </summary>
/// <remarks>
/// Every ambiguous number is read the other way at once (one alternative per query, not one per number).
/// The text is scanned with the same number rules as <see cref="QueryLexer"/>.
/// </remarks>
internal static class QueryNumberAmbiguity
{
    /// <summary>
    /// <paramref name="query"/> with its <see cref="ConversionQuery.AlternativeReading"/> when <paramref name="body"/>
    /// (query text, date clause removed) holds an ambiguous number and the other reading parses; unchanged otherwise.
    /// </summary>
    public static ConversionQuery WithAlternative(ConversionQuery query, string body, CultureInfo culture, DateOnly today)
    {
        if (!TryRewrite(body, culture, out string rewritten)) return query;

        QueryParseResult other = QueryParser.Parse(rewritten, culture, today);
        if (!other.IsSuccess) return query;

        ConversionQuery alternative = other.Query! with { Expression = query.Expression, AsOf = query.AsOf };
        return query with { AlternativeReading = alternative };
    }

    /// <summary>
    /// <paramref name="text"/> with every ambiguous number replaced by its other reading; false when none is ambiguous.
    /// </summary>
    internal static bool TryRewrite(string text, CultureInfo culture, out string rewritten)
    {
        rewritten = text;
        StringBuilder? builder = null;
        int copied = 0;
        int i = 0;
        while (i < text.Length)
        {
            if (!ExpressionTokenizer.IsNumberStart(text, i, culture))
            {
                i++;
                continue;
            }

            int end = ExpressionTokenizer.ScanNumber(text, i, culture);
            if (NumberNormalizer.TryGetAlternative(text.AsSpan(i, end - i), culture, out string alternative))
            {
                builder ??= new StringBuilder(text.Length + 4);
                builder.Append(text, copied, i - copied).Append(alternative);
                copied = end;
            }
            i = end;
        }

        if (builder is null) return false;
        builder.Append(text, copied, text.Length - copied);
        rewritten = builder.ToString();
        return true;
    }
}
