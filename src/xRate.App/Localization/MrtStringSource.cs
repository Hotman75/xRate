using System;
using System.Diagnostics;
using Microsoft.Windows.ApplicationModel.Resources;
using xRate.Presentation.Localization;
using xRate.Presentation.Text.Resources;

namespace xRate.App.Localization;

/// <summary>
/// <see cref="IStringSource"/> over MRT Core (<c>Strings/&lt;lang&gt;/Resources.resw</c> of the package, phase 8 §3).
/// Always an explicit <see cref="ResourceContext"/>: with a language override its <c>Language</c> qualifier is set
/// to it, so the headless processes (widget, background task) follow <c>LanguageOverride</c> without rewriting the
/// global <c>PrimaryLanguageOverride</c> (PHASE8.md, probe T0.a); without override the context follows the
/// application languages (Windows display language, or the override applied by the window process).
/// Never throws: no resources.pri, unknown key or empty value → null (the caller falls back to English).
/// </summary>
public sealed class MrtStringSource : IStringSource
{
    private const string LanguageQualifier = "Language";
    private const string DefaultLanguageTag = "en-US";

    private readonly ResourceMap? _map;
    private readonly ResourceContext? _context;

    private MrtStringSource(ResourceMap? map, ResourceContext? context, string languageTag)
    {
        _map = map;
        _context = context;
        LanguageTag = languageTag;
    }

    /// <summary>Tag of the interface language served ("fr-FR"), one of <see cref="LanguageCatalog.All"/>.</summary>
    public string LanguageTag { get; }

    /// <summary>
    /// Source of the resw strings in <paramref name="languageOverride"/> (BCP-47 tag), or in the application languages
    /// when null or blank. Never throws: without resources, every lookup returns null.
    /// </summary>
    /// <param name="ignoreAppOverride">Without an override: use the Windows user languages instead of the
    /// package-wide <c>PrimaryLanguageOverride</c> (windowless processes, see HeadlessHost).</param>
    public static MrtStringSource Create(string? languageOverride, bool ignoreAppOverride = false)
    {
        string? forced = string.IsNullOrWhiteSpace(languageOverride) ? null : languageOverride.Trim();
        try
        {
            var manager = new ResourceManager();
            var context = manager.CreateResourceContext();
            if (forced is not null) TrySetLanguage(context, forced);
            else if (ignoreAppOverride && UserLanguages() is { } windows) TrySetLanguage(context, windows);

            var map = manager.MainResourceMap.GetSubtree("Resources");
            return new MrtStringSource(map, context, ResolveTag(ReadLanguages(context), forced));
        }
        catch (Exception ex)
        {
            // Unpackaged run or missing resources.pri: English fallback everywhere.
            Debug.WriteLine($"MrtStringSource: resources unavailable: {ex.Message}");
            return new MrtStringSource(null, null, LanguageCatalog.Find(forced)?.Tag ?? DefaultLanguageTag);
        }
    }

    public string? Find(string key)
    {
        if (_map is null || _context is null || string.IsNullOrEmpty(key)) return null;
        try
        {
            string? value = _map.TryGetValue(key, _context)?.ValueAsString;
            return string.IsNullOrEmpty(value) ? null : value;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"MrtStringSource: '{key}' not read: {ex.Message}");
            return null;
        }
    }

    private static void TrySetLanguage(ResourceContext context, string language)
    {
        try
        {
            context.QualifierValues[LanguageQualifier] = language;
        }
        catch (Exception ex)
        {
            // Invalid tag: the application languages stay in use.
            Debug.WriteLine($"MrtStringSource: language '{language}' not applied: {ex.Message}");
        }
    }

    /// <summary>Windows display languages ("fr-FR;en-US"), or null when unreadable.</summary>
    private static string? UserLanguages()
    {
        try
        {
            var languages = global::Windows.System.UserProfile.GlobalizationPreferences.Languages;
            return languages.Count == 0 ? null : string.Join(";", languages);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? ReadLanguages(ResourceContext context)
    {
        try
        {
            return context.QualifierValues.TryGetValue(LanguageQualifier, out string? value) ? value : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// First language of the context list ("fr-CA;en-US") served by xRate, as MRT picks the resw folder;
    /// the override when the list is unreadable; en-US otherwise (default language of the package).
    /// </summary>
    internal static string ResolveTag(string? languages, string? forced)
    {
        if (!string.IsNullOrWhiteSpace(languages))
        {
            foreach (string tag in languages.Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (LanguageCatalog.Find(tag) is { } language) return language.Tag;
            }
        }
        return LanguageCatalog.Find(forced)?.Tag ?? DefaultLanguageTag;
    }
}
