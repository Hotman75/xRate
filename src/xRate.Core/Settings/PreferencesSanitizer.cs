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

        // Phase 7b.
        p.Fees ??= new FeePreferences();
        p.Fees.Percent = double.IsFinite(p.Fees.Percent)
            ? Math.Clamp(p.Fees.Percent, FeePreferences.MinPercent, FeePreferences.MaxPercent)
            : 0;
        if (!Enum.IsDefined(p.Fees.Preset)) p.Fees.Preset = FeePreset.None;

        p.CustomRates = CustomRatesSanitizer.Sanitize(p.CustomRates);

        p.ClipboardHotkey ??= new ClipboardHotkeyPreferences();
        p.ClipboardHotkey.Modifiers &= allModifiers;
        if (p.ClipboardHotkey.Key is <= 0 or > 0xFF) p.ClipboardHotkey.Key = ClipboardHotkeyPreferences.DefaultKey;

        return p;
    }
}
