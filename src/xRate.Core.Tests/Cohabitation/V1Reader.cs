using System.Text.Json;

namespace xRate.Core.Tests.Cohabitation;

/// <summary>
/// v1 reader (defc04d): <c>File.ReadAllText</c> (read-only sharing), deserialization without validation,
/// any error → defaults (settings) or empty cache. Used to check that v1 re-reads what v2 writes.
/// </summary>
internal static class V1Reader
{
    /// <summary>Copy of v1 <c>SettingsService.GetSettings</c>: EUR / USD defaults if missing or unreadable.</summary>
    public static V1UserSettings ReadSettings(string path)
    {
        if (!File.Exists(path)) return new V1UserSettings();
        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize(json, V1SettingsJsonContext.Default.V1UserSettings) ?? new V1UserSettings();
        }
        catch
        {
            return new V1UserSettings();
        }
    }

    /// <summary>Cache as read by the 1.0.2 extension; null if missing or unreadable (v1 then kept an empty cache).</summary>
    public static V1GlobalCache? ReadCache(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), V1CacheJsonContext.Default.V1GlobalCache);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Cache as read by v1.1 / app 1.2 (with RatesDate).</summary>
    public static V11GlobalCache? ReadCacheV11(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), V1CacheJsonContext.Default.V11GlobalCache);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
