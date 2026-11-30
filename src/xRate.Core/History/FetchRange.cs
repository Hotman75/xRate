namespace xRate.Core.History;

/// <summary>Date range to download (inclusive).</summary>
internal readonly record struct FetchRange(DateOnly From, DateOnly To);
