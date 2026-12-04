using xRate.Core.Currencies;
using xRate.Core.Settings;

namespace xRate.Core.Rates.Adjustments;

/// <summary>
/// <see cref="RateAdjustment"/> of the preferences (phase 7b §2.1): fee of <see cref="FeePresets.EffectivePercent"/>
/// (0 when disabled) and the valid custom rates (invalid codes or rates skipped).
/// Shared by the app and the Command Palette extension (which reads preferences.json).
/// </summary>
public static class RateAdjustmentFactory
{
    /// <summary>Adjustment of <paramref name="preferences"/>; <see cref="RateAdjustment.None"/> when nothing applies.</summary>
    public static RateAdjustment FromPreferences(AppPreferences? preferences)
    {
        if (preferences is null) return RateAdjustment.None;

        double fee = FeePresets.EffectivePercent(preferences.Fees);
        var rates = new List<CustomRate>();
        if (preferences.CustomRates is { } custom)
        {
            foreach (var rate in custom)
            {
                if (rate is null || !double.IsFinite(rate.Rate) || rate.Rate <= 0) continue;
                if (!CurrencyCode.TryParse(rate.Base, out var @base) || !CurrencyCode.TryParse(rate.Quote, out var quote)) continue;
                if (@base == quote) continue;
                rates.Add(new CustomRate(@base, quote, rate.Rate));
            }
        }

        return fee == 0 && rates.Count == 0 ? RateAdjustment.None : new RateAdjustment(fee, rates);
    }
}
