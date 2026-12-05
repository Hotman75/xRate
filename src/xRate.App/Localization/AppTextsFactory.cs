using System;
using System.Diagnostics;
using xRate.Core.Text;
using xRate.Core.Widgets;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Localization;
using xRate.Presentation.Text;
using xRate.Presentation.Text.Resources;

namespace xRate.App.Localization;

/// <summary>
/// Builds the resw-backed texts of the app for the window process (<c>App.OnLaunched</c>) and the
/// headless COM processes (<c>HeadlessHost</c>): <see cref="ResourceAppTexts"/> and <see cref="ResourceSyncTexts"/>
/// over <see cref="MrtStringSource"/>, each missing key falling back to <see cref="EnglishAppTexts"/> /
/// <see cref="EnglishSyncTexts"/>. Never throws: English texts when the resources cannot be read.
/// Call it after <c>StartupCulture</c> (counts and dates composed in the culture of the numbers).
/// </summary>
public static class AppTextsFactory
{
    /// <param name="languageOverride"><c>LanguageOverride</c> of the preferences, or demo <c>--lang</c>; null =
    /// application languages.</param>
    /// <param name="ignoreAppOverride">Windowless processes: without <paramref name="languageOverride"/>, follow the
    /// Windows languages and not the package-wide override (a running or crashed demo <c>--lang</c>).</param>
    public static AppTextSet Create(string? languageOverride, bool ignoreAppOverride = false)
    {
        try
        {
            return Create(MrtStringSource.Create(languageOverride, ignoreAppOverride));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"AppTextsFactory: English texts used: {ex.Message}");
            return English();
        }
    }

    /// <summary>Texts of <paramref name="source"/> (any <see cref="IStringSource"/>).</summary>
    public static AppTextSet Create(IStringSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var app = new ResourceAppTexts(source, EnglishAppTexts.Instance);
        var sync = new ResourceSyncTexts(source, EnglishSyncTexts.Instance);
        return new AppTextSet(app, sync, WidgetTextsOf(app, sync));
    }

    /// <summary>English texts (fallback).</summary>
    public static AppTextSet English()
    {
        var app = EnglishAppTexts.Instance;
        return new AppTextSet(app, app.Sync, WidgetTexts.English);
    }

    /// <summary>
    /// Widget card texts taken from the interface texts (<c>WidgetEquals</c>, <c>WidgetEmpty</c>, <c>WidgetRefresh</c>,
    /// <c>WidgetSwap</c>, <c>WidgetNext</c>).
    /// </summary>
    public static WidgetTexts WidgetTextsOf(IAppTexts app, ISyncTexts sync)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(sync);
        // Currency names follow the language of the texts, like the board and the picker.
        return new WidgetTexts(app.WidgetEquals, app.WidgetEmpty, app.WidgetRefresh, sync)
        {
            CurrencyNamesLanguage = TextsLanguage.Of(app),
            SwapText = app.WidgetSwap,
            NextText = app.WidgetNext,
        };
    }
}
