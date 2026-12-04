using xRate.Core.Currencies;
using xRate.Core.Settings;

namespace xRate.Presentation.Palette.Settings;

/// <summary>
/// Rules of the extension settings form when it saves a default pair. Pure, no I/O. The form first edits
/// preferences.json (source and first favorite, <see cref="ISharedFavoritesEditor.SetDefaultPairAsync"/>; skipped when the
/// file is missing or in demo mode), then settings.json v1 (read by the app's "Reset to default pair", by the old v1
/// extension, and the fallback of <see cref="DefaultPairResolver"/>).
/// </summary>
public static class DefaultPairSaveRules
{
    /// <summary>
    /// True when settings.json is written after the preferences edit <paramref name="preferences"/> (null: not attempted).
    /// Favorites full: nothing is written at all, so both files keep agreeing with the pair the palette shows.
    /// </summary>
    public static bool WritesSettings(SharedFavoriteEditResult? preferences) =>
        preferences != SharedFavoriteEditResult.LimitReached;

    /// <summary>
    /// Toast after the save of <paramref name="from"/> → <paramref name="to"/>: "Favorites are full" when the target could
    /// not become a favorite; "Settings saved" when a file was written and the pair now resolved
    /// (<paramref name="effective"/>) is the requested one (same code twice, accepted as in v1: its source is the code);
    /// "Couldn't save settings" otherwise.
    /// </summary>
    public static string Message(
        SharedFavoriteEditResult? preferences,
        bool settingsSaved,
        CurrencyCode from,
        CurrencyCode to,
        ResolvedDefaultPair effective,
        IPaletteTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        if (preferences == SharedFavoriteEditResult.LimitReached) return texts.FavoritesFull(AppPreferences.MaxFavorites);

        bool written = preferences == SharedFavoriteEditResult.DefaultPairSet || settingsSaved;
        if (!written || effective.Source != from) return texts.SettingsSaveFailed;

        // Same code twice: only the source can change (the target is never the source).
        return from == to || effective.Target == to ? texts.SettingsSaved : texts.SettingsSaveFailed;
    }
}
