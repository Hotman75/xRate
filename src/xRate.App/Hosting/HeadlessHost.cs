using xRate.App.Background;
using xRate.App.Localization;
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

    /// <summary>Texts of the notifications (resw of <c>LanguageOverride</c>, English per missing key).</summary>
    public IAppTexts Texts { get; }

    /// <summary>
    /// Builds the services. Throws when the Core services cannot be built (the caller exits the COM server).
    /// </summary>
    public static HeadlessHost Create(IAppTexts? texts = null)
    {
        PathHelper.Initialize();

        // Phase 8 (PHASE6.md §12 Q7, PHASE8.md probe T0.a): same language and culture as the window, read from
        // preferences.json before the core. The global PrimaryLanguageOverride is never rewritten from here: the
        // strings use an explicit resource context (MrtStringSource).
        string? language = StartupLanguage.ReadPreferredLanguage();
        StartupCulture.Apply(language);
        var textSet = texts is null
            ? AppTextsFactory.Create(language, ignoreAppOverride: true)
            : new AppTextSet(texts, texts.Sync, AppTextsFactory.WidgetTextsOf(texts, texts.Sync));

        var core = CoreServicesFactory.Create(new CoreServicesOptions { WidgetTexts = textSet.Widget });
        return new HeadlessHost(core, textSet.App);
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
