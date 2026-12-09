using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>
/// Extra actions of a single-pair result of the main page, appended after the existing menu (v1 order and
/// Ctrl+Enter unchanged): History of the pair and Swap currencies (the search text becomes
/// "100 EUR to USD" for "100 usd to eur", date clause kept). In a result with several targets ("100" on the xRate
/// page = the favorites, "100 usd to eur, gbp"), the swapped row keeps the other targets: "100 GBP to USD, EUR".
/// Multi-term results and errors are returned as is.
/// Pure, no I/O.
/// </summary>
public static class PairResultActions
{
    /// <summary>
    /// <paramref name="rows"/> (from <see cref="ConversionRowComposer.Result(PaletteIntent, PaletteComputation, PaletteContext, PaletteFavoritesState, IReadOnlyList{string})"/>)
    /// with History and Swap currencies added to the result and rate rows of a single-term conversion.
    /// </summary>
    /// <param name="allTargets">Every target of the original query when <paramref name="intent"/> is one of its
    /// targets (<see cref="PaletteReadings.PerTarget"/>); null or empty: a single pair.</param>
    public static IReadOnlyList<PaletteRow> Apply(
        IReadOnlyList<PaletteRow> rows, PaletteIntent intent, PaletteComputation computation, PaletteContext context,
        IReadOnlyList<CurrencyCode>? allTargets = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(computation);
        ArgumentNullException.ThrowIfNull(context);

        if (computation.Lines is not [{ } line] || computation.Target is not { IsEmpty: false } to) return rows;
        CurrencyCode from = line.Currency;
        if (from.IsEmpty || from == to) return rows;

        IPaletteTexts texts = context.Texts;
        var extra = new List<PaletteAction>(2);
        PaletteActions.AddIf(extra, FavoritesRowActions.OpenHistory(texts, from, to));
        IReadOnlyList<CurrencyCode> others = allTargets is null ? [] : [.. allTargets.Where(t => t != to && t != from)];
        extra.Add(new PaletteAction(PaletteActionKind.ReplaceQuery, texts.SwapCurrencies, SwappedQuery(line.Amount, from, to, intent.Query?.AsOf, others))
        {
            Shortcut = PaletteShortcuts.SwapCurrencies,
        });

        var result = new List<PaletteRow>(rows.Count);
        foreach (PaletteRow row in rows)
        {
            result.Add(row.Kind is PaletteRowKind.Result or PaletteRowKind.Rate
                ? row with { More = [.. row.More, .. extra] }
                : row);
        }
        return result;
    }

    /// <summary>
    /// Search text of the swapped pair: "100 EUR to USD", "100 EUR to USD on 2024-03-01" (invariant amount and ISO
    /// date, read back by <see cref="PaletteInterpreter"/> in any culture). <paramref name="otherTargets"/> follow the
    /// swapped source: "100 EUR to USD, GBP, JPY".
    /// </summary>
    public static string SwappedQuery(
        double amount, CurrencyCode from, CurrencyCode to, DateOnly? asOf, IReadOnlyList<CurrencyCode>? otherTargets = null)
    {
        string targets = otherTargets is { Count: > 0 }
            ? string.Join(", ", [from.Value, .. otherTargets.Select(t => t.Value)])
            : from.Value;
        string text = string.Create(
            CultureInfo.InvariantCulture, $"{amount.ToString("0.##########", CultureInfo.InvariantCulture)} {to.Value} to {targets}");
        return asOf is { } date
            ? string.Create(CultureInfo.InvariantCulture, $"{text} on {date:yyyy-MM-dd}")
            : text;
    }
}
