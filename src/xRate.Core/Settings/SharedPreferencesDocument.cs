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
/// <item>Write: only when the file still exists (<see cref="TryWriteAsync"/> never creates it), through <see cref="AtomicFile"/>.</item>
/// <item>Seed (opt-in, standalone extension): when the file is missing (not merely unreadable),
/// <see cref="TryReadOrSeed"/> starts from the initial preferences the app would create, and <see cref="TryCreateAsync"/>
/// creates the file without ever replacing one created meanwhile (<see cref="AtomicFile.CreateNewAsync"/>).</item>
/// <item><see cref="EditLock"/>: one edit at a time in the process, every editor included (each rewrites the whole
/// document).</item>
/// <item><see cref="AcquireCrossProcessLockAsync"/>, taken after <see cref="EditLock"/> around the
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
            // Same check as the app: a file it would judge corrupt is not modified.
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
    /// <see cref="TryRead"/>, or, when <paramref name="path"/> does not exist and <paramref name="initialPreferences"/> is
    /// given, the document of the initial preferences (<paramref name="seeded"/> true: write it with
    /// <see cref="TryCreateAsync"/>). An existing file that cannot be read is never seeded over (false).
    /// </summary>
    public static bool TryReadOrSeed(string path, string owner, Func<AppPreferences>? initialPreferences,
        out JsonObject root, out AppPreferences typed, out bool seeded)
    {
        seeded = false;
        if (TryRead(path, owner, out root, out typed)) return true;
        if (initialPreferences is null || Exists(path)) return false;

        try
        {
            // Serialized then parsed again: the edit works on its own copy, never on the caller's instance.
            string json = JsonSerializer.Serialize(initialPreferences(), PreferencesJsonContext.Default.AppPreferences);
            if (JsonNode.Parse(json) is not JsonObject obj
                || JsonSerializer.Deserialize(json, PreferencesJsonContext.Default.AppPreferences) is not { } parsed)
                return false;

            root = obj;
            typed = parsed;
            seeded = true;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException
                                       or InvalidOperationException or FormatException or IOException
                                       or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"{owner}: initial preferences unavailable: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Creates <paramref name="path"/> with <paramref name="root"/> (indented, as the app does), only when it still does
    /// not exist: a file created meanwhile (the app) is left untouched (<see cref="AtomicCreateOutcome.AlreadyExists"/>,
    /// the caller edits that file instead).
    /// </summary>
    public static async Task<AtomicCreateOutcome> TryCreateAsync(string path, JsonObject root, string owner)
    {
        AtomicCreateOutcome outcome = await AtomicFile.CreateNewAsync(path, root.ToJsonString(WriteOptions)).ConfigureAwait(false);
        if (outcome == AtomicCreateOutcome.Failed) System.Diagnostics.Debug.WriteLine($"{owner}: unable to create preferences.json");
        return outcome;
    }

    private static bool Exists(string path)
    {
        try
        {
            return File.Exists(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return true; // unknown: treated as present, so nothing is ever created over it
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
