namespace xRate.Core.Settings;

/// <summary>"Preset" of the fee (phase 7b §2.1); values in <see cref="Rates.Adjustments.FeePresets"/>. Persisted by name.</summary>
public enum FeePreset
{
    /// <summary>No preset selected.</summary>
    None,

    /// <summary>Visa card (0.4 %).</summary>
    Visa,

    /// <summary>Mastercard (0.3 %).</summary>
    Mastercard,

    /// <summary>Bank (2.5 %).</summary>
    Bank,

    /// <summary>Percent typed by the user.</summary>
    Custom,
}
