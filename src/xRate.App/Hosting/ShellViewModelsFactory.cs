using System;
using System.Threading.Tasks;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Alerts;
using xRate.Presentation.Board;
using xRate.Presentation.Hotkeys;
using xRate.Presentation.Localization;
using xRate.Presentation.Onboarding;
using xRate.Presentation.Rating;
using xRate.Presentation.Shell;
using xRate.Presentation.Tray;
using xRate.Presentation.ViewModels;

namespace xRate.App.Hosting;

/// <summary>
/// Builds the shell ViewModels (compact window, shortcut, notification area, welcome, rating)
/// from the process <see cref="AppHost"/>. Manual composition, no reflection.
/// </summary>
public static class ShellViewModelsFactory
{
    /// <summary>Global shortcut controller (not started: call <see cref="HotkeyController.Start"/>).</summary>
    public static HotkeyController CreateHotkeys(AppHost host, IGlobalHotkey hotkey)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(hotkey);
        return new HotkeyController(hotkey, host.Core.Preferences, host.Dispatcher);
    }

    /// <summary>Shortcut controller of <paramref name="slot"/> (<see cref="HotkeySlot.Clipboard"/>: id 2, Ctrl+Alt+C; <see cref="HotkeySlot.QuickConvert"/>: id 3, Ctrl+Alt+K). Not started.</summary>
    public static HotkeyController CreateHotkeys(AppHost host, IGlobalHotkey hotkey, HotkeySlot slot)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(hotkey);
        ArgumentNullException.ThrowIfNull(slot);
        return new HotkeyController(hotkey, host.Core.Preferences, host.Dispatcher, slot);
    }

    /// <summary>Settings panel ViewModel, shortcut tried through <paramref name="hotkeys"/> (null: demo, written without trial).</summary>
    public static SettingsViewModel CreateSettings(AppHost host, HotkeyController? hotkeys)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new SettingsViewModel(host.Core.Preferences, Update(host), host.Dispatcher, host.Texts, hotkeys);
    }

    /// <summary>
    /// Same, clipboard shortcut tried through <paramref name="clipboardHotkeys"/> (null: demo, written without trial).
    /// "Start with Windows" over <see cref="StartupTaskRegistration"/> (none in demo nor without package
    /// identity: the setting is hidden).
    /// </summary>
    public static SettingsViewModel CreateSettings(AppHost host, HotkeyController? hotkeys, HotkeyController? clipboardHotkeys) =>
        CreateSettings(host, hotkeys, clipboardHotkeys, quickConvertHotkeys: null);

    /// <summary>
    /// Same, with the "Quick convert shortcut" tried through <paramref name="quickConvertHotkeys"/>
    /// (null: demo, written without trial).
    /// </summary>
    public static SettingsViewModel CreateSettings(
        AppHost host,
        HotkeyController? hotkeys,
        HotkeyController? clipboardHotkeys,
        HotkeyController? quickConvertHotkeys)
    {
        ArgumentNullException.ThrowIfNull(host);
        IStartupRegistration? startup = host.Core.IsDemo ? null : StartupTaskRegistration.TryCreate();
        return new SettingsViewModel(
            host.Core.Preferences, Update(host), host.Dispatcher, host.Texts, hotkeys, clipboardHotkeys, quickConvertHotkeys, startup);
    }

    /// <summary>
    /// "Language" settings section. Demo: language in use = <paramref name="demoLanguageInUse"/>
    /// (demo <c>--lang</c>, <c>StartupLanguage.EffectiveOverride</c>), nothing written; otherwise the
    /// <c>LanguageOverride</c> of the preferences read at launch.
    /// </summary>
    public static LanguageViewModel CreateLanguage(AppHost host, string? demoLanguageInUse)
    {
        ArgumentNullException.ThrowIfNull(host);
        var core = host.Core;
        return core.IsDemo
            ? new LanguageViewModel(core.Preferences, Update(host), host.Dispatcher, host.Texts, isDemo: true, demoLanguageInUse)
            : new LanguageViewModel(core.Preferences, Update(host), host.Dispatcher, host.Texts, isDemo: false);
    }

    /// <summary>"Copied" feedback of the compact window (its own toast, same clipboard and announcer).</summary>
    public static CopyFeedbackViewModel CreateCopyFeedback(AppHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new CopyFeedbackViewModel(host.Clipboard, host.Texts, host.Announcer, host.Dispatcher, host.Core.Time, host.Core.Preferences);
    }

    /// <summary>Compact window ViewModel, sharing the board of the main window; Expand and X go through <paramref name="shell"/>.</summary>
    public static CompactViewModel CreateCompact(AppHost host, CopyFeedbackViewModel copy, ShellCoordinator shell)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new CompactViewModel(
            RequireBoard(host), copy, host.Texts, host.Core.Preferences, Update(host), host.Dispatcher, shell);
    }

    /// <summary>Notification area icon ViewModel.</summary>
    public static TrayViewModel CreateTray(AppHost host, ITrayIcon icon, ITrayMenuPresenter menu, ShellCoordinator shell)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new TrayViewModel(icon, menu, shell, host.Texts);
    }

    /// <summary>
    /// Icon ViewModel with the live tooltip (rate of the selected pair, offline state) and, with a
    /// <paramref name="popup"/>, the "Quick convert" menu entry (id 4).
    /// </summary>
    public static TrayViewModel CreateTray(
        AppHost host, ITrayIcon icon, ITrayMenuPresenter menu, ShellCoordinator shell, ITrayPopup? popup)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new TrayViewModel(icon, menu, shell, host.Texts, RequireBoard(host), host.Rates, host.Dispatcher, popup);
    }

    /// <summary>Welcome dialog ViewModel.</summary>
    public static OnboardingViewModel CreateOnboarding(AppHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        // Currency names in the language of the texts, read time only.
        var catalog = TextsLanguage.LocalizeCatalog(host.Core.Catalog, host.Texts);
        return new OnboardingViewModel(host.Core.Preferences, Update(host), RequireBoard(host), catalog, host.Texts);
    }

    /// <summary>Counts the stable conversions for the rating prompt (nothing in demo).</summary>
    public static ConversionTracker CreateConversionTracker(AppHost host, bool isDemo)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new ConversionTracker(RequireBoard(host), host.Core.Preferences, Update(host), host.Core.Time, isDemo);
    }

    /// <summary>Rating prompt (InfoBar) ViewModel (never shown in demo).</summary>
    public static RatingPromptViewModel CreateRatingPrompt(AppHost host, IStoreReview storeReview, bool isDemo)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new RatingPromptViewModel(host.Core.Preferences, Update(host), storeReview, host.Core.Time, isDemo, host.Texts);
    }

    /// <summary>
    /// "Rate alerts" ViewModel (Settings section and favorite menu); current rate of a pair not on the board read
    /// from the shared cache (no network call).
    /// </summary>
    public static AlertsViewModel CreateAlerts(AppHost host, AlertScheduleSynchronizer schedule, IAlertNotifier notifier)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(notifier);
        var rates = host.Rates;
        return new AlertsViewModel(
            host.Core.AlertManager,
            RequireBoard(host),
            schedule,
            notifier,
            host.Announcer,
            host.Dispatcher,
            host.Texts,
            (@base, quote) => rates.GetCachedRates(@base, [quote]).TryGetValue(quote, out double rate) ? rate : null);
    }

    private static IBoardController RequireBoard(AppHost host) =>
        host.Board ?? throw new InvalidOperationException("AppHostOptions.BoardFactory is required for the shell.");

    // Lambda, not a method group: UpdateAsync has an optional CancellationToken.
    private static Func<Action<AppPreferences>, Task> Update(AppHost host)
    {
        var updater = host.PreferencesUpdater;
        return mutate => updater.UpdateAsync(mutate);
    }
}
