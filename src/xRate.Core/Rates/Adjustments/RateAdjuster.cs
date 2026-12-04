namespace xRate.Core.Rates.Adjustments;

/// <summary>
/// Applies a <see cref="RateAdjustment"/> to a rate lookup (<c>(from, to) → rate</c>, null when unknown), phase 7b §2.1:
/// custom rate of the pair (or 1 / rate for the inverse pair) first, otherwise market rate × (1 − fee / 100).
/// A custom rate never gets the fee on top. Codes are compared case-insensitively; a currency converted to itself
/// is never adjusted.
/// </summary>
public static class RateAdjuster
{
    /// <summary>Lookup returning the adjusted rates of <paramref name="lookup"/>.</summary>
    /// <param name="lookup">Market rates: (from, to) → rate of 1 from in to; null when unknown.</param>
    /// <param name="adjustment">Fee and custom rates.</param>
    /// <returns><paramref name="lookup"/> itself when <paramref name="adjustment"/> is <see cref="RateAdjustment.IsNone"/>.</returns>
    public static Func<string, string, double?> Wrap(Func<string, string, double?> lookup, RateAdjustment adjustment)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        ArgumentNullException.ThrowIfNull(adjustment);
        if (adjustment.IsNone) return lookup;

        var custom = CustomTable(adjustment);
        double factor = 1 - adjustment.FeePercent / 100;
        bool hasFee = adjustment.FeePercent != 0;

        return (from, to) =>
        {
            if (from is null || to is null || string.Equals(from, to, StringComparison.OrdinalIgnoreCase)) return lookup(from!, to!);
            if (custom.TryGetValue(Key(from, to), out double rate)) return rate;

            double? market = lookup(from, to);
            if (market is not { } value || !hasFee) return market;
            return value * factor;
        };
    }

    /// <summary>Adjustment applied by <see cref="Wrap"/> to the pair <paramref name="from"/> → <paramref name="to"/>.</summary>
    public static RateAdjustmentKind KindOf(string from, string to, RateAdjustment adjustment)
    {
        ArgumentNullException.ThrowIfNull(adjustment);
        if (adjustment.IsNone || from is null || to is null || string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
            return RateAdjustmentKind.None;

        foreach (var rate in adjustment.CustomRates)
        {
            if (Matches(rate, from, to) || Matches(rate, to, from)) return RateAdjustmentKind.Custom;
        }
        return adjustment.FeePercent != 0 ? RateAdjustmentKind.Fee : RateAdjustmentKind.None;
    }

    /// <summary>Custom rates in both directions (the first entry of a pair wins, like the sanitizer).</summary>
    private static Dictionary<string, double> CustomTable(RateAdjustment adjustment)
    {
        var table = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var rate in adjustment.CustomRates)
        {
            if (rate is null || rate.Base.IsEmpty || rate.Quote.IsEmpty || rate.Base == rate.Quote) continue;
            if (!double.IsFinite(rate.Rate) || rate.Rate <= 0) continue;
            table.TryAdd(Key(rate.Base.Value, rate.Quote.Value), rate.Rate);
            table.TryAdd(Key(rate.Quote.Value, rate.Base.Value), 1 / rate.Rate);
        }
        return table;
    }

    private static bool Matches(CustomRate rate, string from, string to) =>
        rate is not null
        && string.Equals(rate.Base.Value, from, StringComparison.OrdinalIgnoreCase)
        && string.Equals(rate.Quote.Value, to, StringComparison.OrdinalIgnoreCase)
        && double.IsFinite(rate.Rate) && rate.Rate > 0;

    private static string Key(string from, string to) =>
        string.Concat(from.Trim().ToUpperInvariant(), "|", to.Trim().ToUpperInvariant());
}
