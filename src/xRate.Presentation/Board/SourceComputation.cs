using System.Globalization;
using System.Text.RegularExpressions;

namespace xRate.Presentation.Board;

/// <summary>
/// Tells whether the source amount was computed from the typed text ("120+35*2", "2k", "15% of 200"), in which case its
/// value is worth showing next to the input. A plain number ("1 250", "-5", "100 usd") is not a computation.
/// </summary>
internal static partial class SourceComputation
{
    /// <summary>
    /// True when <paramref name="amount"/> results from a computation in <paramref name="text"/>. An unfinished one counts
    /// too ("120+35*"): the amount really converted is then not the one the text suggests. Date clauses are ignored, even
    /// half typed or followed by a target ("100 usd on 2024-", "100 usd on 2024-03-01 to eur" are no subtractions).
    /// </summary>
    public static bool IsComputed(string? text, double? amount, CultureInfo culture, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (amount is null || string.IsNullOrWhiteSpace(text)) return false;

        string body = AmountInputEvaluator.StripDateClause(text, culture, today);
        Match date = DateClauseStart().Match(body);
        if (date.Success) body = body[..date.Index];
        return HasOperation(body) || IsMagnitude(body, amount, culture);
    }

    /// <summary>A magnitude that was applied: "100 m", start of "100 mxn", is still read as 100.</summary>
    private static bool IsMagnitude(string body, double? amount, CultureInfo culture) =>
        QueryAmountReading.OnlyParserReads(body) && AmountInputEvaluator.EvaluateSource(body, culture).Amount != amount;

    /// <summary>An operator after a first digit; a sign before the number is not one.</summary>
    private static bool HasOperation(string body)
    {
        bool digitSeen = false;
        for (int i = 0; i < body.Length; i++)
        {
            char c = body[i];
            if (char.IsDigit(c)) digitSeen = true;
            else if (digitSeen && (c is '%' or '％' || (IsOperator(c) && HasOperand(body, i)))) return true;
        }
        return false;
    }

    /// <summary>Operators accepted by the expression evaluator, ASCII, typographic and fullwidth.</summary>
    private static bool IsOperator(char c) =>
        c is '+' or '＋' or '-' or '−' or '－' or '*' or '×' or '＊' or '/' or '÷' or '／' or '^' or '＾';

    /// <summary>
    /// False when the sign only leads to a currency ("100 usd/eur", "100€/$") or is an arrow ("100 usd -> eur"). A number
    /// after the currency makes it an operation ("120 + eur 35"), as does nothing at all ("120+", being typed).
    /// </summary>
    private static bool HasOperand(string body, int index)
    {
        bool currencySeen = false;
        for (int i = index + 1; i < body.Length; i++)
        {
            char c = body[i];
            if (char.IsWhiteSpace(c)) continue;
            if (char.IsLetter(c) || char.GetUnicodeCategory(c) == UnicodeCategory.CurrencySymbol) currencySeen = true;
            else return currencySeen ? char.IsDigit(c) || c is '(' or '.' or ',' : c != '>';
        }
        return !currencySeen;
    }

    /// <summary>A date connector after the amount, with the first digit of its date.</summary>
    [GeneratedRegex(@"(?<=\d.*)(?:\b(?:on|at|as\s+of|le|au|du)\s+|@\s*)(?=\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DateClauseStart();
}
