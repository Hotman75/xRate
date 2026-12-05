using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>
/// Reads a word that is neither a currency nor a connector as a magnitude or a sub-unit
/// (<see cref="MagnitudeSuffixes"/>, <see cref="SubunitAliases"/>). Called by <see cref="QueryCurrencyResolver"/>
/// only for words it does not know, so that every query accepted before keeps its reading.
/// </summary>
/// <remarks>
/// <para>The amount is rewritten as an expression with ASCII digits, readable in every culture, and kept in
/// parentheses so that it binds to its own number only: "2^3k" = 2^(3*1000).</para>
/// <list type="bullet">
/// <item>Magnitude after a number, glued or separated: "5k", "1.5 m usd", "2 lakh" → <c>( 5 * 1000 )</c>.
/// A single letter k, m, b or t separated from its number is only a magnitude when the query names a currency
/// elsewhere ("100 m usd", "$5 m"): "100 m" or "5 b" alone are most often the start of a code being typed
/// ("100 mxn", "5 bgn"), and stay unknown words. Glued ("100k") they always are.</item>
/// <item>Glued magnitude prefix followed by a currency, longest prefix first: "10kusd", "100万円", "1bnok"
/// ("bn" + "ok" fails, then "b" + "nok") → <c>( 10 * 1000 ) USD</c>. A whole word that is a currency always wins
/// before (handled by the caller): "100kr" = 100 SEK, "5mxn" = 5 MXN.</item>
/// <item>Sub-unit: "100 sats" → <c>( 100 / 100000000 ) BTC</c>; alone ("sats to usd") it means one sat.
/// As a target ("100 usd to sats", "usd sats") it stands for its parent currency: the result is shown in BTC.</item>
/// </list>
/// </remarks>
internal static class QueryMagnitudeResolver
{
    /// <param name="tokens">Lexed tokens.</param>
    /// <param name="index">Index of the unknown word in <paramref name="tokens"/>.</param>
    /// <param name="culture">Culture of the query ("billion", "mil").</param>
    /// <param name="resolved">Resolved tokens so far; receives the rewritten tokens.</param>
    /// <returns>True when the word was read as a magnitude or a sub-unit.</returns>
    public static bool TryResolve(List<QueryToken> tokens, int index, CultureInfo culture, List<QueryToken> resolved)
    {
        QueryToken word = tokens[index];
        bool afterNumber = index > 0 && tokens[index - 1].Kind == QueryTokenKind.Number
            && resolved.Count > 0 && resolved[^1].Kind == QueryTokenKind.Number;

        if (SubunitAliases.TryGet(word.Text, out CurrencyCode parent, out int divisor))
        {
            AddSubunit(resolved, EndsAmount(resolved), parent, divisor, word.Text);
            return true;
        }

        if (!afterNumber) return false;

        if (MagnitudeSuffixes.TryGetExponent(word.Text, culture, out int exponent))
        {
            if (!word.Glued && MagnitudeSuffixes.IsSingleLetter(word.Text) && !HasExplicitCurrency(tokens, index, resolved)) return false;
            Scale(resolved, '*', exponent);
            return true;
        }

        return word.Glued && TrySplitPrefix(word.Text, culture, resolved);
    }

    /// <summary>
    /// True when the query names a currency other than the word at <paramref name="index"/>: already resolved before
    /// it, or a symbol, code, name or sub-unit after it.
    /// </summary>
    private static bool HasExplicitCurrency(List<QueryToken> tokens, int index, List<QueryToken> resolved)
    {
        foreach (QueryToken token in resolved)
        {
            if (token.Kind == QueryTokenKind.Currency) return true;
        }
        for (int k = index + 1; k < tokens.Count; k++)
        {
            if (QueryCurrencyResolver.StartsCurrencyAt(tokens, k)) return true;
        }
        return false;
    }

    /// <summary>"10kusd" → magnitude "k" + currency "usd", longest magnitude first.</summary>
    private static bool TrySplitPrefix(string word, CultureInfo culture, List<QueryToken> resolved)
    {
        for (int length = Math.Min(MagnitudeSuffixes.MaxLength, word.Length - 1); length >= 1; length--)
        {
            string prefix = word[..length];
            string rest = word[length..];
            if (!MagnitudeSuffixes.TryGetExponent(prefix, culture, out int exponent)) continue;

            if (QueryCurrencyResolver.TryResolveCurrency(rest, out CurrencyCode currency))
            {
                Scale(resolved, '*', exponent);
                resolved.Add(QueryToken.CurrencyOf(currency, rest));
                return true;
            }
            if (SubunitAliases.TryGet(rest, out CurrencyCode parent, out int divisor))
            {
                Scale(resolved, '*', exponent);
                AddSubunit(resolved, afterNumber: true, parent, divisor, rest);
                return true;
            }
        }
        return false;
    }

    private static void AddSubunit(List<QueryToken> resolved, bool afterNumber, CurrencyCode parent, int divisor, string text)
    {
        if (afterNumber)
        {
            Scale(resolved, '/', divisor);
        }
        else if (resolved.Count == 0 || resolved[^1].Kind == QueryTokenKind.Operator)
        {
            // "sats to usd", "1000 usd + sats": one sat.
            resolved.Add(QueryToken.Number("1"));
            Scale(resolved, '/', divisor);
        }
        // Otherwise a target ("to sats", "usd sats"): the parent currency alone.
        resolved.Add(QueryToken.CurrencyOf(parent, text));
    }

    /// <summary>True when <paramref name="resolved"/> ends with a number or a closing parenthesis ("100", "(100 * 1000)").</summary>
    private static bool EndsAmount(List<QueryToken> resolved) =>
        resolved.Count > 0
        && (resolved[^1].Kind == QueryTokenKind.Number || resolved[^1] is { Kind: QueryTokenKind.Operator, Operator: ')' });

    /// <summary>
    /// Wraps the last operand of <paramref name="resolved"/> (a number, or a parenthesized group):
    /// <c>( operand op 10^exponent )</c>.
    /// </summary>
    private static void Scale(List<QueryToken> resolved, char op, int exponent)
    {
        resolved.Insert(OperandStart(resolved), QueryToken.Op('(', "("));
        resolved.Add(QueryToken.Op(op, op.ToString()));
        resolved.Add(QueryToken.Number(MagnitudeSuffixes.Multiplier(exponent)));
        resolved.Add(QueryToken.Op(')', ")"));
    }

    /// <summary>Index where the last operand starts: the last number, or the '(' matching a final ')'.</summary>
    private static int OperandStart(List<QueryToken> resolved)
    {
        int last = resolved.Count - 1;
        if (resolved[last].Kind == QueryTokenKind.Number) return last;

        int depth = 0;
        for (int k = last; k >= 0; k--)
        {
            if (resolved[k] is { Kind: QueryTokenKind.Operator, Operator: ')' }) depth++;
            else if (resolved[k] is { Kind: QueryTokenKind.Operator, Operator: '(' } && --depth == 0) return k;
        }
        return last;
    }
}
