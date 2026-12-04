namespace xRate.Core.Rates.Adjustments;

/// <summary>
/// Adjustments applied to the market rates of the displayed amounts (phase 7b §2.1): a fee in percent and custom
/// rates per pair. Applied to amounts only (rows, compact, palette, quick convert, clipboard, tooltip), never to the
/// chart, sparklines, change, alerts, widget or CSV.
/// </summary>
/// <param name="FeePercent">Fee in percent (−25 to +25): rate × (1 − fee / 100). 0 = no fee.</param>
/// <param name="CustomRates">Custom rates per pair (at most <see cref="Settings.AppPreferences.MaxCustomRates"/>).</param>
public sealed record RateAdjustment(double FeePercent, IReadOnlyList<CustomRate> CustomRates)
{
    /// <summary>No fee, no custom rate: market rates unchanged.</summary>
    public static RateAdjustment None { get; } = new(0, []);

    /// <summary>True when neither a fee nor a custom rate applies.</summary>
    public bool IsNone => FeePercent == 0 && CustomRates.Count == 0;

    /// <summary>
    /// Adjustment for rates of the given date: with a past date (dated mode), custom rates are ignored and only the
    /// dated market rate counts, the fee still applies (phase 7b review). Without a date, unchanged.
    /// </summary>
    public RateAdjustment ForDate(DateOnly? asOf) =>
        asOf is null || CustomRates.Count == 0 ? this : new(FeePercent, []);
}
