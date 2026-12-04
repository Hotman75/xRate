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
/// Composition root of the app (manual: no container, no reflection, trimming compatible).
/// A single instance per process, created on the UI thread by App.OnLaunched:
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

    /// <summary>Process host; null before <see cref="Create(AppHostOptions?)"/>.</summary>
    public static AppHost? Current { get; private set; }

    /// <summary>Core services (a single CurrencyService instance, catalog, preferences…).</summary>
    public CoreServices Core { get; }

    /// <summary>Rates and conversions (= <see cref="CoreServices.Rates"/>), through its contract.</summary>
    public IRatesService Rates => Core.Rates;

    /// <summary>Thread UI.</summary>
    public IUiDispatcher Dispatcher { get; }

    /// <summary>Clipboard.</summary>
    public IClipboardService Clipboard { get; }

    /// <summary>Narrator announcements; the main window attaches its live region to it (<see cref="LiveRegionAnnouncer.Attach"/>).</summary>
    public LiveRegionAnnouncer Announcer { get; }

    /// <summary>Theme and accent shared by the windows.</summary>
    public AppearanceService Appearance { get; }

    /// <summary>
    /// Only write point of preferences.json on the app side: one instance per process, shared by the
    /// board controller and the windows (placement). Flush (<see cref="PreferencesUpdater.FlushAsync"/>) before exiting.
    /// </summary>
    public PreferencesUpdater PreferencesUpdater { get; }

    /// <summary>Board controller; null until an <see cref="AppHostOptions.BoardFactory"/> is provided.</summary>
    public IBoardController? Board { get; }

    /// <summary>UI texts (resw of the launch language, English fallback per key).</summary>
    public IAppTexts Texts { get; }

    /// <summary>
    /// Composes the services, once per process, on the UI thread.
    /// </summary>
    /// <exception cref="InvalidOperationException">Already created, or called off the UI thread.</exception>
    public static AppHost Create(AppHostOptions? options = null)
    {
        if (Current is not null)
            throw new InvalidOperationException("AppHost.Create must be called once per process.");

        options ??= new AppHostOptions();

        // UI thread first: fails early, before any file read.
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
