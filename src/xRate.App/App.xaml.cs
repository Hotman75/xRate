using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using System;
using xRate.App.Hosting;
using xRate.App.Localization;
using xRate.App.Notifications;
using xRate.Core.Helpers;
using xRate.Core.Hosting;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;
using xRate.Presentation.Launch;
using xRate.Presentation.Localization;
using xRate.Presentation.Preferences;
using xRate.Presentation.Text;

namespace xRate.App;

public partial class App : Application
{
    private readonly LaunchOptions _launch;
    private AppHost? _host;
    private WindowCoordinator? _windows;
    private DispatcherQueue? _dispatcherQueue;

    /// <summary>Normal launch (no option).</summary>
    public App()
        : this(LaunchOptions.Default)
    {
    }

    /// <param name="launch">Options read by Program before the instance check (demo, language, theme, size, screen).</param>
    public App(LaunchOptions launch)
    {
        _launch = launch ?? LaunchOptions.Default;
        this.InitializeComponent();
    }

    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        PathHelper.Initialize();
        // Phase 8: resw-backed texts (English per missing key) in the language of this launch; culture already set
        // by Program (StartupCulture). Same instance for the host and the board errors; widget card texts to the core.
        var textSet = AppTextsFactory.Create(StartupLanguage.EffectiveOverride);
        var texts = textSet.App;
        _host = AppHost.Create(new AppHostOptions
        {
            Core = new CoreServicesOptions
            {
                DemoMode = _launch.Demo,
                DemoShowsWelcome = _launch.Demo && _launch.Screen == DemoScreen.Welcome,
                DemoProfile = DemoProfileInUserCulture(_launch),
                WidgetTexts = textSet.Widget,
            },
            Texts = texts,
            BoardFactory = (core, ui, updater) => new BoardController(
                core.Rates,
                core.Preferences,
                updater,
                core.History,
                // Phase 8 (T10): favorite rows show currency names in the language of the texts.
                TextsLanguage.LocalizeCatalog(core.Catalog, texts),
                ui,
                core.HistoricalRates,
                new BoardControllerOptions
                {
                    // Texte remis dans la carte source puis réévalué : sans séparateur de milliers.
                    FormatAmount = amount => AmountFormatter.FormatEditable(amount, UserCulture.Current),
                    AmountTooHighText = texts.AmountTooHigh,
                    DivisionByZeroText = texts.DivisionByZero,
                    InvalidExpressionText = texts.InvalidExpression,
                    // Phase 7b: dated conversions ("... on 2024-03-01", "Convert at a past date...").
                    InvalidDateText = texts.InvalidDate,
                    DateInFutureText = texts.DateInFuture,
                    NoRatesBeforeText = texts.NoRatesBefore,
                    NoRateForOnText = texts.NoRateForOn,
                }),
        });

        // Language: applied once by Program before Application.Start (StartupLanguage.ApplyBeforeStart).
        if (_launch.Demo) ApplyDemoTheme(_host, _launch.Theme);

        // Hidden windows (compact, notification area) keep the process alive: the exit is always explicit
        // (WindowCoordinator.ExitAsync flushes the preferences, then Application.Exit).
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;

        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
        var currentInstance = AppInstance.GetCurrent();
        var initialActivation = currentInstance.GetActivatedEventArgs();

        // Phase 11: launched by "start with Windows" → may start hidden in the notification area (StartupWindowPolicy).
        _windows = new WindowCoordinator(_host, _launch, StartupActivation.IsStartupTask(initialActivation));
        _windows.Start();

        HandleActivation(ActivationReader.Read(initialActivation), isInitial: true);

        // Second instance, xrate:// links and notification clicks redirected by Program: main window shown and
        // activated, then the requested pair opened (data read here, on the activation thread).
        currentInstance.Activated += (s, e) =>
        {
            // Phase 11: a startup task activation redirected to this running instance shows nothing.
            if (StartupActivation.IsStartupTask(e)) return;

            var request = ActivationReader.Read(e);

            _dispatcherQueue.TryEnqueue(() =>
            {
                HandleActivation(request, isInitial: false);
            });
        };

        // Notification click while xRate runs (NotificationInvoked, background thread): same path on the UI thread.
        // Registered by Program (never in demo).
        AppNotificationRegistration.SetHandler(request => _dispatcherQueue.TryEnqueue(() =>
        {
            HandleActivation(request, isInitial: false);
        }));
    }

    /// <summary>
    /// <c>xrate://pair?base=…&amp;quote=…</c> or notification click: main window + pair (PairNavigator);
    /// <c>xrate://open</c>, launch, second instance: main window only.
    /// </summary>
    private void HandleActivation(ActivationRequest request, bool isInitial)
    {
        if (_windows?.Shell is null) return;

        // At launch, Start already showed the start window (main, or compact for the demo screen):
        // nothing more unless a pair is requested (never a demo: LaunchOptionsParser ignores protocol arguments).
        if (isInitial && !request.HasPair) return;

        _windows.OpenPair(request);
    }

    /// <summary>
    /// Phase 9 demo profile (<c>--source</c>, <c>--amount</c>…), null outside the demo or without these options (fixed
    /// seed). The amount goes back to the source card as the board would write it (user culture, no grouping), so that
    /// "12.5" is never read with another meaning of '.'.
    /// </summary>
    private static DemoProfile? DemoProfileInUserCulture(LaunchOptions launch)
    {
        if (!launch.Demo || launch.Profile is not { } profile) return null;
        return profile.WithAmountText(AmountFormatter.FormatEditable(profile.Amount, UserCulture.Current));
    }

    /// <summary>Demo <c>--theme</c>: written to the in-memory demo preferences before the windows read them.</summary>
    private static void ApplyDemoTheme(AppHost host, AppTheme? theme)
    {
        if (theme is not { } forced) return;
        // In demo the preferences live in memory (no file written); the updater runs on the thread pool
        // (ConfigureAwait(false)), so waiting here before the windows exist cannot deadlock the UI thread.
        _ = host.PreferencesUpdater.UpdateAsync(p => p.Theme = forced);
        host.PreferencesUpdater.FlushAsync().GetAwaiter().GetResult();
    }
}
