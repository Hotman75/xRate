using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using WinRT.Interop;
using System;
using System.Runtime.InteropServices;
using xRate.App.Hosting;
using xRate.Core.Helpers;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;
using xRate.Presentation.Text;

namespace xRate.App;

public partial class App : Application
{
    // Écritures de préférences en attente à la fermeture : on n'attend pas plus longtemps que ça.
    private static readonly TimeSpan ShutdownFlushTimeout = TimeSpan.FromSeconds(3);

    private Window? _window;
    private AppHost? _host;

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    private const int SW_RESTORE = 9;

    public App()
    {
        this.InitializeComponent();
    }

    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        PathHelper.Initialize();
        // English until the resw-backed texts arrive (phase 8): same instance for the host and the board errors.
        var texts = EnglishAppTexts.Instance;
        _host = AppHost.Create(new AppHostOptions
        {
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

        _window = new MainWindow();
        // Abonné après MainWindow : son WindowPlacementTracker a déjà mis le placement final en file.
        _window.Closed += Window_Closed;

        var currentInstance = AppInstance.GetCurrent();

        HandleActivation(currentInstance.GetActivatedEventArgs().Kind);

        currentInstance.Activated += (s, e) =>
        {
            var kind = e.Kind;

            _window.DispatcherQueue.TryEnqueue(() =>
            {
                HandleActivation(kind);
            });
        };

        _window.Activate();
    }

    private void Window_Closed(object sender, WindowEventArgs args)
    {
        if (_host is null) return;

        (_host.Board as IDisposable)?.Dispose();

        // La boucle de messages s'arrête avec la dernière fenêtre : attente synchrone, bornée.
        // Sans risque d'interblocage : l'updater et l'écriture n'utilisent jamais le thread UI (ConfigureAwait(false)).
        try
        {
            if (!_host.PreferencesUpdater.FlushAsync().Wait(ShutdownFlushTimeout))
            {
                System.Diagnostics.Debug.WriteLine(
                    $"Preferences flush did not complete within {ShutdownFlushTimeout.TotalSeconds:0} s: pending changes may be lost.");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Preferences flush failed: {ex.Message}");
        }
    }

    private void HandleActivation(ExtendedActivationKind kind)
    {
        if (_window == null) return;

        IntPtr hwnd = WindowNative.GetWindowHandle(_window);
        ShowWindow(hwnd, SW_RESTORE);
        SetForegroundWindow(hwnd);

        _window.Activate();

        if (kind == ExtendedActivationKind.Protocol)
        {
        }
    }
}
