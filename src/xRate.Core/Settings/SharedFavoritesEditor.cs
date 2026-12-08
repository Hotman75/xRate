using System.Text.Json.Nodes;
using xRate.Core.Helpers;

namespace xRate.Core.Settings;

/// <summary>
/// Targeted edit of the favorites of preferences.json (Command Palette extension).
/// <list type="bullet">
/// <item>Re-reads the file on each edit; missing, unreadable, rejected by the app's deserializer or
/// <c>SchemaVersion</c> &gt; <see cref="AppPreferences.CurrentSchemaVersion"/>: <see cref="SharedFavoriteEditResult.Unavailable"/>,
/// file untouched. <b>Never creates preferences.json</b>, unless built with initial preferences (standalone extension):
/// a <i>missing</i> file is then created by the first edit that changes something, from those initial preferences
/// plus the edit (<see cref="SharedPreferencesDocument.TryReadOrSeed"/>); a file created meanwhile by the app is never
/// replaced, the edit is applied to it instead.</item>
/// <item>Rules of <see cref="FavoritesManager"/> applied on the raw values of the file (no normalization
/// of the existing list: the app repairs it when reading, with its own catalog).</item>
/// <item>Only the <c>Favorites</c> and <c>SelectedFavorite</c> nodes are rewritten (plus <c>SourceCurrency</c> for
/// <see cref="SetDefaultPairAsync"/>), at the <see cref="JsonNode"/> document level: the other fields, known or not,
/// are kept as is. Written through <see cref="AtomicFile"/>, only when one of those nodes changed.</item>
/// </list>
/// No reflection (AOT): <see cref="JsonNode"/> and <see cref="PreferencesJsonContext"/> (source generation).
/// Read and write through <see cref="SharedPreferencesDocument"/> (lock shared with <see cref="SharedFeeEditor"/>).
/// <see cref="MoveAsync"/> reorders the favorites (rule of <see cref="FavoritesManager.Move"/>).
/// Edits are serialized within the process; across processes (app ↔ extension): read → write cycle
/// under the named mutex of preferences.json (<see cref="PreferencesFileLock"/>, shared with the app's writes),
/// non-blocking fallback (mutex not obtained in time: the edit continues, a window of a few milliseconds as before).
/// </summary>
internal sealed class SharedFavoritesEditor : ISharedFavoritesEditor
{
    private const string FavoritesNode = nameof(AppPreferences.Favorites);
    private const string SelectedNode = nameof(AppPreferences.SelectedFavorite);
    private const string SourceNode = nameof(AppPreferences.SourceCurrency);
    private const string CompareNode = nameof(AppPreferences.CompareSelection);

    private readonly string _preferencesPath;
    private readonly string _lockName;
    private readonly TimeSpan _lockTimeout;
    private readonly Func<AppPreferences>? _initialPreferences;

    public SharedFavoritesEditor(string preferencesPath)
        : this(preferencesPath, PreferencesFileLock.DefaultLockName, PreferencesFileLock.DefaultTimeout)
    {
    }

    /// <param name="preferencesPath">preferences.json.</param>
    /// <param name="initialPreferences">
    /// Initial preferences of a missing file (the ones the app would create); null: a missing file is never created.
    /// </param>
    public SharedFavoritesEditor(string preferencesPath, Func<AppPreferences>? initialPreferences)
        : this(preferencesPath, PreferencesFileLock.DefaultLockName, PreferencesFileLock.DefaultTimeout, initialPreferences)
    {
    }

    /// <summary>Explicit cross-process lock name and timeout (unit tests).</summary>
    internal SharedFavoritesEditor(string preferencesPath, string lockName, TimeSpan lockTimeout,
        Func<AppPreferences>? initialPreferences = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(preferencesPath);
        ArgumentException.ThrowIfNullOrEmpty(lockName);
        _preferencesPath = preferencesPath;
        _lockName = lockName;
        _lockTimeout = lockTimeout;
        _initialPreferences = initialPreferences;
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
        // Removal: code shape is enough (a favorite unknown to the current catalog must stay removable).
        if (!Currencies.CurrencyCode.TryParse(code, out var parsed))
            return Task.FromResult(SharedFavoriteEditResult.InvalidCode);

        string value = parsed.Value;
        return EditAsync(manager => manager.Remove(value) ? SharedFavoriteEditResult.Removed : SharedFavoriteEditResult.NotPresent, ct);
    }

    public Task<SharedFavoriteEditResult> MoveAsync(string? code, int offset, CancellationToken ct = default)
    {
        // Move: code shape is enough, like removal (including a favorite unknown to the current catalog).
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

    public Task<SharedFavoriteEditResult> RestoreAsync(string? code, IReadOnlyList<string> before, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(before);
        string? normalized = FavoritesManager.NormalizeCode(code);
        if (normalized is null) return Task.FromResult(SharedFavoriteEditResult.InvalidCode);
        string[] former = [.. before];

        // One read → write cycle: the place is computed on the raw list just read, and nothing can run between the
        // add and the move. SelectedFavorite / CompareSelection are deliberately not restored (see the interface).
        return EditAsync(manager =>
        {
            if (IndexOf(manager.Favorites, normalized) >= 0) return SharedFavoriteEditResult.AlreadyPresent;

            int target = FavoriteRestorePlacement.TargetIndex(former, normalized, manager.Favorites);
            switch (manager.Add(normalized))
            {
                case AddFavoriteResult.Added:
                    manager.Move(manager.Favorites.Count - 1, Math.Min(target, manager.Favorites.Count - 1));
                    return SharedFavoriteEditResult.Added;
                case AddFavoriteResult.AlreadyPresent:
                    return SharedFavoriteEditResult.AlreadyPresent;
                case AddFavoriteResult.IsSource:
                    return SharedFavoriteEditResult.IsSource;
                case AddFavoriteResult.LimitReached:
                    return SharedFavoriteEditResult.LimitReached;
                default:
                    return SharedFavoriteEditResult.InvalidCode;
            }
        }, ct);
    }

    public Task<SharedFavoriteEditResult> SetDefaultPairAsync(string? source, string? target, CancellationToken ct = default)
    {
        string? from = FavoritesManager.NormalizeCode(source);
        string? to = FavoritesManager.NormalizeCode(target);
        if (from is null || to is null) return Task.FromResult(SharedFavoriteEditResult.InvalidCode);

        return EditAsync(manager =>
        {
            manager.SetSource(from);
            if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase)) return SharedFavoriteEditResult.DefaultPairSet;

            int index = IndexOf(manager.Favorites, to);
            if (index < 0)
            {
                switch (manager.Add(to))
                {
                    case AddFavoriteResult.Added:
                        index = manager.Favorites.Count - 1;
                        break;
                    case AddFavoriteResult.LimitReached:
                        return SharedFavoriteEditResult.LimitReached; // nothing written: the source change is dropped too
                    default:
                        return SharedFavoriteEditResult.InvalidCode;
                }
            }

            manager.Move(index, 0);
            return SharedFavoriteEditResult.DefaultPairSet;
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
            // The app's writes and this edit never interleave between read and write (null: proceed).
            using IDisposable? crossProcess = await SharedPreferencesDocument.AcquireCrossProcessLockAsync(_lockName, _lockTimeout, ct).ConfigureAwait(false);

            // Second pass only when a missing file was created by the other process meanwhile: the edit then goes to it.
            return await EditOnceAsync(edit, allowSeed: true, ct).ConfigureAwait(false)
                ?? await EditOnceAsync(edit, allowSeed: false, ct).ConfigureAwait(false)
                ?? SharedFavoriteEditResult.Unavailable;
        }
        finally
        {
            EditLock.Release();
        }
    }

    /// <summary>
    /// One read → edit → write cycle (locks held by the caller). Null when the file was missing, then created by another
    /// process before this one could create it (nothing written: run the cycle again on that file).
    /// </summary>
    private async Task<SharedFavoriteEditResult?> EditOnceAsync(
        Func<FavoritesManager, SharedFavoriteEditResult> edit, bool allowSeed, CancellationToken ct)
    {
        if (!TryReadDocument(allowSeed, out var root, out var scratch, out bool seeded)) return SharedFavoriteEditResult.Unavailable;

        var before = scratch.Favorites.ToArray();
        string? selectedBefore = scratch.SelectedFavorite;
        string sourceBefore = scratch.SourceCurrency;
        string[]? compareBefore = scratch.CompareSelection?.ToArray();

        var result = edit(new FavoritesManager(scratch));
        if (result is not (SharedFavoriteEditResult.Added or SharedFavoriteEditResult.Removed or SharedFavoriteEditResult.Moved
                or SharedFavoriteEditResult.DefaultPairSet))
            return result;

        ct.ThrowIfCancellationRequested();

        bool sourceChanged = !string.Equals(sourceBefore, scratch.SourceCurrency, StringComparison.Ordinal);
        bool favoritesChanged = !before.SequenceEqual(scratch.Favorites, StringComparer.Ordinal);
        bool selectedChanged = !string.Equals(selectedBefore, scratch.SelectedFavorite, StringComparison.Ordinal);
        // FavoritesManager carries the Compare choice over (source swap, removal): rewritten only when it changed.
        bool compareChanged = compareBefore is not null
            && !compareBefore.SequenceEqual(scratch.CompareSelection ?? [], StringComparer.Ordinal);
        // Default pair already in place: nothing to write (Add / Remove / Move always change the list).
        if (!sourceChanged && !favoritesChanged && !selectedChanged && !compareChanged) return result;

        if (sourceChanged) root[SourceNode] = JsonValue.Create(scratch.SourceCurrency);
        if (favoritesChanged)
        {
            var array = new JsonArray();
            foreach (var favorite in scratch.Favorites) array.Add((JsonNode?)JsonValue.Create(favorite)); // non-generic Add: Add<T> is not AOT-safe
            root[FavoritesNode] = array;
        }
        if (selectedChanged)
        {
            root[SelectedNode] = scratch.SelectedFavorite is { } selected ? JsonValue.Create(selected) : null;
        }
        if (compareChanged)
        {
            var compare = new JsonArray();
            foreach (var code in scratch.CompareSelection!) compare.Add((JsonNode?)JsonValue.Create(code)); // non-generic Add (AOT)
            root[CompareNode] = compare;
        }

        if (seeded)
        {
            return await SharedPreferencesDocument.TryCreateAsync(_preferencesPath, root, nameof(SharedFavoritesEditor)).ConfigureAwait(false) switch
            {
                AtomicCreateOutcome.Created => result,
                AtomicCreateOutcome.AlreadyExists => null,
                _ => SharedFavoriteEditResult.Unavailable,
            };
        }

        return await SharedPreferencesDocument.TryWriteAsync(_preferencesPath, root, nameof(SharedFavoritesEditor)).ConfigureAwait(false)
            ? result
            : SharedFavoriteEditResult.Unavailable;
    }

    /// <summary>
    /// Reads the file (<see cref="SharedPreferencesDocument.TryReadOrSeed"/>): false when unreadable, rejected by the
    /// app deserializer, not a JSON object, written by a newer schema, or missing without initial preferences (or
    /// <paramref name="allowSeed"/> false). <paramref name="scratch"/> holds the raw source, favorites and selection;
    /// <paramref name="seeded"/>: the document comes from the initial preferences (file to create).
    /// </summary>
    private bool TryReadDocument(bool allowSeed, out JsonObject root, out AppPreferences scratch, out bool seeded)
    {
        scratch = null!;
        if (!SharedPreferencesDocument.TryReadOrSeed(_preferencesPath, nameof(SharedFavoritesEditor),
                allowSeed ? _initialPreferences : null, out root, out var typed, out seeded)) return false;

        // Missing or null nodes: app defaults (typed deserialization).
        scratch = new AppPreferences
        {
            SourceCurrency = typed.SourceCurrency ?? new AppPreferences().SourceCurrency,
            Favorites = typed.Favorites is { } list ? [.. list.Where(f => f is not null)] : [],
            SelectedFavorite = typed.SelectedFavorite,
            // Raw Compare choice (null node or absent: no explicit choice, never written).
            CompareSelection = typed.CompareSelection is { } compare ? [.. compare.Where(c => c is not null)] : null,
        };
        return true;
    }
}
