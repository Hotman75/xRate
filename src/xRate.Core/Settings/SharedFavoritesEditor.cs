using System.Text.Json;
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
/// Éditions sérialisées dans le process ; entre process (app ↔ extension), la fenêtre lecture → écriture reste de
/// quelques millisecondes (même garantie que les écritures de l'app).
/// </summary>
internal sealed class SharedFavoritesEditor : ISharedFavoritesEditor
{
    private const string FavoritesNode = nameof(AppPreferences.Favorites);
    private const string SelectedNode = nameof(AppPreferences.SelectedFavorite);

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };
    private static readonly SemaphoreSlim EditLock = new(1, 1);

    private readonly string _preferencesPath;

    public SharedFavoritesEditor(string preferencesPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(preferencesPath);
        _preferencesPath = preferencesPath;
    }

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

    private async Task<SharedFavoriteEditResult> EditAsync(
        Func<FavoritesManager, SharedFavoriteEditResult> edit, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await EditLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!TryReadDocument(out var root, out var scratch)) return SharedFavoriteEditResult.Unavailable;

            var before = scratch.Favorites.ToArray();
            string? selectedBefore = scratch.SelectedFavorite;

            var result = edit(new FavoritesManager(scratch));
            if (result is not (SharedFavoriteEditResult.Added or SharedFavoriteEditResult.Removed)) return result;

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

            return await TryWriteAsync(root.ToJsonString(WriteOptions)).ConfigureAwait(false)
                ? result
                : SharedFavoriteEditResult.Unavailable;
        }
        finally
        {
            EditLock.Release();
        }
    }

    /// <summary>
    /// Reads the file: false when missing, unreadable, rejected by the app deserializer, not a JSON object,
    /// or written by a newer schema. <paramref name="scratch"/> holds the raw source, favorites and selection.
    /// </summary>
    private bool TryReadDocument(out JsonObject root, out AppPreferences scratch)
    {
        root = null!;
        scratch = null!;
        if (!AtomicFile.TryReadAllText(_preferencesPath, out var json)) return false;

        try
        {
            // Même contrôle que l'app : un fichier qu'elle jugerait corrompu n'est pas modifié.
            var typed = JsonSerializer.Deserialize(json, PreferencesJsonContext.Default.AppPreferences);
            if (typed is null || typed.SchemaVersion > AppPreferences.CurrentSchemaVersion) return false;

            // Nœuds absents ou nuls : valeurs par défaut de l'app (désérialisation typée ci-dessus).
            if (JsonNode.Parse(json) is not JsonObject obj) return false;

            root = obj;
            scratch = new AppPreferences
            {
                SourceCurrency = typed.SourceCurrency ?? new AppPreferences().SourceCurrency,
                Favorites = typed.Favorites is { } list ? [.. list.Where(f => f is not null)] : [],
                SelectedFavorite = typed.SelectedFavorite,
            };
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException
                                       or InvalidOperationException or FormatException)
        {
            System.Diagnostics.Debug.WriteLine($"SharedFavoritesEditor: preferences.json unavailable: {ex.Message}");
            return false;
        }
    }

    private async Task<bool> TryWriteAsync(string json)
    {
        // Supprimé entre la lecture et l'écriture : on ne le recrée pas.
        if (!File.Exists(_preferencesPath)) return false;
        try
        {
            return await AtomicFile.WriteAllTextAsync(_preferencesPath, json).ConfigureAwait(false) is not null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"SharedFavoritesEditor: unable to write preferences.json: {ex.Message}");
            return false;
        }
    }
}
