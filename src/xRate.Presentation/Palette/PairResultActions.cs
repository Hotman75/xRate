using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>
/// Extra actions of a single-pair result of the main page, appended after the existing menu (v1 order and
/// Ctrl+Enter unchanged): History of the pair and Swap currencies (the search text becomes
/// "100 EUR to USD" for "100 usd to eur", date clause kept). Multi-term results and errors are returned as is.
/// Pure, no I/O.
/// </summary>
public static class PairResultActions
{
    /// <summary>
    /// <paramref name="rows"/> (from <see cref="ConversionRowComposer.Result(PaletteIntent, PaletteComputation, PaletteContext, PaletteFavoritesState, IReadOnlyList{string})"/>)
    /// with History and Swap currencies added to the result and rate rows of a single-term conversion.
    /// </summary>
    public static IReadOnlyList<PaletteRow> Apply(
        IReadOnlyList<PaletteRow> rows, PaletteIntent intent, PaletteComputation computation, PaletteContext context)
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
        extra.Add(new PaletteAction(PaletteActionKind.ReplaceQuery, texts.SwapCurrencies, SwappedQuery(line.Amount, from, to, intent.Query?.AsOf))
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
    /// date, read back by <see cref="PaletteInterpreter"/> in any culture).
    /// </summary>
    public static string SwappedQuery(double amount, CurrencyCode from, CurrencyCode to, DateOnly? asOf)
    {
        string text = string.Create(
            CultureInfo.InvariantCulture, $"{amount.ToString("0.##########", CultureInfo.InvariantCulture)} {to.Value} to {from.Value}");
        return asOf is { } date
            ? string.Create(CultureInfo.InvariantCulture, $"{text} on {date:yyyy-MM-dd}")
            : text;
    }
}
