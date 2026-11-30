namespace xRate.Core.Settings;

/// <summary>Source currency and suggested favorites for a region (first launch).</summary>
public sealed record RegionSuggestion(string SourceCurrency, IReadOnlyList<string> Favorites);
