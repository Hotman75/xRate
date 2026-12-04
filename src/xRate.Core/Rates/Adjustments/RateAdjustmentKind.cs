namespace xRate.Core.Rates.Adjustments;

/// <summary>Adjustment applied to the rate of one pair (see <see cref="RateAdjuster.KindOf"/>).</summary>
public enum RateAdjustmentKind
{
    /// <summary>Market rate, unchanged.</summary>
    None,

    /// <summary>Market rate with the fee of <see cref="RateAdjustment.FeePercent"/>.</summary>
    Fee,

    /// <summary>Custom rate of the pair (or its inverse); no fee on top.</summary>
    Custom,
}
