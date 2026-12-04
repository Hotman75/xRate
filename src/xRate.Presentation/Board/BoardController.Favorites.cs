using xRate.Core.Currencies;
using xRate.Core.Models;
using xRate.Core.Settings;

namespace xRate.Presentation.Board;

/// <summary>
/// Favorites management (add, remove, move) and conditional refresh.
/// <see cref="FavoritesManager"/> rules applied to a copy of the displayed state, then the same operation
/// is persisted via <see cref="PreferencesUpdater"/>. Commands on the UI thread, like the rest of the controller.
/// </summary>
public sealed partial class BoardController
{
    // Temporary currencies promoted by AddFavorite whose write has not ended yet (see RestoreRefusedPromotions).
    private readonly List<CurrencyCode> _pendingPromotions = [];

    public AddFavoriteResult AddFavorite(CurrencyCode code)
    {
        if (_disposed) return AddFavoriteResult.InvalidCode;

        var scratch = CreateFavoritesScratch();
        var result = new FavoritesManager(scratch).Add(code.Value);
        if (result != AddFavoriteResult.Added) return result;

        _favorites = ResolveFavorites(scratch.Favorites);
        string value = scratch.Favorites[^1];
        // A temporary currency is promoted (it leaves the temporaries; selection and pin stay on it).
        bool promoted = PruneTemporaries();
        // Kept until the write ends: if the file refuses the favorite, the currency returns to the temporaries.
        if (promoted && CurrencyCode.TryParse(value, out var promotedCode)) _pendingPromotions.Add(promotedCode);
        bool selectNew = _selected is null || (promoted && _selected == ResolveSelected(value));
        if (selectNew)
        {
            _selected = ResolveSelected(value);
            _lastFavoriteSelected = _selected;
        }

        PersistFavorites(p =>
        {
            var manager = new FavoritesManager(p);
            var added = manager.Add(value);
            if (added != AddFavoriteResult.Added)
            {
                // File modified in the meantime (limit reached, duplicate...): the display is realigned at the end of the write.
                System.Diagnostics.Debug.WriteLine($"BoardController: favorite {value} not persisted ({added}).");
                MarkFavoritesPersistRejected();
            }
            if (selectNew) manager.Select(value);
        });
        Publish();
        // A promoted currency already has its curve.
        if (!promoted) StartSparklines();
        return result;
    }

    public bool RemoveFavorite(CurrencyCode code)
    {
        if (_disposed) return false;
        int index = IndexOfFavorite(code);
        if (index < 0) return false;

        bool wasSelected = _selected == code;
        if (_pin is { } pin && pin.Code == code) DropPin();
        // Removed by the user: never brought back as a temporary currency.
        _pendingPromotions.Remove(code);

        _favorites.RemoveAt(index);
        if (wasSelected)
        {
            // The selection moves to the row that takes the removed one's place, otherwise to the previous one
            // (with no favorite left: the first temporary currency, if any).
            _selected = _favorites.Count == 0
                ? (_temporaries.Count > 0 ? _temporaries.Items[0].Code : null)
                : _favorites[Math.Min(index, _favorites.Count - 1)].Code;
        }
        if (_lastFavoriteSelected == code || wasSelected)
        {
            _lastFavoriteSelected = _selected is { } next && IndexOfFavorite(next) >= 0 ? next : null;
        }

        string removed = code.Value;
        string? selected = wasSelected && _selected is { } s && IndexOfFavorite(s) >= 0 ? s.Value : null;
        PersistFavorites(p =>
        {
            var manager = new FavoritesManager(p);
            manager.Remove(removed);
            if (selected is not null) manager.Select(selected);
        });
        // The curves already loaded cover the remaining favorites: nothing to reload.
        Publish();
        return true;
    }

    public bool MoveFavorite(int fromIndex, int toIndex)
    {
        if (_disposed) return false;
        if ((uint)fromIndex >= (uint)_favorites.Count || (uint)toIndex >= (uint)_favorites.Count) return false;
        if (fromIndex == toIndex) return true;

        var item = _favorites[fromIndex];
        _favorites.RemoveAt(fromIndex);
        _favorites.Insert(toIndex, item);

        // Persisted by code (the displayed index may differ from the file's if the latter contains discarded entries).
        string moved = item.Code.Value;
        string? anchor = toIndex > 0 ? _favorites[toIndex - 1].Code.Value : null;
        PersistFavorites(p =>
        {
            if (!MoveAfter(new FavoritesManager(p), moved, anchor)) MarkFavoritesPersistRejected();
        });
        Publish();
        return true;
    }

    public async Task<bool> RefreshIfStaleAsync(CancellationToken ct = default)
    {
        if (_disposed || !AreRatesStale()) return false;
        // Already running (service sync or RefreshAsync): its result will be published, no need to restart.
        if (_rates.IsSyncing || Volatile.Read(ref _refreshing) > 0) return false;
        await RefreshAsync(ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>Same staleness rule as conversions served from the cache.</summary>
    private bool AreRatesStale()
    {
        var clock = _options.TimeProvider ?? TimeProvider.System;
        var cached = new ConversionResult { Source = RateSource.Cache, FetchedAtUtc = _rates.LastSyncUtc };
        return cached.IsStaleAt(clock.GetUtcNow().UtcDateTime);
    }

    /// <summary>
    /// Takes the temporary currencies promoted by <see cref="AddFavorite"/> since the last end of write (oldest first).
    /// Called once all the writes ended: they are then either favorites in the file or refused.
    /// </summary>
    private List<CurrencyCode> TakePendingPromotions()
    {
        if (_pendingPromotions.Count == 0) return [];
        var taken = new List<CurrencyCode>(_pendingPromotions);
        _pendingPromotions.Clear();
        return taken;
    }

    /// <summary>
    /// A promoted temporary currency the file did not keep as a favorite (limit reached meanwhile, write failed) returns
    /// at the head of the temporaries, so it does not vanish; the selection stays on it. Called by
    /// <see cref="SyncFavoritesFromPreferences"/> once the favorites follow the file, before the selection is checked.
    /// </summary>
    private void RestoreRefusedPromotions(IReadOnlyList<CurrencyCode> promotions)
    {
        // Oldest first: the latest promoted ends at the head, as when it was shown.
        foreach (var code in promotions)
        {
            if (code == _source || IndexOfFavorite(code) >= 0) continue;
            if (_temporaries.AddFirst(InfoOf(code)))
            {
                _temporaryLimitReached = false;
                continue;
            }
            if (!_temporaries.Contains(code))
            {
                System.Diagnostics.Debug.WriteLine($"BoardController: refused favorite {code.Value} not restored (temporaries full).");
            }
        }
    }

    /// <summary>Copy of the displayed state (source, favorites, selection) on which to apply <see cref="FavoritesManager"/>.</summary>
    private AppPreferences CreateFavoritesScratch() => new()
    {
        SourceCurrency = _source.Value,
        Favorites = _favorites.Select(f => f.Code.Value).ToList(),
        SelectedFavorite = SelectedFavorite()?.Value,
    };

    /// <summary>
    /// Places <paramref name="moved"/> right after <paramref name="anchor"/> (at the head if null).
    /// False if the file does not allow the move (currency or anchor missing, index refused).
    /// </summary>
    private static bool MoveAfter(FavoritesManager manager, string moved, string? anchor)
    {
        var list = manager.Favorites;
        int from = IndexOfCode(list, moved);
        if (from < 0)
        {
            System.Diagnostics.Debug.WriteLine($"BoardController: move of {moved} not persisted (absent from preferences).");
            return false;
        }

        int anchorIndex = anchor is null ? -1 : IndexOfCode(list, anchor);
        if (anchor is not null && anchorIndex < 0)
        {
            System.Diagnostics.Debug.WriteLine($"BoardController: move of {moved} not persisted (anchor {anchor} absent).");
            return false;
        }

        int to = anchorIndex < from ? anchorIndex + 1 : anchorIndex;
        if (!manager.Move(from, to))
        {
            System.Diagnostics.Debug.WriteLine($"BoardController: move of {moved} to {to} refused.");
            return false;
        }
        return true;
    }

    private static int IndexOfCode(IReadOnlyList<string> list, string code)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], code, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }
}
