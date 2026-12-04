using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using xRate.Core.Helpers;
using xRate.Presentation.Launch;

namespace xRate.App.Hosting;

/// <summary>
/// Interface language override (<c>ApplicationLanguages.PrimaryLanguageOverride</c>, persisted by Windows for the
/// package), set once before <c>Application.Start</c>:
/// <list type="bullet">
/// <item>normal launch: the user preference <c>LanguageOverride</c> read from preferences.json (empty: system
/// languages), so a demo session never leaves its language behind and the value is written at most once;</item>
/// <item>demo: only when <c>--lang</c> is given; the previous value is put back by <see cref="RestoreAfterDemo"/>
/// at exit.</item>
/// </list>
/// </summary>
public static class StartupLanguage
{
    private const string LanguageOverrideProperty = "LanguageOverride";

    private static bool _demoOverrideApplied;
    private static string? _previousOverride;

    /// <summary>
    /// Language override in effect for this launch (phase 8: texts and culture of the numbers), set by
    /// <see cref="ApplyBeforeStart"/>: the preference, the demo <c>--lang</c>, or in a demo without <c>--lang</c> the
    /// override left by Windows; null = system languages.
    /// </summary>
    public static string? EffectiveOverride { get; private set; }

    /// <summary>Before <c>Application.Start</c>: see the class summary.</summary>
    public static void ApplyBeforeStart(LaunchOptions launch)
    {
        ArgumentNullException.ThrowIfNull(launch);
        if (launch.Demo)
        {
            if (string.IsNullOrWhiteSpace(launch.Language))
            {
                EffectiveOverride = Normalize(Get());
                return;
            }
            _previousOverride = Get();
            _demoOverrideApplied = Set(launch.Language);
            EffectiveOverride = Normalize(launch.Language);
            return;
        }

        EffectiveOverride = ReadPreferredLanguage();
        Set(EffectiveOverride);
    }

    /// <summary>
    /// Applies <paramref name="languageOverride"/> when set (nothing otherwise). Kept for callers that change the
    /// preference after the start; the launch itself already applied it in <see cref="ApplyBeforeStart"/>.
    /// </summary>
    public static void ApplyPreference(string? languageOverride)
    {
        if (!string.IsNullOrWhiteSpace(languageOverride)) Set(languageOverride.Trim());
    }

    /// <summary>Demo exit: puts back the override present before the demo <c>--lang</c> (no-op otherwise).</summary>
    public static void RestoreAfterDemo()
    {
        if (!_demoOverrideApplied) return;
        _demoOverrideApplied = false;
        Set(_previousOverride);
    }

    /// <summary><c>LanguageOverride</c> of preferences.json; null when absent, empty or unreadable.</summary>
    internal static string? ReadPreferredLanguage()
    {
        try
        {
            PathHelper.Initialize();
            string path = PathHelper.GetPreferencesPath();
            if (!File.Exists(path)) return null;

            // JsonDocument: no reflection, no generated context needed for a single property.
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty(LanguageOverrideProperty, out var value)
                && value.ValueKind == JsonValueKind.String)
            {
                string? language = value.GetString()?.Trim();
                return string.IsNullOrEmpty(language) ? null : language;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Debug.WriteLine($"StartupLanguage: preferences not read: {ex.Message}");
        }
        return null;
    }

    private static string? Normalize(string? language) =>
        string.IsNullOrWhiteSpace(language) ? null : language.Trim();

    private static string? Get()
    {
        try
        {
            return Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"StartupLanguage: override not read: {ex.Message}");
            return null;
        }
    }

    /// <returns>True when the override now has the requested value.</returns>
    private static bool Set(string? language)
    {
        try
        {
            string value = language ?? string.Empty;
            if (!string.Equals(Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride, value, StringComparison.Ordinal))
                Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = value;
            return true;
        }
        catch (Exception ex)
        {
            // Invalid tag or API unavailable: the system languages stay in use.
            Debug.WriteLine($"StartupLanguage: override '{language}' not applied: {ex.Message}");
            return false;
        }
    }
}
