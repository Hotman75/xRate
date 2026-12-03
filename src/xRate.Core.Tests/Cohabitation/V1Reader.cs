using System.Text.Json;

namespace xRate.Core.Tests.Cohabitation;

/// <summary>
/// Lecteur v1 (defc04d) : <c>File.ReadAllText</c> (partage lecture seule), désérialisation sans validation,
/// toute erreur → défauts (settings) ou cache vide. Sert à vérifier que la v1 relit ce que la v2 écrit.
/// </summary>
internal static class V1Reader
{
    /// <summary>Copie de <c>SettingsService.GetSettings</c> v1 : défauts EUR / USD si absent ou illisible.</summary>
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

    /// <summary>Cache tel que lu par l'extension 1.0.2 ; null si absent ou illisible (la v1 gardait alors un cache vide).</summary>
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

    /// <summary>Cache tel que lu par la v1.1 / app 1.2 (avec RatesDate).</summary>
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
