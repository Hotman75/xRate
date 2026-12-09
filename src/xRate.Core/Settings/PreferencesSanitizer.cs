namespace xRate.Core.Settings;

/// <summary>
/// Repairs a deserialized <see cref="AppPreferences"/> (hand-edited file, other version):
/// null objects, out-of-range enums, out-of-bounds numbers, invalid favorites.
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
        if (!Enum.IsDefined(p.CopyDecimalSeparator)) p.CopyDecimalSeparator = defaults.CopyDecimalSeparator;
        if (!Enum.IsDefined(p.TrendPeriod)) p.TrendPeriod = defaults.TrendPeriod;

        p.Compact ??= new CompactPreferences();
        p.Compact.RowCount = Math.Clamp(p.Compact.RowCount, 1, AppPreferences.MaxFavorites); // obsolete, still kept sane for older versions
        const HotkeyModifiers allModifiers = HotkeyModifiers.Alt | HotkeyModifiers.Control | HotkeyModifiers.Shift | HotkeyModifiers.Win;
        p.Compact.HotkeyModifiers &= allModifiers;
        // Resized compact window: both dimensions or none (automatic size), within bounds.
        if (p.Compact.Width is not int width || p.Compact.Height is not int height || width <= 0 || height <= 0)
        {
            p.Compact.Width = null;
            p.Compact.Height = null;
        }
        else
        {
            p.Compact.Width = Math.Clamp(width, CompactPreferences.MinWidth, CompactPreferences.MaxWidth);
            p.Compact.Height = Math.Clamp(height, CompactPreferences.MinHeight, CompactPreferences.MaxHeight);
        }

        p.Onboarding ??= new OnboardingState();
        p.Rating ??= new RatingState();
        if (p.Rating.ConversionCount < 0) p.Rating.ConversionCount = 0;
        if (p.Rating.ActiveDays < 0) p.Rating.ActiveDays = 0;

        // Fees, custom rates, clipboard shortcut, history.
        p.Fees ??= new FeePreferences();
        p.Fees.Percent = double.IsFinite(p.Fees.Percent)
            ? Math.Clamp(p.Fees.Percent, FeePreferences.MinPercent, FeePreferences.MaxPercent)
            : 0;
        if (!Enum.IsDefined(p.Fees.Preset)) p.Fees.Preset = FeePreset.None;

        p.CustomRates = CustomRatesSanitizer.Sanitize(p.CustomRates);

        p.ClipboardHotkey ??= new ClipboardHotkeyPreferences();
        p.ClipboardHotkey.Modifiers &= allModifiers;
        if (p.ClipboardHotkey.Key is <= 0 or > 0xFF) p.ClipboardHotkey.Key = ClipboardHotkeyPreferences.DefaultKey;

        p.QuickConvertHotkey ??= new QuickConvertHotkeyPreferences();
        p.QuickConvertHotkey.Modifiers &= allModifiers;
        if (p.QuickConvertHotkey.Key is <= 0 or > 0xFF) p.QuickConvertHotkey.Key = QuickConvertHotkeyPreferences.DefaultKey;

        // Chart range, theme, compare (after the favorites are normalized). Null (no explicit choice) is kept.
        p.CompareSelection = SanitizeCompareSelection(p.CompareSelection, p.Favorites);

        return p;
    }

    /// <summary>
    /// Compare selection (<see cref="AppPreferences.CompareSelection"/>): null kept (no explicit choice); otherwise valid
    /// codes (upper case), present in <paramref name="favorites"/>, without duplicates, at most
    /// <see cref="ComparisonSelection.MaxSeries"/>, order kept.
    /// </summary>
    internal static List<string>? SanitizeCompareSelection(List<string>? selection, List<string> favorites)
    {
        if (selection is null) return null;

        var cleaned = new List<string>(ComparisonSelection.MaxSeries);
        foreach (var raw in selection)
        {
            var code = FavoritesManager.NormalizeCode(raw);
            if (code is null
                || !favorites.Contains(code, StringComparer.OrdinalIgnoreCase)
                || cleaned.Contains(code, StringComparer.OrdinalIgnoreCase)) continue;
            cleaned.Add(code);
            if (cleaned.Count == ComparisonSelection.MaxSeries) break;
        }
        return cleaned;
    }
}
