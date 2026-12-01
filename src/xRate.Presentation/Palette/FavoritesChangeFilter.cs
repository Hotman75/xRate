using xRate.Core.Settings;

namespace xRate.Presentation.Palette;

/// <summary>
/// Tells whether a preferences.json change matters to the palette pages: only <see cref="AppPreferences.Favorites"/>,
/// <see cref="AppPreferences.SourceCurrency"/>, <see cref="AppPreferences.SelectedFavorite"/> and the availability of
/// the file (created or deleted). Window placement, theme, chart or onboarding changes are ignored, so the pages are
/// not redrawn on every write of the app. Thread-safe.
/// </summary>
public sealed class FavoritesChangeFilter
{
    private readonly object _gate = new();
    private Snapshot? _last;

    /// <summary>Records the current state without reporting a change (state when the pages subscribe).</summary>
    public void Prime(AppPreferences preferences, bool available)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        var snapshot = Snapshot.Of(preferences, available);
        lock (_gate) _last = snapshot;
    }

    /// <summary>
    /// Records the new state; true when it differs from the previous one on a field the pages show
    /// (always true on the first call when <see cref="Prime"/> was not called).
    /// </summary>
    public bool Update(AppPreferences preferences, bool available)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        var snapshot = Snapshot.Of(preferences, available);
        lock (_gate)
        {
            bool changed = _last is null || !_last.SameAs(snapshot);
            _last = snapshot;
            return changed;
        }
    }

    private sealed record Snapshot(bool Available, string Source, string[] Favorites, string? Selected)
    {
        public static Snapshot Of(AppPreferences p, bool available) => new(
            available,
            p.SourceCurrency ?? string.Empty,
            p.Favorites is { } favorites ? [.. favorites] : [],
            p.SelectedFavorite);

        public bool SameAs(Snapshot other) =>
            Available == other.Available
            && string.Equals(Source, other.Source, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Selected, other.Selected, StringComparison.OrdinalIgnoreCase)
            && Favorites.SequenceEqual(other.Favorites, StringComparer.OrdinalIgnoreCase);
    }
}
