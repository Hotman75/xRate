using System.Text.Json.Nodes;
using xRate.Core.Helpers;

namespace xRate.Core.Settings;

/// <summary>
/// Édition ciblée des favorites de preferences.json (extension Command Palette, phase 7).
/// <list type="bullet">
/// <item>Relit le fichier à chaque édition ; absent, illisible, refusé par le désérialiseur de l'app ou
/// <c>SchemaVersion</c> &gt; <see cref="AppPreferences.CurrentSchemaVersion"/> : <see cref="SharedFavoriteEditResult.Unavailable"/>,
/// fichier intact. <b>Ne crée jamais preferences.json.</b></item>
/// <item>Règles de <see cref="FavoritesManager"/> appliquées sur les valeurs brutes du fichier (pas de normalisation
/// de la liste existante : l'app la répare à sa lecture avec son propre catalogue).</item>
/// <item>Seuls les nœuds <c>Favorites</c> et <c>SelectedFavorite</c> sont réécrits, au niveau du document
/// <see cref="JsonNode"/> : les autres champs, connus ou non, sont conservés tels quels. Écriture par <see cref="AtomicFile"/>.</item>
/// </list>
/// Aucune réflexion (AOT) : <see cref="JsonNode"/> et <see cref="PreferencesJsonContext"/> (génération de source).
/// Lecture et écriture par <see cref="SharedPreferencesDocument"/> (verrou partagé avec <see cref="SharedFeeEditor"/>).
/// Lot E (E6) : <see cref="MoveAsync"/> réordonne les favorites (règle de <see cref="FavoritesManager.Move"/>).
/// Éditions sérialisées dans le process ; entre process (app ↔ extension), revue phase 11 : cycle lecture → écriture
/// sous le mutex nommé de preferences.json (<see cref="PreferencesFileLock"/>, partagé avec les écritures de l'app),
/// repli non bloquant (mutex non obtenu à temps : l'édition continue, fenêtre de quelques millisecondes comme avant).
/// </summary>
internal sealed class SharedFavoritesEditor : ISharedFavoritesEditor
{
    private const string FavoritesNode = nameof(AppPreferences.Favorites);
    private const string SelectedNode = nameof(AppPreferences.SelectedFavorite);

    private readonly string _preferencesPath;
    private readonly string _lockName;
    private readonly TimeSpan _lockTimeout;

    public SharedFavoritesEditor(string preferencesPath)
        : this(preferencesPath, PreferencesFileLock.DefaultLockName, PreferencesFileLock.DefaultTimeout)
    {
    }

    /// <summary>Explicit cross-process lock name and timeout (unit tests).</summary>
    internal SharedFavoritesEditor(string preferencesPath, string lockName, TimeSpan lockTimeout)
    {
        ArgumentException.ThrowIfNullOrEmpty(preferencesPath);
        ArgumentException.ThrowIfNullOrEmpty(lockName);
        _preferencesPath = preferencesPath;
        _lockName = lockName;
        _lockTimeout = lockTimeout;
    }

    // Shared with the other targeted editors (fees): one edit of preferences.json at a time in the process.
    private static SemaphoreSlim EditLock => SharedPreferencesDocument.EditLock;

    public Task<SharedFavoriteEditResult> AddAsync(string? code, CancellationToken ct = default)
    {
        string? normalized = FavoritesManager.NormalizeCode(code);
        if (normalized is null) return Task.FromResult(SharedFavoriteEditResult.InvalidCode);

        return EditAsync(manager => manager.Add(normalized) switch
        {
            AddFavoriteResult.Added => SharedFavoriteEditResult.Added,
            AddFavoriteResult.AlreadyPresent => SharedFavoriteEditResult.AlreadyPresent,
            AddFavoriteResult.IsSource => SharedFavoriteEditResult.IsSource,
            AddFavoriteResult.LimitReached => SharedFavoriteEditResult.LimitReached,
            _ => SharedFavoriteEditResult.InvalidCode,
        }, ct);
    }

    public Task<SharedFavoriteEditResult> RemoveAsync(string? code, CancellationToken ct = default)
    {
        // Retrait : forme de code suffisante (une favorite inconnue du catalogue courant doit rester retirable).
        if (!Currencies.CurrencyCode.TryParse(code, out var parsed))
            return Task.FromResult(SharedFavoriteEditResult.InvalidCode);

        string value = parsed.Value;
        return EditAsync(manager => manager.Remove(value) ? SharedFavoriteEditResult.Removed : SharedFavoriteEditResult.NotPresent, ct);
    }

    public Task<SharedFavoriteEditResult> MoveAsync(string? code, int offset, CancellationToken ct = default)
    {
        // Déplacement : forme de code suffisante, comme le retrait (favorite inconnue du catalogue courant comprise).
        if (!Currencies.CurrencyCode.TryParse(code, out var parsed))
            return Task.FromResult(SharedFavoriteEditResult.InvalidCode);

        string value = parsed.Value;
        return EditAsync(manager =>
        {
            int from = IndexOf(manager.Favorites, value);
            if (from < 0) return SharedFavoriteEditResult.NotPresent;

            int to = from + offset;
            if (offset == 0 || to < 0 || to >= manager.Favorites.Count) return SharedFavoriteEditResult.AtEdge;
            return manager.Move(from, to) ? SharedFavoriteEditResult.Moved : SharedFavoriteEditResult.AtEdge;
        }, ct);
    }

    /// <summary>Index of <paramref name="code"/> in the raw favorites (case-insensitive); -1 when absent.</summary>
    private static int IndexOf(IReadOnlyList<string> favorites, string code)
    {
        for (int i = 0; i < favorites.Count; i++)
        {
            if (string.Equals(favorites[i], code, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    private async Task<SharedFavoriteEditResult> EditAsync(
        Func<FavoritesManager, SharedFavoriteEditResult> edit, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await EditLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // Phase 11 review: the app's writes and this edit never interleave between read and write (null: proceed).
            using IDisposable? crossProcess = await SharedPreferencesDocument.AcquireCrossProcessLockAsync(_lockName, _lockTimeout, ct).ConfigureAwait(false);

            if (!TryReadDocument(out var root, out var scratch)) return SharedFavoriteEditResult.Unavailable;

            var before = scratch.Favorites.ToArray();
            string? selectedBefore = scratch.SelectedFavorite;

            var result = edit(new FavoritesManager(scratch));
            if (result is not (SharedFavoriteEditResult.Added or SharedFavoriteEditResult.Removed or SharedFavoriteEditResult.Moved))
                return result;

            ct.ThrowIfCancellationRequested();

            if (!before.SequenceEqual(scratch.Favorites, StringComparer.Ordinal))
            {
                var array = new JsonArray();
                foreach (var favorite in scratch.Favorites) array.Add((JsonNode?)JsonValue.Create(favorite)); // non-generic Add: Add<T> is not AOT-safe
                root[FavoritesNode] = array;
            }
            if (!string.Equals(selectedBefore, scratch.SelectedFavorite, StringComparison.Ordinal))
            {
                root[SelectedNode] = scratch.SelectedFavorite is { } selected ? JsonValue.Create(selected) : null;
            }

            return await SharedPreferencesDocument.TryWriteAsync(_preferencesPath, root, nameof(SharedFavoritesEditor)).ConfigureAwait(false)
                ? result
                : SharedFavoriteEditResult.Unavailable;
        }
        finally
        {
            EditLock.Release();
        }
    }

    /// <summary>
    /// Reads the file (<see cref="SharedPreferencesDocument.TryRead"/>): false when missing, unreadable, rejected by the
    /// app deserializer, not a JSON object, or written by a newer schema. <paramref name="scratch"/> holds the raw
    /// source, favorites and selection.
    /// </summary>
    private bool TryReadDocument(out JsonObject root, out AppPreferences scratch)
    {
        scratch = null!;
        if (!SharedPreferencesDocument.TryRead(_preferencesPath, nameof(SharedFavoritesEditor), out root, out var typed)) return false;

        // Nœuds absents ou nuls : valeurs par défaut de l'app (désérialisation typée).
        scratch = new AppPreferences
        {
            SourceCurrency = typed.SourceCurrency ?? new AppPreferences().SourceCurrency,
            Favorites = typed.Favorites is { } list ? [.. list.Where(f => f is not null)] : [],
            SelectedFavorite = typed.SelectedFavorite,
        };
        return true;
    }
}
