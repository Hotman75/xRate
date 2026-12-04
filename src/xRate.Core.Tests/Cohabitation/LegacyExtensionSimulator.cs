using System.Text.Json;

namespace xRate.Core.Tests.Cohabitation;

/// <summary>
/// Old Command Palette extension 1.0.2 (defc04d), file side: writes settings.json and rates_all.json in the v1 format
/// through <c>File.WriteAllTextAsync</c> (<c>FileMode.Create</c>, read-only sharing, NOT atomic: the file is emptied
/// then rewritten), and reads through <c>File.ReadAllText</c> (read-only sharing, without FILE_SHARE_DELETE).
/// Like v1, write errors are swallowed.
/// </summary>
internal static class LegacyExtensionSimulator
{
    /// <summary>settings.json JSON exactly as v1 writes it (indented with 2 spaces, Windows line endings, no BOM).</summary>
    public static string SerializeSettings(string from, string to) =>
        JsonSerializer.Serialize(new V1UserSettings { DefaultFrom = from, DefaultTo = to }, V1SettingsJsonContext.Default.V1UserSettings);

    /// <summary>rates_all.json JSON as the 1.0.2 extension writes it (compact, LastUpdate in local time).</summary>
    public static string SerializeCache(DateTime lastUpdateLocal, IReadOnlyDictionary<string, double> rates) =>
        JsonSerializer.Serialize(
            new V1GlobalCache { LastUpdate = lastUpdateLocal, Rates = new Dictionary<string, double>(rates) },
            V1CacheJsonContext.Default.V1GlobalCache);

    /// <summary>v1 <c>SettingsService.SaveSettingsAsync</c>. Returns false if the write failed (error swallowed by v1).</summary>
    public static Task<bool> SaveSettingsAsync(string path, string from, string to) =>
        WriteLikeV1Async(path, SerializeSettings(from, to));

    /// <summary>v1 cache save. Returns false if the write failed (error swallowed by v1).</summary>
    public static Task<bool> SaveCacheAsync(string path, DateTime lastUpdateLocal, IReadOnlyDictionary<string, double> rates) =>
        WriteLikeV1Async(path, SerializeCache(lastUpdateLocal, rates));

    /// <summary>settings.json write interrupted after <paramref name="writtenBytes"/> bytes (see <see cref="PendingLegacyWrite"/>).</summary>
    public static PendingLegacyWrite BeginSettingsWrite(string path, string from, string to, int writtenBytes) =>
        new(path, SerializeSettings(from, to), writtenBytes);

    /// <summary>rates_all.json write interrupted after <paramref name="writtenBytes"/> bytes.</summary>
    public static PendingLegacyWrite BeginCacheWrite(string path, DateTime lastUpdateLocal, IReadOnlyDictionary<string, double> rates, int writtenBytes) =>
        new(path, SerializeCache(lastUpdateLocal, rates), writtenBytes);

    /// <summary>
    /// Read handle like v1 <c>File.ReadAllText</c>: <c>FileShare.Read</c>, hence without FILE_SHARE_DELETE
    /// (blocks the file replacement while it is open).
    /// </summary>
    public static FileStream OpenForReadLikeV1(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.Read);

    private static async Task<bool> WriteLikeV1Async(string path, string content)
    {
        try
        {
            // File.WriteAllTextAsync: FileMode.Create, FileAccess.Write, FileShare.Read, UTF-8 without BOM.
            await File.WriteAllTextAsync(path, content).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
