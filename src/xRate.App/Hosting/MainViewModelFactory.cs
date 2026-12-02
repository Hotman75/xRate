using System;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Localization;
using xRate.Presentation.ViewModels;

namespace xRate.App.Hosting;

/// <summary>Builds the full main screen ViewModel (phase 3) from the process <see cref="AppHost"/>.</summary>
public static class MainViewModelFactory
{
    /// <exception cref="InvalidOperationException">The host has no board controller (<see cref="AppHostOptions.BoardFactory"/>).</exception>
    /// <param name="settings">Settings panel already built (with the shortcut controller); null: built by the ViewModel.</param>
    public static MainViewModel Create(AppHost host, IDefaultPairStore defaultPairs, SettingsViewModel? settings = null) =>
        Create(host, defaultPairs, settings, fileDialogs: null);

    /// <summary>
    /// Same, phase 7b: with <paramref name="fileDialogs"/> the chart gets the "Custom" range, its statistics and the
    /// CSV export (free-range series of <c>CoreServices.HistoryRange</c>; export unavailable in demo).
    /// </summary>
    public static MainViewModel Create(
        AppHost host, IDefaultPairStore defaultPairs, SettingsViewModel? settings, IFileDialogs? fileDialogs)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(defaultPairs);

        var board = host.Board ?? throw new InvalidOperationException("AppHostOptions.BoardFactory is required for the main screen.");
        var core = host.Core;
        var updater = host.PreferencesUpdater;

        var services = new MainViewModelServices(
            core.History,
            core.Preferences,
            // Lambda, not a method group: UpdateAsync has an optional CancellationToken.
            mutate => updater.UpdateAsync(mutate),
            // Phase 8 (T10): currency names in the language of the texts (picker, source card), read time only.
            TextsLanguage.LocalizeCatalog(core.Catalog, host.Texts),
            defaultPairs)
        {
            HistoryRange = fileDialogs is null ? null : core.HistoryRange,
            FileDialogs = fileDialogs,
            IsDemo = core.IsDemo,
        };

        return new MainViewModel(
            board,
            host.Rates,
            host.Clipboard,
            host.Announcer,
            host.Dispatcher,
            host.Texts,
            core.Time,
            services,
            settings);
    }
}
