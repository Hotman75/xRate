using System.Collections.Generic;
using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Palette;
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
    /// <summary>Computes <paramref name="intent"/> over <paramref name="rates"/> adjusted by <paramref name="adjustment"/>.</summary>
    /// <param name="withPairActions">History and Swap currencies on the rows of a single pair (main page).</param>
    public static AdjustedResult Compute(
        PaletteIntent intent, PaletteContext context, PaletteRateSet rates, RateAdjustment adjustment, PaletteFavoritesState favorites,
        bool withPairActions = false)
    {
        PaletteResult result = PaletteResultComposer.Compose(intent, context, rates, adjustment, favorites, withPairActions);
        return new AdjustedResult(result.Computation, result.Rows, result.TargetRows);
    }
}
