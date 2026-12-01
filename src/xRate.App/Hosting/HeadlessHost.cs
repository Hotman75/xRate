using xRate.App.Background;
using xRate.App.Notifications;
using xRate.App.Widgets;
using xRate.Core.Helpers;
using xRate.Core.Hosting;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Core.Widgets;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Alerts;
using xRate.Presentation.Text;

namespace xRate.App.Hosting;

/// <summary>
/// Composition root of the headless COM modes (widget provider, background task): no <see cref="AppHost"/>, no
/// window, no UI thread. <c>PathHelper.Initialize()</c> then <see cref="CoreServicesFactory.Create(CoreServicesOptions)"/>
/// (never demo: COM activations come from Windows), plus the native services of phase 6.
/// One instance per process (<see cref="CoreServicesFactory"/> sets process-wide state).
/// </summary>
public sealed class HeadlessHost
{
    private HeadlessHost(CoreServices core, IAppTexts texts)
    {
        Core = core;
        Texts = texts;
        WidgetUpdater = new WidgetUpdater(core.WidgetComposer);
        Notifier = new AlertNotifier();
        BackgroundTask = new BackgroundAlertTaskRegistrar();
        Launcher = new AppLauncher();
    }

    /// <summary>Core services (shared rates cache, preferences, history, alerts, widget cards).</summary>
    public CoreServices Core { get; }

    /// <summary>Rates (= <see cref="CoreServices.Rates"/>), through its contract.</summary>
    public IRatesService Rates => Core.Rates;

    /// <summary>preferences.json (source and favorites of the widget card).</summary>
    public IPreferencesService Preferences => Core.Preferences;

    /// <summary>Widget card JSON (= <see cref="CoreServices.WidgetComposer"/>).</summary>
    public IWidgetCardComposer WidgetComposer => Core.WidgetComposer;

    /// <summary>Pushes the card to the pinned widgets (also the <see cref="IWidgetRefresher"/> of the task).</summary>
    public WidgetUpdater WidgetUpdater { get; }

    /// <summary>Rate alert notifications (shown on an STA thread).</summary>
    public IAlertNotifier Notifier { get; }

    /// <summary>Registration of the hourly alert check (xRate.RateCheck).</summary>
    public IBackgroundAlertTask BackgroundTask { get; }

    /// <summary>Opens xRate on a pair (xrate:// protocol).</summary>
    public IAppLauncher Launcher { get; }

    /// <summary>Texts of the notifications (English until phase 8).</summary>
    public IAppTexts Texts { get; }

    /// <summary>
    /// Builds the services. Throws when the Core services cannot be built (the caller exits the COM server).
    /// </summary>
    public static HeadlessHost Create(IAppTexts? texts = null)
    {
        PathHelper.Initialize();
        var core = CoreServicesFactory.Create(new CoreServicesOptions());
        // TODO phase 8: apply LanguageOverride (PHASE6.md §12 question 7) before composing the texts.
        return new HeadlessHost(core, texts ?? EnglishAppTexts.Instance);
    }

    /// <summary>
    /// Body of the background task: refresh, cache-only alert check, notifications (max 3 + summary), task
    /// schedule sync, widget push.
    /// </summary>
    public BackgroundAlertRun CreateBackgroundAlertRun()
    {
        var pipeline = new AlertCheckPipeline(
            Core.CacheAlertChecker,
            new AlertNotificationComposer(Texts),
            Notifier,
            new AlertScheduleSynchronizer(Core.Alerts, BackgroundTask));
        return new BackgroundAlertRun(Rates, pipeline, WidgetUpdater);
    }
}
