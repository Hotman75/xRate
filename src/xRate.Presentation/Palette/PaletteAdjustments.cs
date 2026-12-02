using System.Globalization;
using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Conversions;
using xRate.Presentation.Palette.Search;

namespace xRate.Presentation.Palette;

/// <summary>
/// Fee, custom rates and rate date of a palette result (phase 7b §2.1 and §2.2). Pure, no I/O.
/// <list type="bullet">
/// <item><see cref="Decorate"/> applies the <see cref="RateAdjustment"/> read in preferences.json to the rate lookup
/// given to <see cref="PaletteCalculator"/> (same rule as the app: custom rate both ways without fee, otherwise
/// rate × (1 − fee/100)).</item>
/// <item><see cref="Tags"/> builds the row tags: "incl. 2.5% fee", "custom rate", "rate of Mar 1, 2024".</item>
/// </list>
/// </summary>
public static class PaletteAdjustments
{
    /// <summary>Lookup with <paramref name="adjustment"/> applied; <paramref name="lookup"/> itself when there is none.</summary>
    public static PaletteRateLookup Decorate(PaletteRateLookup lookup, RateAdjustment? adjustment)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        if (adjustment is null || adjustment.IsNone) return lookup;

        Func<string, string, double?> wrapped = RateAdjuster.Wrap((from, to) => lookup(from, to), adjustment);
        return (from, to) => wrapped(from, to);
    }

    /// <summary>
    /// Tags of a result over <paramref name="pairs"/>: "custom rate" when a pair uses a custom rate, "incl. x% fee"
    /// when a pair takes the fee, then "rate of …" for a dated set (effective date when earlier, else requested date).
    /// Dated set: custom rates are ignored (only the dated market rate counts), the fee stays.
    /// </summary>
    public static IReadOnlyList<string> Tags(
        IReadOnlyList<PaletteRatePair> pairs, RateAdjustment? adjustment, DateOnly? asOf, DateOnly? effectiveDate, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        ArgumentNullException.ThrowIfNull(context);
        IPaletteTexts texts = context.Texts;
        var tags = new List<string>(3);
        adjustment = adjustment?.ForDate(asOf);

        if (adjustment is { IsNone: false })
        {
            bool custom = false, fee = false;
            foreach (var pair in pairs)
            {
                switch (RateAdjuster.KindOf(pair.From.Value, pair.To.Value, adjustment))
                {
                    case RateAdjustmentKind.Custom: custom = true; break;
                    case RateAdjustmentKind.Fee: fee = true; break;
                }
            }
            if (custom) tags.Add(texts.TagCustomRate);
            if (fee) tags.Add(texts.TagFee(FormatPercent(adjustment.FeePercent, context.Culture)));
        }

        if (asOf is { } requested)
        {
            tags.Add(texts.TagRateOf(ConversionDateFormatter.LongDate(effectiveDate ?? requested, context.Culture)));
        }
        return tags;
    }

    /// <summary>Tags of a result over <paramref name="rates"/> (pairs, date and effective date of the set).</summary>
    public static IReadOnlyList<string> Tags(PaletteRateSet rates, RateAdjustment? adjustment, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(rates);
        return Tags(rates.Pairs, adjustment, rates.AsOf, rates.EffectiveDate, context);
    }

    /// <summary>Fee percentage as shown in the tag ("2.5", "0.4"; culture decimal separator).</summary>
    public static string FormatPercent(double percent, CultureInfo culture) =>
        percent.ToString("0.##", culture ?? CultureInfo.InvariantCulture);
}
