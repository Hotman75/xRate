using System;
using xRate.Core.Hosting;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Preferences;

namespace xRate.App.Hosting;

/// <summary>Options de <see cref="AppHost.Create(AppHostOptions?)"/>.</summary>
public sealed record AppHostOptions
{
    /// <summary>Options du cœur (mode démo, horloge).</summary>
    public CoreServicesOptions Core { get; init; } = new();

    /// <summary>
    /// Construction du cœur ; null = <see cref="CoreServicesFactory.Create(CoreServicesOptions)"/>
    /// (PathHelper.Initialize() doit avoir été appelé).
    /// </summary>
    public Func<CoreServicesOptions, CoreServices>? CoreFactory { get; init; }

    /// <summary>
    /// Construction du contrôleur de tableau. Le troisième argument est le <see cref="PreferencesUpdater"/>
    /// unique de l'hôte (<see cref="AppHost.PreferencesUpdater"/>), à transmettre au contrôleur :
    /// <c>(core, ui, updater) => new BoardController(core.Rates, core.Preferences, updater, core.History, core.Catalog, ui, options)</c>.
    /// Null = <see cref="AppHost.Board"/> reste null.
    /// </summary>
    public Func<CoreServices, IUiDispatcher, PreferencesUpdater, IBoardController>? BoardFactory { get; init; }

    /// <summary>
    /// Textes d'interface ; null = <see cref="xRate.App.Localization.AppTextsFactory"/> (resw de
    /// <see cref="StartupLanguage.EffectiveOverride"/>, repli <see cref="xRate.Presentation.Text.EnglishAppTexts"/> par clé).
    /// </summary>
    public IAppTexts? Texts { get; init; }
}
