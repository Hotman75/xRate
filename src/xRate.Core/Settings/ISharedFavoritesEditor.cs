namespace xRate.Core.Settings;

/// <summary>
/// Targeted edit of the favorites in preferences.json, shared by the app and the Command Palette extension.
/// Re-reads the file, applies the <see cref="FavoritesManager"/> rules, rewrites only the <c>Favorites</c> and
/// <c>SelectedFavorite</c> nodes (plus <c>SourceCurrency</c> for <see cref="SetDefaultPairAsync"/>) through
/// <see cref="Helpers.AtomicFile"/> and keeps unknown fields.
/// Never creates the file (unless the services were built with
/// <see cref="Hosting.CoreServicesOptions.CreatePreferencesOnFirstEdit"/>: a missing file is then created from the
/// initial preferences): <see cref="SharedFavoriteEditResult.Unavailable"/> when it is missing, unreadable
/// or has a <c>SchemaVersion</c> greater than <see cref="AppPreferences.CurrentSchemaVersion"/>.
/// </summary>
public interface ISharedFavoritesEditor
{
    /// <summary>Adds <paramref name="code"/> at the end of the favorites.</summary>
    Task<SharedFavoriteEditResult> AddAsync(string? code, CancellationToken ct = default);

    /// <summary>Removes <paramref name="code"/> from the favorites (and from <c>SelectedFavorite</c> if selected).</summary>
    Task<SharedFavoriteEditResult> RemoveAsync(string? code, CancellationToken ct = default);

    /// <summary>
    /// Moves <paramref name="code"/> by <paramref name="offset"/> places in the favorites (-1 = up, +1 = down).
    /// <see cref="SharedFavoriteEditResult.Moved"/>, <see cref="SharedFavoriteEditResult.AtEdge"/> (already first or last,
    /// file untouched) or <see cref="SharedFavoriteEditResult.NotPresent"/>.
    /// </summary>
    Task<SharedFavoriteEditResult> MoveAsync(string? code, int offset, CancellationToken ct = default);

    /// <summary>
    /// Makes <paramref name="source"/> → <paramref name="target"/> the default pair (the one the Command Palette extension
    /// resolves, <see cref="DefaultPairResolver"/>): <paramref name="source"/> becomes the source currency (rule of
    /// <see cref="FavoritesManager.SetSource"/>: a favorite equal to it is swapped with the old source), then
    /// <paramref name="target"/> becomes the first favorite (moved there, or added then moved). Same code twice: only the
    /// source changes. <see cref="SharedFavoriteEditResult.DefaultPairSet"/>, or
    /// <see cref="SharedFavoriteEditResult.LimitReached"/> when the target would need a new favorite and the list is full
    /// (nothing written, the source neither).
    /// </summary>
    Task<SharedFavoriteEditResult> SetDefaultPairAsync(string? source, string? target, CancellationToken ct = default);
}
