using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>
/// Splits a query into numbers (read with <see cref="ExpressionTokenizer"/> rules), operators, words,
/// currency symbols and glued connectors ("→", "=", "换成"…). Words are resolved later by <see cref="QueryCurrencyResolver"/>.
/// </summary>
internal static class QueryLexer
{
    public static QueryParseStatus Tokenize(string text, CultureInfo culture, List<QueryToken> tokens, out string? detail)
    {
        detail = null;
        int i = 0;
        int numberEnd = -1; // end of the last number, to flag a word glued to it ("100k")
        while (i < text.Length)
        {
            char c = text[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            int connectorLength = CurrencyAliases.MatchGluedConnector(text, i);
            if (connectorLength > 0)
            {
                tokens.Add(QueryToken.Connector(text.Substring(i, connectorLength)));
                i += connectorLength;
                continue;
            }

            if (ExpressionTokenizer.IsNumberStart(text, i, culture))
            {
                int end = ExpressionTokenizer.ScanNumber(text, i, culture);
                tokens.Add(QueryToken.Number(text[i..end]));
                i = end;
                numberEnd = end;
                continue;
            }

            if (TryGetOperator(c, culture, out char op))
            {
                tokens.Add(QueryToken.Op(op, c.ToString()));
                i++;
                continue;
            }

            if (IsCurrencySymbol(c))
            {
                string symbol = c.ToString();
                if (!CurrencyAliases.TryGetSymbol(symbol, out CurrencyCode code))
                {
                    detail = symbol;
                    return QueryParseStatus.UnknownCurrency;
                }
                tokens.Add(QueryToken.CurrencyOf(code, symbol));
                i++;
                continue;
            }

            if (char.IsLetter(c))
            {
                int end = ScanWord(text, i);
                // Prefixed dollar signs glued to 1-2 letters: "A$", "C$", "R$", "S$", "U$".
                if (end - i <= 2 && end < text.Length && IsCurrencySymbol(text[end])
                    && CurrencyAliases.TryGetSymbol(text[i..(end + 1)], out CurrencyCode glued))
                {
                    tokens.Add(QueryToken.CurrencyOf(glued, text[i..(end + 1)]));
                    i = end + 1;
                    continue;
                }
                bool afterNumber = tokens.Count > 0 && tokens[^1].Kind == QueryTokenKind.Number;
                // Abbreviated magnitudes keep their final dot ("5 Mio. EUR", "3 Mrd."), a decimal point excepted.
                if (afterNumber && end < text.Length && text[end] == '.'
                    && (end + 1 >= text.Length || !NumberCharacters.IsDigit(text[end + 1]))
                    && MagnitudeSuffixes.AcceptsTrailingDot(text[i..end]))
                {
                    end++;
                }
                tokens.Add(QueryToken.Word(text[i..end]) with { Glued = afterNumber && i == numberEnd });
                i = end;
                continue;
            }

            // List separator, checked by QueryTargetList (valid only between targets: "to eur, gbp").
            // A ',' followed by a digit was read above as part of a number ("1,5" in a comma-decimal culture).
            if (QueryTargetList.IsListSeparator(c))
            {
                tokens.Add(QueryToken.Separator(c.ToString()));
                i++;
                continue;
            }

            detail = c.ToString();
            return QueryParseStatus.SyntaxError;
        }
        return QueryParseStatus.Success;
    }

    /// <summary>Letters, with apostrophes between letters ("d'or"); stops before a glued connector ("美元换成").</summary>
    private static int ScanWord(string text, int start)
    {
        int i = start;
        while (i < text.Length)
        {
            if (i > start && CurrencyAliases.MatchGluedConnector(text, i) > 0) break;
            char c = text[i];
            if (char.IsLetter(c))
            {
                i++;
                continue;
            }
            if (c is '\'' or '’' && i > start && i + 1 < text.Length && char.IsLetter(text[i + 1]))
            {
                i++;
                continue;
            }
            break;
        }
        return i;
    }

    private static bool IsCurrencySymbol(char c) => char.GetUnicodeCategory(c) == UnicodeCategory.CurrencySymbol;

    /// <summary>Same operator set as <see cref="ExpressionTokenizer"/> (ASCII, fullwidth, × ÷ −, culture minus sign).</summary>
    private static bool TryGetOperator(char c, CultureInfo culture, out char op)
    {
        op = c switch
        {
            '+' or '＋' => '+',
            '-' or '−' or '－' => '-',
            '*' or '×' or '＊' => '*',
            '/' or '÷' or '／' => '/',
            '^' or '＾' => '^',
            '%' or '％' => '%',
            '(' or '（' => '(',
            ')' or '）' => ')',
            _ => '\0',
        };
        if (op == '\0' && NumberCharacters.IsMinusSign(c, culture)) op = '-';
        return op != '\0';
    }
}
