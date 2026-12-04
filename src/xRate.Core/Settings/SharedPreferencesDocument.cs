using System.Text.Json;
using System.Text.Json.Nodes;
using xRate.Core.Helpers;

namespace xRate.Core.Settings;

/// <summary>
/// Read and write of preferences.json for the targeted editors of the Command Palette extension
/// (<see cref="SharedFavoritesEditor"/>, <see cref="SharedFeeEditor"/>).
/// <list type="bullet">
/// <item>Read: <see cref="AtomicFile.TryReadAllText"/>, then the same check as the app (typed deserialization with
/// <see cref="PreferencesJsonContext"/>, <c>SchemaVersion</c> &lt;= <see cref="AppPreferences.CurrentSchemaVersion"/>),
/// then the document as a <see cref="JsonObject"/> whose unknown fields are kept as is.</item>
/// <item>Write: only when the file still exists (<b>never created</b>), through <see cref="AtomicFile"/>.</item>
/// <item><see cref="EditLock"/>: one edit at a time in the process, every editor included (each rewrites the whole
/// document).</item>
/// <item>Phase 11 review: <see cref="AcquireCrossProcessLockAsync"/>, taken after <see cref="EditLock"/> around the
/// read-modify-write cycle: the same named mutex as the app's preferences writes (<see cref="PreferencesFileLock"/>),
/// non-blocking fallback.</item>
/// </list>
/// No reflection (AOT): <see cref="JsonNode"/> and source-generated metadata only.
/// </summary>
internal static class SharedPreferencesDocument
{
    /// <summary>Serializes the edits of preferences.json made by this process (favorites, fees).</summary>
    public static readonly SemaphoreSlim EditLock = new(1, 1);

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    /// <summary>
    /// Cross-process lock of preferences.json (<see cref="PreferencesFileLock.TryAcquireAsync"/>): null when not acquired
    /// within <paramref name="timeout"/> (the edit proceeds). Take it after <see cref="EditLock"/>, release it after the write.
    /// </summary>
    public static Task<IDisposable?> AcquireCrossProcessLockAsync(string lockName, TimeSpan timeout, CancellationToken ct) =>
        PreferencesFileLock.TryAcquireAsync(lockName, timeout, ct);

    /// <summary>
    /// Reads <paramref name="path"/>: false when missing, unreadable, rejected by the app deserializer, not a JSON
    /// object, or written by a newer schema. <paramref name="typed"/>: the app reading (missing nodes = defaults).
    /// </summary>
    /// <param name="owner">Name of the editor, for the debug log.</param>
    public static bool TryRead(string path, string owner, out JsonObject root, out AppPreferences typed)
    {
        root = null!;
        typed = null!;
        if (!AtomicFile.TryReadAllText(path, out var json)) return false;

        try
        {
            // Même contrôle que l'app : un fichier qu'elle jugerait corrompu n'est pas modifié.
            var parsed = JsonSerializer.Deserialize(json, PreferencesJsonContext.Default.AppPreferences);
            if (parsed is null || parsed.SchemaVersion > AppPreferences.CurrentSchemaVersion) return false;

            if (JsonNode.Parse(json) is not JsonObject obj) return false;

            root = obj;
            typed = parsed;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException
                                       or InvalidOperationException or FormatException)
        {
            System.Diagnostics.Debug.WriteLine($"{owner}: preferences.json unavailable: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Writes <paramref name="root"/> to <paramref name="path"/> (indented, as the app does); false when the file no
    /// longer exists (deleted between read and write: not recreated) or the write failed.
    /// </summary>
    public static async Task<bool> TryWriteAsync(string path, JsonObject root, string owner)
    {
        if (!File.Exists(path)) return false;
        try
        {
            return await AtomicFile.WriteAllTextAsync(path, root.ToJsonString(WriteOptions)).ConfigureAwait(false) is not null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"{owner}: unable to write preferences.json: {ex.Message}");
            return false;
        }
    }
}
