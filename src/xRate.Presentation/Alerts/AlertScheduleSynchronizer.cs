using xRate.Core.Alerts;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Alerts;

/// <summary>
/// Keeps the hourly background check (xRate.RateCheck) in line with the alerts: registered while at least one
/// alert is enabled, unregistered otherwise. Called at startup, after each UI write and after each check.
/// </summary>
public sealed class AlertScheduleSynchronizer
{
    private readonly IAlertStore _store;
    private readonly IBackgroundAlertTask _task;
    private readonly object _gate = new();
    private BackgroundAccess? _lastAccess;

    public AlertScheduleSynchronizer(IAlertStore store, IBackgroundAlertTask task)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(task);
        _store = store;
        _task = task;
    }

    /// <summary>Raised after a <see cref="SyncAsync"/> that changed <see cref="LastAccess"/>. May be raised on any thread.</summary>
    public event EventHandler? AccessChanged;

    /// <summary>Outcome of the last registration; null before the first sync or when nothing had to be registered.</summary>
    public BackgroundAccess? LastAccess
    {
        get { lock (_gate) return _lastAccess; }
    }

    /// <summary>
    /// Registers the task when at least one alert is enabled (returns the access granted), unregisters it otherwise
    /// (returns null). An unreadable alerts file leaves the task as it is and returns null.
    /// Only <see cref="OperationCanceledException"/> can be thrown.
    /// </summary>
    public async Task<BackgroundAccess?> SyncAsync(CancellationToken ct)
    {
        IReadOnlyList<RateAlert> alerts;
        try
        {
            alerts = await _store.LoadAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"AlertScheduleSynchronizer: alerts unreadable: {ex.Message}");
            return null;
        }

        BackgroundAccess? access;
        if (alerts.Any(a => a.IsEnabled))
        {
            try
            {
                access = await _task.RegisterAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                System.Diagnostics.Debug.WriteLine($"AlertScheduleSynchronizer: registration failed: {ex.Message}");
                access = BackgroundAccess.Unavailable;
            }
        }
        else
        {
            try
            {
                _task.Unregister();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"AlertScheduleSynchronizer: unregistration failed: {ex.Message}");
            }
            access = null;
        }

        bool changed;
        lock (_gate)
        {
            changed = _lastAccess != access;
            _lastAccess = access;
        }
        if (changed) AccessChanged?.Invoke(this, EventArgs.Empty);
        return access;
    }
}
