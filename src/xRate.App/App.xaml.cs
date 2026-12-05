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
        // Resw-backed texts (English per missing key) in the language of this launch; culture already set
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
                // Favorite rows show currency names in the language of the texts.
                TextsLanguage.LocalizeCatalog(core.Catalog, texts),
                ui,
                core.HistoricalRates,
                new BoardControllerOptions
                {
                    // Text put back into the source card then re-evaluated: without thousands separators.
                    FormatAmount = amount => AmountFormatter.FormatEditable(amount, UserCulture.Current),
                    AmountTooHighText = texts.AmountTooHigh,
                    DivisionByZeroText = texts.DivisionByZero,
                    InvalidExpressionText = texts.InvalidExpression,
                    // Dated conversions ("... on 2024-03-01", "Convert at a past date...").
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

        // Launched by "start with Windows" → may start hidden in the notification area (StartupWindowPolicy).
        _windows = new WindowCoordinator(_host, _launch, StartupActivation.IsStartupTask(initialActivation));
        // Jump List task "Compact window" launching xRate: compact start window (never in demo).
        var initialRequest = ActivationReader.Read(initialActivation);
        _windows.Start(ActivationRouter.StartCommandOf(initialRequest, _launch.Demo));

        HandleActivation(initialRequest, isInitial: true);

        // Jump List tasks in the language of this launch (background, idempotent; never in demo).
        if (!_launch.Demo) JumpListUpdater.UpdateInBackground(texts);

        // Second instance, xrate:// links and notification clicks redirected by Program: main window shown and
        // activated, then the requested pair opened (data read here, on the activation thread).
        currentInstance.Activated += (s, e) =>
        {
            // A startup task activation redirected to this running instance shows nothing.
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
    /// Jump List tasks (<c>xrate://compact|quick|clipboard</c>): compact window, "Quick convert" popup, clipboard
    /// conversion; at launch, the popup and the conversion wait for the main screen to be loaded.
    /// </summary>
    private void HandleActivation(ActivationRequest request, bool isInitial)
    {
        if (_windows?.Shell is null) return;

        // At launch, Start already showed the start window (main, or compact for the demo screen or the "Compact
        // window" task): nothing more unless a pair or a command is requested (never in demo: LaunchOptionsParser
        // ignores protocol arguments and ActivationRouter ignores commands).
        switch (ActivationRouter.Route(request, isInitial, _launch.Demo))
        {
            case ActivationRoute.None:
                return;
            case ActivationRoute.OpenPair:
                _windows.OpenPair(request);
                return;
            case var command:
                _windows.RunCommand(command, afterMainLoaded: isInitial);
                return;
        }
    }

    /// <summary>
    /// Demo profile (<c>--source</c>, <c>--amount</c>…), null outside the demo or without these options (fixed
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
