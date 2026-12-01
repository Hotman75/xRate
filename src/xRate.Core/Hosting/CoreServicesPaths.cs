using xRate.Core.Helpers;

namespace xRate.Core.Hosting;

/// <summary>Files used by the Core services (explicit paths: unit tests, demo mode).</summary>
/// <param name="RatesCache">Shared rates cache (rates_all.json).</param>
/// <param name="Currencies">Currency catalog cache (currencies.json).</param>
/// <param name="Preferences">v2 preferences (preferences.json).</param>
/// <param name="LegacySettings">v1 settings (settings.json), read only.</param>
/// <param name="HistoryDirectory">Series cache folder (history/).</param>
/// <param name="Alerts">Alerts file (alerts.json).</param>
internal sealed record CoreServicesPaths(
    string RatesCache,
    string Currencies,
    string Preferences,
    string LegacySettings,
    string HistoryDirectory,
    string Alerts)
{
    /// <summary>Sub-folder of the data folder used by the demo mode.</summary>
    internal const string DemoFolderName = "demo";

    /// <summary>
    /// Paths of <see cref="PathHelper"/> (requires <see cref="PathHelper.Initialize"/>).
    /// See <see cref="ForDataFolder"/> for the demo layout.
    /// </summary>
    public static CoreServicesPaths FromPathHelper(bool demoMode) =>
        ForDataFolder(PathHelper.GetAppDataFolder(), demoMode);

    /// <summary>
    /// Same layout as <see cref="PathHelper"/>, rooted at <paramref name="dataFolder"/>. In demo mode, history,
    /// alerts and preferences move to the "demo" sub-folder; the rates cache keeps its real path (neither read
    /// nor written in demo mode), the catalog and settings.json too (real data; settings.json is never written).
    /// </summary>
    public static CoreServicesPaths ForDataFolder(string dataFolder, bool demoMode)
    {
        ArgumentException.ThrowIfNullOrEmpty(dataFolder);
        string own = demoMode ? Path.Combine(dataFolder, DemoFolderName) : dataFolder;
        return new CoreServicesPaths(
            RatesCache: Path.Combine(dataFolder, "rates_all.json"),
            Currencies: Path.Combine(dataFolder, "currencies.json"),
            Preferences: Path.Combine(own, "preferences.json"),
            LegacySettings: Path.Combine(dataFolder, "settings.json"),
            HistoryDirectory: Path.Combine(own, "history"),
            Alerts: Path.Combine(own, "alerts.json"));
    }
}
