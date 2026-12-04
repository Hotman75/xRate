using xRate.Core.Services;

namespace xRate.Core.Settings;

/// <summary>
/// Règles de gestion de la devise source et des favorites d'un <see cref="AppPreferences"/>
/// (modifié en place, à sauvegarder par l'appelant) : au plus <see cref="AppPreferences.MaxFavorites"/>,
/// pas de doublon, jamais la source, codes validés par <see cref="CurrencyService.IsValidCurrencyCode"/>.
/// </summary>
public sealed class FavoritesManager
{
    private readonly AppPreferences _preferences;

    public FavoritesManager(AppPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        _preferences = preferences;
        _preferences.Favorites ??= [];
    }

    public string Source => _preferences.SourceCurrency;

    public IReadOnlyList<string> Favorites => _preferences.Favorites;

    public bool CanAdd => _preferences.Favorites.Count < AppPreferences.MaxFavorites;

    /// <summary>Favorite shown in the chart: the selected one if still present, otherwise the first (null if none).</summary>
    public string? EffectiveSelected =>
        _preferences.SelectedFavorite is { } selected && Contains(selected)
            ? selected
            : _preferences.Favorites.FirstOrDefault();

    public AddFavoriteResult Add(string? code)
    {
        var normalized = NormalizeCode(code);
        if (normalized == null) return AddFavoriteResult.InvalidCode;
        if (IsSameCode(normalized, Source)) return AddFavoriteResult.IsSource;
        if (Contains(normalized)) return AddFavoriteResult.AlreadyPresent;
        if (!CanAdd) return AddFavoriteResult.LimitReached;

        _preferences.Favorites.Add(normalized);
        return AddFavoriteResult.Added;
    }

    public bool Remove(string? code)
    {
        int index = IndexOf(code);
        if (index < 0) return false;

        string removed = _preferences.Favorites[index];
        _preferences.Favorites.RemoveAt(index);
        _preferences.CompareSelection?.RemoveAll(c => IsSameCode(c, removed));
        EnsureSelectionValid();
        return true;
    }

    /// <summary>Moves the favorite at <paramref name="fromIndex"/> to <paramref name="toIndex"/> (reordering).</summary>
    public bool Move(int fromIndex, int toIndex)
    {
        var list = _preferences.Favorites;
        if ((uint)fromIndex >= (uint)list.Count || (uint)toIndex >= (uint)list.Count) return false;
        if (fromIndex == toIndex) return true;

        var item = list[fromIndex];
        list.RemoveAt(fromIndex);
        list.Insert(toIndex, item);
        return true;
    }

    /// <summary>Selects the favorite shown in the history chart.</summary>
    public bool Select(string? code)
    {
        int index = IndexOf(code);
        if (index < 0) return false;

        _preferences.SelectedFavorite = _preferences.Favorites[index];
        return true;
    }

    /// <summary>
    /// Changes the source currency. If the new source was a favorite, it is replaced in place by
    /// the old source (swap), and the selection follows (selected favorite and Compare choice,
    /// <see cref="AppPreferences.CompareSelection"/>).
    /// </summary>
    public bool SetSource(string? code)
    {
        var normalized = NormalizeCode(code);
        if (normalized == null) return false;

        string oldSource = Source;
        if (IsSameCode(normalized, oldSource)) return true;

        int index = IndexOf(normalized);
        if (index >= 0)
        {
            _preferences.Favorites[index] = oldSource;
            if (IsSameCode(_preferences.SelectedFavorite, normalized))
                _preferences.SelectedFavorite = oldSource;
            // The old source takes the place of the favorite in the Compare choice too.
            ReplaceInCompareSelection(normalized, oldSource);
        }

        _preferences.SourceCurrency = normalized;
        EnsureSelectionValid();
        return true;
    }

    /// <summary>
    /// Repairs the favorites (e.g. after loading an edited file): invalid codes, duplicates and the
    /// source removed, limit applied, selection reset to the first favorite if no longer present.
    /// </summary>
    public void Normalize()
    {
        _preferences.SourceCurrency = NormalizeCode(_preferences.SourceCurrency) ?? new AppPreferences().SourceCurrency;

        var cleaned = new List<string>(Math.Min(_preferences.Favorites.Count, AppPreferences.MaxFavorites));
        foreach (var raw in _preferences.Favorites)
        {
            var code = NormalizeCode(raw);
            if (code == null || IsSameCode(code, Source) || cleaned.Contains(code, StringComparer.OrdinalIgnoreCase)) continue;
            cleaned.Add(code);
            if (cleaned.Count == AppPreferences.MaxFavorites) break;
        }
        _preferences.Favorites = cleaned;

        if (_preferences.SelectedFavorite != null)
            _preferences.SelectedFavorite = NormalizeCode(_preferences.SelectedFavorite);
        EnsureSelectionValid();
    }

    /// <summary>Trimmed, upper-case code if valid, otherwise null.</summary>
    public static string? NormalizeCode(string? code)
    {
        var normalized = code?.Trim().ToUpperInvariant();
        return CurrencyService.IsValidCurrencyCode(normalized) ? normalized : null;
    }

    private void ReplaceInCompareSelection(string oldCode, string newCode)
    {
        if (_preferences.CompareSelection is not { } selection) return;
        int index = selection.FindIndex(c => IsSameCode(c, oldCode));
        if (index >= 0) selection[index] = newCode;
    }

    private void EnsureSelectionValid()
    {
        if (_preferences.SelectedFavorite is { } selected && !Contains(selected))
            _preferences.SelectedFavorite = _preferences.Favorites.FirstOrDefault();
    }

    private bool Contains(string code) => IndexOf(code) >= 0;

    private int IndexOf(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return -1;
        string trimmed = code.Trim();
        return _preferences.Favorites.FindIndex(f => IsSameCode(f, trimmed));
    }

    private static bool IsSameCode(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
