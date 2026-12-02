using System;
using System.Diagnostics;
using System.Globalization;
using xRate.Presentation.Localization;

namespace xRate.App.Hosting;

/// <summary>
/// Culture of the numbers and dates of the process (phase 8 §2.2, T6): <see cref="FormatCulturePolicy"/> applied to
/// <see cref="CultureInfo.DefaultThreadCurrentCulture"/> (thread pool, MTA and COM threads) and to the current
/// thread, once at startup and before any composition (<c>BoardControllerOptions</c> copies texts and formats at
/// construction, PHASE8.md probe T0.d):
/// <list type="bullet">
/// <item>window process: in <c>Program.Main</c> after <see cref="StartupLanguage.ApplyBeforeStart"/>, before
/// <c>Application.Start</c> (demo <c>--lang</c> included);</item>
/// <item>headless processes (widget, background task): in <c>HeadlessHost.Create</c>, before the Core services.</item>
/// </list>
/// <c>UserCulture.Current</c> (= <see cref="CultureInfo.CurrentCulture"/>) and the formatters follow it.
/// </summary>
public static class StartupCulture
{
    private static CultureInfo? _regional;

    /// <summary>Culture applied by the last <see cref="Apply"/>; null before.</summary>
    public static CultureInfo? Applied { get; private set; }

    /// <summary>
    /// Applies the culture resolved from <paramref name="languageOverride"/> and the Windows regional format (read
    /// on the first call, so a second call never compounds). Returns the culture applied. Never throws.
    /// </summary>
    /// <param name="languageOverride"><c>LanguageOverride</c> of the preferences, or demo <c>--lang</c>; null = system.</param>
    public static CultureInfo Apply(string? languageOverride)
    {
        _regional ??= CultureInfo.CurrentCulture;
        CultureInfo culture;
        try
        {
            culture = FormatCulturePolicy.Resolve(languageOverride, _regional);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"StartupCulture: regional format kept: {ex.Message}");
            culture = _regional;
        }

        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentCulture = culture;
        Applied = culture;
        return culture;
    }
}
