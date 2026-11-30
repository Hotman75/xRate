using System.Globalization;
using xRate.Core.Services;

namespace xRate.Core.Settings;

/// <summary>
/// Création des préférences v2 au premier lancement (depuis settings.json v1, lu seulement)
/// et migrations de schéma de preferences.json.
/// settings.json n'est JAMAIS modifié ici (l'ancienne extension le réécrit, format v1 intouchable).
/// </summary>
public static class PreferencesMigrator
{
    /// <summary>
    /// First v2 launch: SourceCurrency = v1 DefaultFrom, Favorites = [v1 DefaultTo] + regional
    /// suggestions (deduplicated, without the source). Without v1 settings, the regional
    /// source and suggestions are used.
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
        foreach (var code in suggestion.Favorites) favorites.Add(code);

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

        // Étapes successives : ajouter ici « case N: migrer vers N+1 » à chaque nouvelle version.
        while (preferences.SchemaVersion < AppPreferences.CurrentSchemaVersion)
        {
            switch (preferences.SchemaVersion)
            {
                default:
                    // Versions < 2 : aucun preferences.json n'a existé, rien à convertir.
                    preferences.SchemaVersion = AppPreferences.CurrentSchemaVersion;
                    break;
            }
        }
        return true;
    }
}
