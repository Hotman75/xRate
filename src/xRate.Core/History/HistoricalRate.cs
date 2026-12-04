namespace xRate.Core.History;

/// <summary>Rate of a pair at a past date (phase 7b §2.2): last rate published on or before the requested date.</summary>
/// <param name="Requested">Date asked for.</param>
/// <param name="Effective">Date of the rate actually used (≤ <paramref name="Requested"/>, e.g. Friday for a Sunday).</param>
/// <param name="Rate">Rate of 1 base in the quote currency.</param>
public sealed record HistoricalRate(DateOnly Requested, DateOnly Effective, double Rate)
{
    /// <summary>True when the rate is not dated of the requested day ("rate of Feb 29, 2024").</summary>
    public bool IsEarlier => Effective != Requested;
}
