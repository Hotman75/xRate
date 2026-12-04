using System;
using System.Globalization;
using System.Text;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;

namespace xRate.App.Views;

/// <summary>
/// Text of <see cref="TotalBreakdown"/> (phase 7b §2.7): « 100 USD + 50 GBP = 151.20 EUR ». The first term keeps its
/// sign (« −20 USD »), the next ones are joined with « + » / « − » and their absolute value; a term without currency is
/// in the currency of the total (the source). Terms as typed (« 100 », no trailing zeros), total with its decimals.
/// </summary>
internal static class TotalBreakdownText
{
    private const char Minus = '−';

    /// <summary>Breakdown of <paramref name="query"/>; empty when null or without terms.</summary>
    public static string Format(BoardQuerySummary? query, CultureInfo culture)
    {
        if (query is null || query.Terms.Count == 0) return string.Empty;
        var text = new StringBuilder();
        for (int i = 0; i < query.Terms.Count; i++)
        {
            var term = query.Terms[i];
            string code = (term.Currency ?? query.Currency).Value;
            bool negative = term.Amount < 0;
            if (i == 0)
            {
                if (negative) text.Append(Minus);
            }
            else
            {
                text.Append(negative ? $" {Minus} " : " + ");
            }
            text.Append(AmountFormatter.FormatCompact(Math.Abs(term.Amount), culture)).Append(' ').Append(code);
        }
        text.Append(" = ").Append(AmountFormatter.Format(query.Total, culture)).Append(' ').Append(query.Currency.Value);
        return text.ToString();
    }
}
