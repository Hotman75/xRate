using xRate.Core.Settings;

namespace xRate.Core.Rates.Adjustments;

/// <summary>
/// Typical fees of the "Preset" list (phase 7b §2.1, "Typical values. Check your bank's terms."), in percent.
/// Matches <see cref="Settings.FeePreset"/>.
/// </summary>
public static class FeePresets
{
    /// <summary>Visa card: 0.4 %.</summary>
    public const double Visa = 0.4;

    /// <summary>Mastercard: 0.3 %.</summary>
    public const double Mastercard = 0.3;

    /// <summary>Bank transfer or bank card abroad: 2.5 %.</summary>
    public const double Bank = 2.5;

    /// <summary>Percent of <paramref name="preset"/>; null for <see cref="FeePreset.None"/>, <see cref="FeePreset.Custom"/> and unknown values.</summary>
    public static double? PercentOf(FeePreset preset) => preset switch
    {
        FeePreset.Visa => Visa,
        FeePreset.Mastercard => Mastercard,
        FeePreset.Bank => Bank,
        _ => null,
    };

    /// <summary>
    /// Preset matching <paramref name="percent"/> exactly (Visa, Mastercard, Bank); <see cref="FeePreset.None"/> for 0,
    /// <see cref="FeePreset.Custom"/> otherwise.
    /// </summary>
    public static FeePreset PresetOf(double percent)
    {
        if (percent == 0) return FeePreset.None;
        if (percent == Visa) return FeePreset.Visa;
        if (percent == Mastercard) return FeePreset.Mastercard;
        if (percent == Bank) return FeePreset.Bank;
        return FeePreset.Custom;
    }

    /// <summary>
    /// Fee to apply for <paramref name="fees"/>: 0 when disabled or null; the value of a known preset, otherwise
    /// <see cref="FeePreferences.Percent"/> (clamped to <see cref="FeePreferences.MinPercent"/>..<see cref="FeePreferences.MaxPercent"/>,
    /// 0 when not finite).
    /// </summary>
    public static double EffectivePercent(FeePreferences? fees)
    {
        if (fees is null || !fees.Enabled) return 0;
        if (PercentOf(fees.Preset) is { } preset) return preset;
        return double.IsFinite(fees.Percent) ? Math.Clamp(fees.Percent, FeePreferences.MinPercent, FeePreferences.MaxPercent) : 0;
    }
}
