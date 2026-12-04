namespace xRate.Core.Settings;

/// <summary>
/// Choices of the Compare chart (docs/v2/RETOURS-TESTS.md §1.2), read by <see cref="ComparisonSelection"/>.
/// Immutable: the rules return a new instance.
/// </summary>
/// <param name="Favorites">
/// Favorites left on (<see cref="AppPreferences.CompareSelection"/>); null = no explicit choice (« the first four »).
/// </param>
/// <param name="TemporariesOff">Temporary currencies turned off during the session (never persisted).</param>
public sealed record ComparisonChoice(IReadOnlyList<string>? Favorites, IReadOnlyCollection<string> TemporariesOff)
{
    /// <summary>No explicit choice, no temporary currency turned off.</summary>
    public static ComparisonChoice Default { get; } = new(null, []);

    /// <summary>True when <paramref name="code"/> is in <see cref="Favorites"/> (case ignored; false without choice).</summary>
    public bool HasFavorite(string code) => Favorites is { } favorites && ComparisonSelection.ContainsCode(favorites, code);

    /// <summary>True when the temporary currency <paramref name="code"/> was turned off (case ignored).</summary>
    public bool IsTemporaryOff(string code) => ComparisonSelection.ContainsCode(TemporariesOff, code);
}
