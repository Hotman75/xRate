using System;
using xRate.Core.Hosting;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Preferences;

namespace xRate.App.Hosting;

/// <summary>Options of <see cref="AppHost.Create(AppHostOptions?)"/>.</summary>
public sealed record AppHostOptions
{
    /// <summary>Core options (demo mode, clock).</summary>
    public CoreServicesOptions Core { get; init; } = new();

    /// <summary>
    /// Core construction; null = <see cref="CoreServicesFactory.Create(CoreServicesOptions)"/>
    /// (PathHelper.Initialize() must have been called).
    /// </summary>
    public Func<CoreServicesOptions, CoreServices>? CoreFactory { get; init; }

    /// <summary>
    /// Board controller construction. The third argument is the single <see cref="PreferencesUpdater"/>
    /// of the host (<see cref="AppHost.PreferencesUpdater"/>), to pass on to the controller:
    /// <c>(core, ui, updater) => new BoardController(core.Rates, core.Preferences, updater, core.History, core.Catalog, ui, options)</c>.
    /// Null = <see cref="AppHost.Board"/> stays null.
    /// </summary>
    public Func<CoreServices, IUiDispatcher, PreferencesUpdater, IBoardController>? BoardFactory { get; init; }

    /// <summary>
    /// UI texts; null = <see cref="xRate.App.Localization.AppTextsFactory"/> (resw of
    /// <see cref="StartupLanguage.EffectiveOverride"/>, <see cref="xRate.Presentation.Text.EnglishAppTexts"/> fallback per key).
    /// </summary>
    public IAppTexts? Texts { get; init; }
}
