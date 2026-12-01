using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using System;
using xRate.App.Hosting;
using xRate.Core.Helpers;
using xRate.Core.Hosting;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;
using xRate.Presentation.Launch;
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
        // English until the resw-backed texts arrive (phase 8): same instance for the host and the board errors.
        var texts = EnglishAppTexts.Instance;
        _host = AppHost.Create(new AppHostOptions
        {
            Core = new CoreServicesOptions
            {
                DemoMode = _launch.Demo,
                DemoShowsWelcome = _launch.Demo && _launch.Screen == DemoScreen.Welcome,
            },
            Texts = texts,
            BoardFactory = (core, ui, updater) => new BoardController(
                core.Rates,
                core.Preferences,
                updater,
                core.History,
                core.Catalog,
                ui,
                new BoardControllerOptions
                {
                    // Texte remis dans la carte source puis réévalué : sans séparateur de milliers.
                    FormatAmount = amount => AmountFormatter.FormatEditable(amount, UserCulture.Current),
                    AmountTooHighText = texts.AmountTooHigh,
                    DivisionByZeroText = texts.DivisionByZero,
                    InvalidExpressionText = texts.InvalidExpression,
                }),
        });

        // Language: applied once by Program before Application.Start (StartupLanguage.ApplyBeforeStart).
        if (_launch.Demo) ApplyDemoTheme(_host, _launch.Theme);

        // Hidden windows (compact, notification area) keep the process alive: the exit is always explicit
        // (WindowCoordinator.ExitAsync flushes the preferences, then Application.Exit).
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;

        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
        _windows = new WindowCoordinator(_host, _launch);
        _windows.Start();

        var currentInstance = AppInstance.GetCurrent();

        HandleActivation(currentInstance.GetActivatedEventArgs().Kind, isInitial: true);

        // Second instance and xrate:// links (redirected by Program): main window shown and activated.
        currentInstance.Activated += (s, e) =>
        {
            var kind = e.Kind;

            _dispatcherQueue.TryEnqueue(() =>
            {
                HandleActivation(kind, isInitial: false);
            });
        };
    }

    private void HandleActivation(ExtendedActivationKind kind, bool isInitial)
    {
        if (_windows?.Shell is not { } shell) return;

        // At launch, Start already showed the start window (main, or compact for the demo screen).
        if (!isInitial) shell.ActivateMain();

        if (kind == ExtendedActivationKind.Protocol)
        {
            // xrate:// : no specific handling yet (never a demo: LaunchOptionsParser ignores protocol arguments).
        }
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
