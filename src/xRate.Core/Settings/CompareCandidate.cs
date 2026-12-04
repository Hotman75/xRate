namespace xRate.Core.Settings;

/// <summary>
/// One currency shown in the list and offered to the Compare chart (docs/v2/RETOURS-TESTS.md §1.2): a favorite or a
/// temporary currency, source excluded. Candidates are given in list order.
/// </summary>
/// <param name="Code">Currency code ("USD"; case ignored by <see cref="ComparisonSelection"/>).</param>
/// <param name="IsTemporary">True for a temporary (session-only) currency, false for a favorite.</param>
public readonly record struct CompareCandidate(string Code, bool IsTemporary);
