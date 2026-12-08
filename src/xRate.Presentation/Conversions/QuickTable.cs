using System.Globalization;
using xRate.Core.Currencies;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Conversions;

/// <summary>One line of a quick table: "100 EUR" → "109.69 USD".</summary>
/// <param name="FromText">Round amount with its code ("1,000 EUR").</param>
/// <param name="ToText">Converted amount with its code ("1,096.90 USD").</param>
public sealed record QuickTableRow(string FromText, string ToText);

/// <summary>
/// "1 / 10 / 100 / 1000" quick table of a pair, both ways (flyout "Quick table…" of a favorite row): the forward
/// table at the row's rate (the one of its amounts: fees and custom rate included), the reverse one at its inverse.
/// Strings only, formatted in the user culture (nothing passed to XAML as object).
/// </summary>
/// <param name="ForwardHeader">"EUR → USD".</param>
/// <param name="Forward">1, 10, 100, 1000 units of the source.</param>
/// <param name="ReverseHeader">"USD → EUR".</param>
/// <param name="Reverse">1, 10, 100, 1000 units of the row currency.</param>
/// <param name="AccessibleName">"Quick table, EUR to USD".</param>
public sealed record QuickTable(
    string ForwardHeader,
    IReadOnlyList<QuickTableRow> Forward,
    string ReverseHeader,
    IReadOnlyList<QuickTableRow> Reverse,
    string AccessibleName)
{
    /// <summary>Round amounts of each table, in display order.</summary>
    public static IReadOnlyList<int> Steps { get; } = [1, 10, 100, 1000];

    /// <summary>
    /// Quick table of <paramref name="from"/> → <paramref name="to"/> at <paramref name="rate"/> (1 from = rate × to);
    /// null when the rate is unknown, not finite or not positive, or when both currencies are the same.
    /// </summary>
    public static QuickTable? Build(CurrencyCode from, CurrencyCode to, double? rate, IAppTexts texts, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(culture);
        if (from == to || rate is not { } r || !double.IsFinite(r) || r <= 0) return null;
        double inverse = 1 / r;
        if (!double.IsFinite(inverse)) return null;

        return new QuickTable(
            ChartTextFormatter.Pair(from, to),
            Rows(from, to, r, culture),
            ChartTextFormatter.Pair(to, from),
            Rows(to, from, inverse, culture),
            texts.QuickTableName(from.Value, to.Value));
    }

    private static QuickTableRow[] Rows(CurrencyCode from, CurrencyCode to, double rate, CultureInfo culture) =>
        Steps.Select(step => new QuickTableRow(
                $"{step.ToString("N0", culture)} {from.Value}",
                $"{AmountFormatter.Format(step * rate, culture)} {to.Value}"))
            .ToArray();
}
