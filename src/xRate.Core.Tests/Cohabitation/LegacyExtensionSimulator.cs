using System.Text.Json;

namespace xRate.Core.Tests.Cohabitation;

/// <summary>
/// Ancienne extension Command Palette 1.0.2 (defc04d) côté fichiers : écrit settings.json et rates_all.json au format v1
/// par <c>File.WriteAllTextAsync</c> (<c>FileMode.Create</c>, partage lecture seule, NON atomique : le fichier est vidé
/// puis réécrit), et lit par <c>File.ReadAllText</c> (partage lecture seule, sans FILE_SHARE_DELETE).
/// Comme la v1, les erreurs d'écriture sont avalées.
/// </summary>
internal static class LegacyExtensionSimulator
{
    /// <summary>JSON de settings.json exactement comme la v1 l'écrit (indenté 2 espaces, fin de ligne Windows, sans BOM).</summary>
    public static string SerializeSettings(string from, string to) =>
        JsonSerializer.Serialize(new V1UserSettings { DefaultFrom = from, DefaultTo = to }, V1SettingsJsonContext.Default.V1UserSettings);

    /// <summary>JSON de rates_all.json comme l'extension 1.0.2 l'écrit (compact, LastUpdate en heure locale).</summary>
    public static string SerializeCache(DateTime lastUpdateLocal, IReadOnlyDictionary<string, double> rates) =>
        JsonSerializer.Serialize(
            new V1GlobalCache { LastUpdate = lastUpdateLocal, Rates = new Dictionary<string, double>(rates) },
            V1CacheJsonContext.Default.V1GlobalCache);

    /// <summary><c>SettingsService.SaveSettingsAsync</c> v1. Renvoie false si l'écriture a échoué (erreur avalée par la v1).</summary>
    public static Task<bool> SaveSettingsAsync(string path, string from, string to) =>
        WriteLikeV1Async(path, SerializeSettings(from, to));

    /// <summary>Sauvegarde du cache v1. Renvoie false si l'écriture a échoué (erreur avalée par la v1).</summary>
    public static Task<bool> SaveCacheAsync(string path, DateTime lastUpdateLocal, IReadOnlyDictionary<string, double> rates) =>
        WriteLikeV1Async(path, SerializeCache(lastUpdateLocal, rates));

    /// <summary>Écriture de settings.json interrompue après <paramref name="writtenBytes"/> octets (voir <see cref="PendingLegacyWrite"/>).</summary>
    public static PendingLegacyWrite BeginSettingsWrite(string path, string from, string to, int writtenBytes) =>
        new(path, SerializeSettings(from, to), writtenBytes);

    /// <summary>Écriture de rates_all.json interrompue après <paramref name="writtenBytes"/> octets.</summary>
    public static PendingLegacyWrite BeginCacheWrite(string path, DateTime lastUpdateLocal, IReadOnlyDictionary<string, double> rates, int writtenBytes) =>
        new(path, SerializeCache(lastUpdateLocal, rates), writtenBytes);

    /// <summary>
    /// Poignée de lecture comme <c>File.ReadAllText</c> de la v1 : <c>FileShare.Read</c>, donc sans FILE_SHARE_DELETE
    /// (bloque le remplacement du fichier tant qu'elle est ouverte).
    /// </summary>
    public static FileStream OpenForReadLikeV1(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.Read);

    private static async Task<bool> WriteLikeV1Async(string path, string content)
    {
        try
        {
            // File.WriteAllTextAsync : FileMode.Create, FileAccess.Write, FileShare.Read, UTF-8 sans BOM.
            await File.WriteAllTextAsync(path, content).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
