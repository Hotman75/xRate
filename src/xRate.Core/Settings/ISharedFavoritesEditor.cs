namespace xRate.Core.Settings;

/// <summary>
/// Targeted edit of the favorites in preferences.json, shared by the app and the Command Palette extension.
/// Re-reads the file, applies the <see cref="FavoritesManager"/> rules, rewrites only the <c>Favorites</c> and
/// <c>SelectedFavorite</c> nodes through <see cref="Helpers.AtomicFile"/> and keeps unknown fields.
/// Never creates the file: <see cref="SharedFavoriteEditResult.Unavailable"/> when it is missing, unreadable
/// or has a <c>SchemaVersion</c> greater than <see cref="AppPreferences.CurrentSchemaVersion"/>.
/// </summary>
public interface ISharedFavoritesEditor
{
    /// <summary>Adds <paramref name="code"/> at the end of the favorites.</summary>
    Task<SharedFavoriteEditResult> AddAsync(string? code, CancellationToken ct = default);

    /// <summary>Removes <paramref name="code"/> from the favorites (and from <c>SelectedFavorite</c> if selected).</summary>
    Task<SharedFavoriteEditResult> RemoveAsync(string? code, CancellationToken ct = default);

    /// <summary>
    /// Lot E (E6): moves <paramref name="code"/> by <paramref name="offset"/> places in the favorites (-1 = up, +1 = down).
    /// <see cref="SharedFavoriteEditResult.Moved"/>, <see cref="SharedFavoriteEditResult.AtEdge"/> (already first or last,
    /// file untouched) or <see cref="SharedFavoriteEditResult.NotPresent"/>.
    /// </summary>
    Task<SharedFavoriteEditResult> MoveAsync(string? code, int offset, CancellationToken ct = default);
}
