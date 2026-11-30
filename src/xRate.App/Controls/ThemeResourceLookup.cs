using Microsoft.UI.Xaml;
using Windows.UI.ViewManagement;

namespace xRate.App.Controls;

/// <summary>
/// Resolves a theme resource of the application (Themes/Tokens.xaml ThemeDictionaries) for the theme of an
/// element, for controls built in code where <c>{ThemeResource}</c> is not available. Searches merged
/// dictionaries recursively; the "HighContrast" dictionary wins when Windows contrast themes are on.
/// Callers re-resolve on <see cref="FrameworkElement.ActualThemeChanged"/> and <see cref="HighContrastWatcher.Changed"/>.
/// </summary>
internal static class ThemeResourceLookup
{
    private static readonly AccessibilitySettings s_accessibility = new();

    /// <summary>Resource <paramref name="key"/> for <paramref name="theme"/>, or null when not found.</summary>
    public static object? Find(string key, ElementTheme theme)
    {
        string themeKey = s_accessibility.HighContrast ? "HighContrast"
            : theme == ElementTheme.Light ? "Light"
            : "Dark";
        var resources = Application.Current?.Resources;
        if (resources is null) return null;
        return Search(resources, key, themeKey)
            ?? (resources.TryGetValue(key, out var plain) ? plain : null);
    }

    private static object? Search(ResourceDictionary dictionary, string key, string themeKey)
    {
        if (dictionary.ThemeDictionaries.TryGetValue(themeKey, out var td)
            && td is ResourceDictionary themed
            && themed.TryGetValue(key, out var value))
            return value;

        // Last merged dictionary wins, as in XAML lookup.
        var merged = dictionary.MergedDictionaries;
        for (int i = merged.Count - 1; i >= 0; i--)
        {
            if (Search(merged[i], key, themeKey) is { } found) return found;
        }
        return null;
    }
}
