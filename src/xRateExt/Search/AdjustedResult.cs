using System;
using System.Collections.Generic;
using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Conversions;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Markup;
using xRate.Presentation.Palette.Search;

namespace xRateExt.Search;

/// <summary>
/// Result of a convert intent over acquired rates, with the fee and custom rates of preferences.json applied
/// and their tags ("incl. 2.5% fee", "custom rate", "rate of Mar 1, 2024"). Shared by the main page
/// and the result shown outside the page, so that both compute the same amounts.
/// Several targets give one row per target (<paramref name="TargetRows"/>), the other reading of an ambiguous number
/// one more row (<see cref="PaletteResultComposer"/>).
/// </summary>
internal sealed record AdjustedResult(PaletteComputation Computation, IReadOnlyList<PaletteRow> Rows, IReadOnlyList<PaletteRow> TargetRows)
{
    /// <summary>Main row of each target by target index, null for a target that did not convert (<see cref="PaletteResult.TargetSlots"/>).</summary>
    public IReadOnlyList<PaletteRow?> TargetSlots { get; init; } = [];

    /// <summary>Computes <paramref name="intent"/> over <paramref name="rates"/> adjusted by <paramref name="adjustment"/>.</summary>
    /// <param name="withPairActions">History, Swap currencies and the copy variants on the rows of a single pair (main page).</param>
    public static AdjustedResult Compute(
        PaletteIntent intent, PaletteContext context, PaletteRateSet rates, RateAdjustment adjustment, PaletteFavoritesState favorites,
        bool withPairActions = false)
    {
        // Main page: copy rate / sentence / receipt and Create alert on the rows of a single pair, dated with the current rates.
        ReceiptRatesInfo? receipt = withPairActions
            ? new ReceiptRatesInfo(rates.Sync?.RatesDate, rates.Sync?.SourceName, DateTimeOffset.Now)
            : null;
        PaletteResult result = PaletteResultComposer.Compose(intent, context, rates, adjustment, favorites, withPairActions, receipt);
        return new AdjustedResult(result.Computation, result.Rows, result.TargetRows) { TargetSlots = result.TargetSlots };
    }

    /// <summary>
    /// Bank markup of <paramref name="intent"/> (<see cref="PaletteIntent.BankMarkup"/> set) over the plain market rate
    /// of <paramref name="rates"/>: neither the fee nor a custom rate applies. One target only, so no extra target slot.
    /// </summary>
    public static AdjustedResult ComputeBankMarkup(PaletteIntent intent, PaletteContext context, PaletteRateSet rates)
    {
        PaletteComputation computation = PaletteCalculator.Compute(intent, context, rates.Lookup);
        IReadOnlyList<PaletteRow> rows = BankMarkupRowComposer.Compose(intent, context, rates);
        return new AdjustedResult(computation, rows, []);
    }
}
