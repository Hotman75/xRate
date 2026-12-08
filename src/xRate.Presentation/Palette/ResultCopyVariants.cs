using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Conversions;
using xRate.Presentation.Palette.Details;

namespace xRate.Presentation.Palette;

/// <summary>
/// Extra actions of a single-pair result row of the main page, appended after its menu (v1 order and Ctrl+Enter
/// unchanged; formatted, with code and raw copies are already there): Copy rate, Copy sentence
/// ("100.00 EUR = 108.34 USD"), Copy receipt (dated, <see cref="ConversionReceiptFormatter"/>) and Create alert
/// (<see cref="PaletteDeepLinks.Alert"/>). Rows without a Details pair (multi-term, errors) are returned as is. Pure.
/// </summary>
public static class ResultCopyVariants
{
    /// <summary>The actions of <paramref name="row"/>, built from its Details pair; <paramref name="row"/> itself otherwise.</summary>
    /// <param name="row">Result row with its <see cref="PaletteRow.Details"/> seed.</param>
    /// <param name="adjustment">Adjustment of the rates (custom rate mention of the receipt); null = none.</param>
    /// <param name="info">Date and provider of the current rates, local time of the copy.</param>
    /// <param name="context">Culture and texts.</param>
    public static PaletteRow Apply(PaletteRow row, RateAdjustment? adjustment, ReceiptRatesInfo info, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(context);
        if (row.Kind != PaletteRowKind.Result || row.Details is not { } seed || seed.From == seed.To) return row;
        if (!double.IsFinite(seed.Rate) || seed.Rate <= 0) return row;

        IPaletteTexts texts = context.Texts;
        ConversionReceipt receipt = ReceiptOf(seed, adjustment, info);
        // The rate copy follows the separator of the copies (no grouping); the sentence and the receipt are grouped
        // display texts, kept in the display culture so that a forced comma is never mixed with a group separator.
        var extra = new List<PaletteAction>(4);
        // A single-pair result row already carries Copy Rate (moved from the former rate row): not added twice.
        if (!row.More.Any(a => a.Shortcut == PaletteShortcuts.CopyRate))
        {
            extra.Add(PaletteActions.Copy(texts.CopyRate, PaletteCopyTexts.Rate(seed.Rate, context.CopyCulture)) with { Shortcut = PaletteShortcuts.CopyRate });
        }
        extra.Add(PaletteActions.Copy(texts.CopySentence, ConversionReceiptFormatter.EquationLine(receipt, context.Culture)) with
        {
            Shortcut = PaletteShortcuts.CopySentence,
        });
        extra.Add(PaletteActions.Copy(texts.CopyReceipt, ConversionReceiptFormatter.Format(receipt, new PaletteReceiptTexts(texts), context.Culture)));
        if (PaletteDeepLinks.Alert(seed.From, seed.To, seed.MarketRate ?? seed.Rate) is { } alert)
        {
            extra.Add(new PaletteAction(PaletteActionKind.OpenLink, texts.CreateAlert, alert.OriginalString, seed.From, seed.To)
            {
                Shortcut = PaletteShortcuts.CreateAlert,
            });
        }
        return row with { More = [.. row.More, .. extra] };
    }

    /// <summary>
    /// Receipt of the Details pair: amount, shown rate (fee or custom rate included), rates date (past date of a dated
    /// conversion, otherwise that of the current rates), provider, fee and custom rate, local time of the copy.
    /// </summary>
    public static ConversionReceipt ReceiptOf(PaletteDetailsSeed seed, RateAdjustment? adjustment, ReceiptRatesInfo info)
    {
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(info);
        bool custom = seed.AsOf is null
            && adjustment is { IsNone: false } a
            && RateAdjuster.KindOf(seed.From.Value, seed.To.Value, a) == RateAdjustmentKind.Custom;
        return new ConversionReceipt(seed.Amount, seed.From.Value, seed.Converted, seed.To.Value)
        {
            Rate = seed.Rate,
            RatesDate = seed.AsOf ?? info.RatesDate,
            RatesSource = info.RatesSource,
            FeePercent = seed.FeePercent,
            UsesCustomRate = custom,
            IssuedAt = info.Now,
        };
    }
}
