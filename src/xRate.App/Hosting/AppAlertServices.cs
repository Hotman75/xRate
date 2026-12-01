using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using xRate.App.Background;
using xRate.App.Notifications;
using xRate.App.Widgets;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Alerts;
using xRate.Presentation.Widgets;

namespace xRate.App.Hosting;

/// <summary>
/// Phase 6 services of the GUI process: notifications, background task registration, widget push, alert checks
/// after each sync (<see cref="AlertMonitor"/>) and widget push after a sync or a board change
/// (<see cref="WidgetSyncBridge"/>). Demo: null implementations, no monitor, no bridge (no notification, no task,
/// no widget interaction). Owned by <see cref="WindowCoordinator"/>.
/// </summary>
/// <remarks>
/// The background task (xRate.RateCheck) is NOT unregistered on exit: it exists precisely to check the alerts while
/// xRate is closed. <see cref="AlertScheduleSynchronizer"/> keeps it registered only while at least one alert is
/// enabled and removes it otherwise (startup, after every write, after every check), so nothing is left orphaned.
/// </remarks>
public sealed class AppAlertServices : IDisposable
{
    private readonly CancellationTokenSource _cts = new();
    private readonly WidgetUpdater? _widgetUpdater;
    private AlertMonitor? _monitor;
    private WidgetSyncBridge? _widgetBridge;
    private bool _disposed;

    private AppAlertServices(
        IAlertNotifier notifier,
        AlertScheduleSynchronizer schedule,
        WidgetUpdater? widgetUpdater,
        AlertMonitor? monitor,
        WidgetSyncBridge? widgetBridge)
    {
        Notifier = notifier;
        Schedule = schedule;
        _widgetUpdater = widgetUpdater;
        _monitor = monitor;
        _widgetBridge = widgetBridge;
        if (_monitor is not null) _monitor.AlertsTriggered += OnMonitorAlertsTriggered;
    }

    private void OnMonitorAlertsTriggered(object? sender, EventArgs e) => AlertsTriggered?.Invoke(this, EventArgs.Empty);

    /// <summary>Rate alert notifications (<see cref="NullAlertNotifier"/> in demo).</summary>
    public IAlertNotifier Notifier { get; }

    /// <summary>Background task registration kept in line with the alerts.</summary>
    public AlertScheduleSynchronizer Schedule { get; }

    /// <summary>
    /// A check while xRate is open triggered alerts and rewrote alerts.json (any thread; never in demo): reload the
    /// displayed list (see <see cref="AlertMonitor.AlertsTriggered"/>).
    /// </summary>
    public event EventHandler? AlertsTriggered;

    /// <summary>Builds the services (nothing started: call <see cref="Start"/>).</summary>
    public static AppAlertServices Create(AppHost host, bool isDemo)
    {
        ArgumentNullException.ThrowIfNull(host);
        var core = host.Core;

        if (isDemo)
        {
            return new AppAlertServices(
                NullAlertNotifier.Instance,
                new AlertScheduleSynchronizer(core.Alerts, NullBackgroundAlertTask.Instance),
                widgetUpdater: null,
                monitor: null,
                widgetBridge: null);
        }

        var notifier = new AlertNotifier();
        var schedule = new AlertScheduleSynchronizer(core.Alerts, new BackgroundAlertTaskRegistrar());
        var widgetUpdater = new WidgetUpdater(core.WidgetComposer);
        var pipeline = new AlertCheckPipeline(
            core.CacheAlertChecker, new AlertNotificationComposer(host.Texts), notifier, schedule);
        var monitor = new AlertMonitor(host.Rates, pipeline);
        var bridge = new WidgetSyncBridge(host.Rates, core.Preferences, widgetUpdater, core.Time);
        return new AppAlertServices(notifier, schedule, widgetUpdater, monitor, bridge);
    }

    /// <summary>
    /// Starts the alert checks and synchronizes the background task with the alerts, off the UI thread
    /// (RequestAccessAsync and the alerts file). Never throws.
    /// </summary>
    public void Start()
    {
        if (_disposed) return;

        var monitor = _monitor;
        var ct = _cts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                // First check of the cached rates (alerts file read) off the UI thread too.
                monitor?.Start();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"AppAlertServices: alert monitor not started: {ex.Message}");
            }

            try
            {
                await Schedule.SyncAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"AppAlertServices: background task not synchronized: {ex.Message}");
            }
        }, ct);
    }

    /// <summary>Stops the checks and the widget push (exit). The background task stays registered (see remarks).</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts.Cancel();
        if (_monitor is not null) _monitor.AlertsTriggered -= OnMonitorAlertsTriggered;
        _monitor?.Dispose();
        _monitor = null;
        _widgetBridge?.Dispose();
        _widgetBridge = null;
        _widgetUpdater?.Dispose();
    }
}
