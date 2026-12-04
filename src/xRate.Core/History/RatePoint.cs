namespace xRate.Core.History;

/// <summary>Rate of a pair on a given date (start of the bucket for weekly/monthly series).</summary>
public readonly record struct RatePoint(DateOnly Date, double Rate);
