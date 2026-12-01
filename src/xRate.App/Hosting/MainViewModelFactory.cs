using System;
using xRate.Presentation.Abstractions;
using xRate.Presentation.ViewModels;

namespace xRate.App.Hosting;

/// <summary>Builds the full main screen ViewModel (phase 3) from the process <see cref="AppHost"/>.</summary>
public static class MainViewModelFactory
{
    /// <exception cref="InvalidOperationException">The host has no board controller (<see cref="AppHostOptions.BoardFactory"/>).</exception>
    /// <param name="settings">Settings panel already built (with the shortcut controller); null: built by the ViewModel.</param>
    public static MainViewModel Create(AppHost host, IDefaultPairStore defaultPairs, SettingsViewModel? settings = null)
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
            core.Catalog,
            defaultPairs);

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
