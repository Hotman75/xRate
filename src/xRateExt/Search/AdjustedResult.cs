using System.Collections.Generic;
using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;

namespace xRateExt.Search;

/// <summary>
/// Result of a convert intent over acquired rates, with the fee and custom rates of preferences.json applied
/// (phase 7b §2.1) and their tags ("incl. 2.5% fee", "custom rate", "rate of Mar 1, 2024"). Shared by the main page
/// and the result shown outside the page, so that both compute the same amounts.
/// </summary>
internal sealed record AdjustedResult(PaletteComputation Computation, IReadOnlyList<PaletteRow> Rows)
{
    /// <summary>Computes <paramref name="intent"/> over <paramref name="rates"/> adjusted by <paramref name="adjustment"/>.</summary>
    public static AdjustedResult Compute(
        PaletteIntent intent, PaletteContext context, PaletteRateSet rates, RateAdjustment adjustment, PaletteFavoritesState favorites)
    {
        // Dated set: custom rates ignored, only the dated market rate (with the fee) counts.
        adjustment = adjustment.ForDate(rates.AsOf);
        PaletteRateLookup lookup = PaletteAdjustments.Decorate(rates.Lookup, adjustment);
        PaletteComputation computation = PaletteCalculator.Compute(intent, context, lookup);
        IReadOnlyList<string> tags = PaletteAdjustments.Tags(rates, adjustment, context);
        return new AdjustedResult(computation, ConversionRowComposer.Result(intent, computation, context, favorites, tags));
    }
}
