namespace xRate.Core.Settings;

/// <summary>
/// Répare un <see cref="AppPreferences"/> désérialisé (fichier modifié à la main, autre version) :
/// objets null, enums hors plage, nombres hors bornes, favorites invalides.
/// </summary>
internal static class PreferencesSanitizer
{
    public static AppPreferences Sanitize(AppPreferences p)
    {
        var defaults = new AppPreferences();

        p.Favorites ??= [];
        new FavoritesManager(p).Normalize();

        if (!Enum.IsDefined(p.ChartRange)) p.ChartRange = defaults.ChartRange;
        if (!Enum.IsDefined(p.Theme)) p.Theme = defaults.Theme;

        p.Compact ??= new CompactPreferences();
        p.Compact.RowCount = Math.Clamp(p.Compact.RowCount, 1, AppPreferences.MaxFavorites);
        const HotkeyModifiers allModifiers = HotkeyModifiers.Alt | HotkeyModifiers.Control | HotkeyModifiers.Shift | HotkeyModifiers.Win;
        p.Compact.HotkeyModifiers &= allModifiers;

        p.Onboarding ??= new OnboardingState();
        p.Rating ??= new RatingState();
        if (p.Rating.ConversionCount < 0) p.Rating.ConversionCount = 0;
        if (p.Rating.ActiveDays < 0) p.Rating.ActiveDays = 0;

        return p;
    }
}
