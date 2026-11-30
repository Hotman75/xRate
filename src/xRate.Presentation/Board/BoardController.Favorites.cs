using xRate.Core.Currencies;
using xRate.Core.Models;
using xRate.Core.Settings;

namespace xRate.Presentation.Board;

/// <summary>
/// Gestion des favorites (ajout, retrait, déplacement) et rafraîchissement conditionnel.
/// Règles de <see cref="FavoritesManager"/> appliquées à une copie de l'état affiché, puis la même opération
/// est persistée via <see cref="PreferencesUpdater"/>. Commandes sur le thread UI, comme le reste du contrôleur.
/// </summary>
public sealed partial class BoardController
{
    public AddFavoriteResult AddFavorite(CurrencyCode code)
    {
        if (_disposed) return AddFavoriteResult.InvalidCode;

        var scratch = CreateFavoritesScratch();
        var result = new FavoritesManager(scratch).Add(code.Value);
        if (result != AddFavoriteResult.Added) return result;

        _favorites = ResolveFavorites(scratch.Favorites);
        string value = scratch.Favorites[^1];
        bool selectNew = _selected is null;
        if (selectNew) _selected = ResolveSelected(value);

        PersistFavorites(p =>
        {
            var manager = new FavoritesManager(p);
            var added = manager.Add(value);
            if (added != AddFavoriteResult.Added)
            {
                // Fichier modifié entre-temps (limite atteinte, doublon…) : l'affichage est recalé à la fin de l'écriture.
                System.Diagnostics.Debug.WriteLine($"BoardController: favorite {value} not persisted ({added}).");
                MarkFavoritesPersistRejected();
            }
            if (selectNew) manager.Select(value);
        });
        Publish();
        StartSparklines();
        return result;
    }

    public bool RemoveFavorite(CurrencyCode code)
    {
        if (_disposed) return false;
        int index = IndexOfFavorite(code);
        if (index < 0) return false;

        bool wasSelected = _selected == code;
        if (_pin is { } pin && pin.Code == code) DropPin();

        _favorites.RemoveAt(index);
        if (wasSelected)
        {
            // La sélection passe à la ligne qui prend la place de la retirée, sinon à la précédente.
            _selected = _favorites.Count == 0 ? null : _favorites[Math.Min(index, _favorites.Count - 1)].Code;
        }

        string removed = code.Value;
        string? selected = wasSelected ? _selected?.Value : null;
        PersistFavorites(p =>
        {
            var manager = new FavoritesManager(p);
            manager.Remove(removed);
            if (selected is not null) manager.Select(selected);
        });
        // Les courbes déjà chargées couvrent les favorites restantes : rien à recharger.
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

        // Persisté par code (l'index affiché peut différer de celui du fichier si ce dernier contient des entrées écartées).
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
        // Déjà en cours (synchro du service ou RefreshAsync) : son résultat sera publié, inutile de relancer.
        if (_rates.IsSyncing || Volatile.Read(ref _refreshing) > 0) return false;
        await RefreshAsync(ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>Même règle de péremption que les conversions servies depuis le cache.</summary>
    private bool AreRatesStale()
    {
        var clock = _options.TimeProvider ?? TimeProvider.System;
        var cached = new ConversionResult { Source = RateSource.Cache, FetchedAtUtc = _rates.LastSyncUtc };
        return cached.IsStaleAt(clock.GetUtcNow().UtcDateTime);
    }

    /// <summary>Copie de l'état affiché (source, favorites, sélection) sur laquelle appliquer <see cref="FavoritesManager"/>.</summary>
    private AppPreferences CreateFavoritesScratch() => new()
    {
        SourceCurrency = _source.Value,
        Favorites = _favorites.Select(f => f.Code.Value).ToList(),
        SelectedFavorite = _selected?.Value,
    };

    /// <summary>
    /// Place <paramref name="moved"/> juste après <paramref name="anchor"/> (en tête si null).
    /// False si le fichier ne permet pas le déplacement (devise ou ancre absente, index refusé).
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
