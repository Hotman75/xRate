using System;
using System.Globalization;
using System.IO;
using System.Threading;
using xRate.Core.Helpers;
using xRate.Presentation.Localization;
using xRate.Presentation.Palette;

namespace xRateExt.Helpers;

/// <summary>
/// Interface language of the extension (phase 11, Q4/V10): the language chosen in the app (<c>LanguageOverride</c> of
/// preferences.json), read once at startup; null keeps the Windows display language. Read only: never writes a file.
/// </summary>
/// <remarks>
/// Debug builds still read <c>lang-override.txt</c> of the shared folder first (test aid of the prototype, formerly in
/// <see cref="Loc"/>). A change of language in the app applies when Command Palette restarts the extension.
/// </remarks>
internal static class ExtensionLanguage
{
    private static readonly Lazy<string?> _tag = new(Read, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Tag of one of the 7 interface languages ("fr-FR", "zh-Hans"…), or null for the Windows language.</summary>
    public static string? Tag => _tag.Value;

    /// <summary>
    /// Reads the language and applies the culture of numbers and dates as the app does (<see cref="FormatCulturePolicy"/>,
    /// to <see cref="CultureInfo.DefaultThreadCurrentCulture"/>: COM and thread-pool threads). Call once at startup,
    /// after <see cref="PathHelper.Initialize"/>. Never throws.
    /// </summary>
    public static void Initialize()
    {
        try
        {
            string? tag = Tag;
            if (tag is null) return;

            CultureInfo culture = FormatCulturePolicy.Resolve(tag, CultureInfo.CurrentCulture);
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.CurrentCulture = culture;

            var uiCulture = CultureInfo.GetCultureInfo(tag);
            CultureInfo.DefaultThreadCurrentUICulture = uiCulture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
#pragma warning disable CA1031 // Unknown culture: Windows settings kept.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Extension language not applied: {ex.Message}");
        }
    }

    private static string? Read() => PaletteLanguageOverride.Resolve(ReadDebugOverride()) ?? ReadPreferences();

    /// <summary>
    /// <c>LanguageOverride</c> of preferences.json, opened read-only and shared, with short retries while the app
    /// replaces it (phase 11 review: <see cref="SharedFileReader"/>, the read of <c>AtomicFile</c>).
    /// </summary>
    private static string? ReadPreferences()
    {
        try
        {
            string path = PathHelper.GetPreferencesPath();
            return SharedFileReader.TryReadAllText(path, out string json)
                ? PaletteLanguageOverride.FromPreferencesJson(json)
                : null;
        }
#pragma warning disable CA1031 // Unreadable preferences: Windows language.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }

    /// <summary>Debug only: one BCP-47 tag in <c>lang-override.txt</c> of the shared folder.</summary>
    private static string? ReadDebugOverride()
    {
#if DEBUG
        try
        {
            string path = Path.Combine(PathHelper.GetAppDataFolder(), "lang-override.txt");
            return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
        }
#pragma warning disable CA1031 // Unreadable override: preferences, then Windows language.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
#else
        return null;
#endif
    }
}
