using System;
using xRate.App.Appearance;
using xRate.App.Localization;
using xRate.App.Services;
using xRate.Core.Hosting;
using xRate.Core.Services;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Preferences;
using xRate.Presentation.Text;

namespace xRate.App.Hosting;

/// <summary>
/// Racine de composition de l'app (manuelle : ni conteneur ni réflexion, compatible trimming).
/// Une seule instance par processus, créée sur le thread UI par App.OnLaunched :
/// <c>PathHelper.Initialize()</c> → <see cref="Create(AppHostOptions?)"/> → <c>new MainWindow()</c>.
/// </summary>
public sealed class AppHost
{
    private AppHost(
        CoreServices core,
        WinUiDispatcher dispatcher,
        ClipboardService clipboard,
        LiveRegionAnnouncer announcer,
        AppearanceService appearance,
        PreferencesUpdater preferencesUpdater,
        IBoardController? board,
        IAppTexts texts)
    {
        Core = core;
        Dispatcher = dispatcher;
        Clipboard = clipboard;
        Announcer = announcer;
        Appearance = appearance;
        PreferencesUpdater = preferencesUpdater;
        Board = board;
        Texts = texts;
    }

    /// <summary>Hôte du processus ; null avant <see cref="Create(AppHostOptions?)"/>.</summary>
    public static AppHost? Current { get; private set; }

    /// <summary>Services du cœur (une seule instance de CurrencyService, catalogue, préférences…).</summary>
    public CoreServices Core { get; }

    /// <summary>Taux et conversions (= <see cref="CoreServices.Rates"/>), via son contrat.</summary>
    public IRatesService Rates => Core.Rates;

    /// <summary>Thread UI.</summary>
    public IUiDispatcher Dispatcher { get; }

    /// <summary>Presse-papiers.</summary>
    public IClipboardService Clipboard { get; }

    /// <summary>Annonces Narrateur ; la fenêtre principale y attache sa région live (<see cref="LiveRegionAnnouncer.Attach"/>).</summary>
    public LiveRegionAnnouncer Announcer { get; }

    /// <summary>Thème et accent partagés par les fenêtres.</summary>
    public AppearanceService Appearance { get; }

    /// <summary>
    /// Seul point d'écriture de preferences.json côté app : une instance par processus, partagée par le
    /// contrôleur de tableau et les fenêtres (placement). À vider (<see cref="PreferencesUpdater.FlushAsync"/>) avant de quitter.
    /// </summary>
    public PreferencesUpdater PreferencesUpdater { get; }

    /// <summary>Contrôleur du tableau ; null tant qu'aucune <see cref="AppHostOptions.BoardFactory"/> n'est fournie.</summary>
    public IBoardController? Board { get; }

    /// <summary>Textes d'interface (resw de la langue du lancement, repli anglais par clé : phase 8).</summary>
    public IAppTexts Texts { get; }

    /// <summary>
    /// Compose les services, une seule fois par processus, sur le thread UI.
    /// </summary>
    /// <exception cref="InvalidOperationException">Déjà créé, ou appelé hors du thread UI.</exception>
    public static AppHost Create(AppHostOptions? options = null)
    {
        if (Current is not null)
            throw new InvalidOperationException("AppHost.Create must be called once per process.");

        options ??= new AppHostOptions();

        // Thread UI d'abord : échoue tôt, avant toute lecture de fichier.
        var dispatcher = WinUiDispatcher.ForCurrentThread();

        var core = options.CoreFactory is { } factory
            ? factory(options.Core)
            : CoreServicesFactory.Create(options.Core);

        var updater = new PreferencesUpdater(core.Preferences, core.Time);
        var board = options.BoardFactory?.Invoke(core, dispatcher, updater);

        Current = new AppHost(
            core,
            dispatcher,
            new ClipboardService(),
            new LiveRegionAnnouncer(),
            new AppearanceService(),
            updater,
            board,
            options.Texts ?? AppTextsFactory.Create(StartupLanguage.EffectiveOverride).App);
        return Current;
    }
}
