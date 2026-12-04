using System.Globalization;
using xRate.Core.Services;

namespace xRate.Core.Settings;

/// <summary>
/// Creation of the v2 preferences at first launch (from the v1 settings.json, read only)
/// and schema migrations of preferences.json.
/// settings.json is NEVER modified here (the old extension rewrites it, v1 format untouchable).
/// </summary>
public static class PreferencesMigrator
{
    /// <summary>
    /// First v2 launch: SourceCurrency = v1 DefaultFrom, Favorites = [v1 DefaultTo] + regional
    /// suggestions (deduplicated, without the source). Without v1 settings (fresh install), the regional
    /// source and the first <see cref="RegionDefaults.FreshInstallFavoriteCount"/> suggestions are used.
    /// </summary>
    public static AppPreferences FromLegacy(UserSettings? v1, RegionInfo region)
    {
        ArgumentNullException.ThrowIfNull(region);
        var suggestion = RegionDefaults.For(region);

        string source = FavoritesManager.NormalizeCode(v1?.DefaultFrom)
            ?? FavoritesManager.NormalizeCode(suggestion.SourceCurrency)
            ?? new AppPreferences().SourceCurrency;

        var prefs = new AppPreferences
        {
            SchemaVersion = AppPreferences.CurrentSchemaVersion,
            SourceCurrency = source,
            Favorites = []
        };

        var favorites = new FavoritesManager(prefs);
        if (v1 != null) favorites.Add(v1.DefaultTo);
        foreach (var code in suggestion.Favorites)
        {
            if (v1 == null && prefs.Favorites.Count >= RegionDefaults.FreshInstallFavoriteCount) break;
            favorites.Add(code);
        }

        return prefs;
    }

    /// <summary>
    /// Brings <paramref name="preferences"/> to <see cref="AppPreferences.CurrentSchemaVersion"/>
    /// (in place). A file written by a newer version is left untouched.
    /// Returns true when a migration step was applied.
    /// </summary>
    public static bool Upgrade(AppPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        if (preferences.SchemaVersion >= AppPreferences.CurrentSchemaVersion) return false;

        // Successive steps: add a "case N: migrate to N+1" here for each new version.
        while (preferences.SchemaVersion < AppPreferences.CurrentSchemaVersion)
        {
            switch (preferences.SchemaVersion)
            {
                default:
                    // Versions < 2: no preferences.json ever existed, nothing to convert.
                    preferences.SchemaVersion = AppPreferences.CurrentSchemaVersion;
                    break;
            }
        }
        return true;
    }
}
