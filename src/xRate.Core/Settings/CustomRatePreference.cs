namespace xRate.Core.Settings;

/// <summary>Custom rate of one pair (phase 7b §2.1): "1 <see cref="Base"/> = <see cref="Rate"/> <see cref="Quote"/>".</summary>
public sealed class CustomRatePreference
{
    /// <summary>Base currency code.</summary>
    public string Base { get; set; } = string.Empty;

    /// <summary>Quote currency code (different from <see cref="Base"/>).</summary>
    public string Quote { get; set; } = string.Empty;

    /// <summary>Rate, finite and strictly positive.</summary>
    public double Rate { get; set; }
}
