using Windows.Storage;

namespace xRate.Core.Helpers;

public static class PathHelper
{
    private static string? _appDataFolder;

    public static void Initialize()
    {
        if (_appDataFolder != null) return;

        try
        {
            StorageFolder folder = ApplicationData.Current.GetPublisherCacheFolder("xrate");
            _appDataFolder = folder.Path;
        }
        catch
        {
            _appDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "xrate"
            );
        }

        Directory.CreateDirectory(_appDataFolder!);

        // Fichiers temporaires orphelins laissés par une écriture interrompue (voir AtomicFile).
        AtomicFile.CleanupStaleTempFiles(_appDataFolder!);
    }

    public static string GetAppDataFolder() =>
        _appDataFolder ?? throw new InvalidOperationException(
            "PathHelper.Initialize() must be called at startup.");

    public static string GetSettingsPath() => Path.Combine(GetAppDataFolder(), "settings.json");
    public static string GetCachePath() => Path.Combine(GetAppDataFolder(), "rates_all.json");

    // v2 (fichiers partagés app + extension, écrits via AtomicFile).
    public static string GetPreferencesPath() => Path.Combine(GetAppDataFolder(), "preferences.json");
    public static string GetCurrenciesPath() => Path.Combine(GetAppDataFolder(), "currencies.json");

    /// <summary>Dossier des séries en cache (history/*.json). Non créé ici : au module History de le créer.</summary>
    public static string GetHistoryDirectory() => Path.Combine(GetAppDataFolder(), "history");
    public static string GetAlertsPath() => Path.Combine(GetAppDataFolder(), "alerts.json");
    public static string GetWidgetsPath() => Path.Combine(GetAppDataFolder(), "widgets.json");
}