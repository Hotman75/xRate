using xRate.Core.Models;
using xRate.Core.Services;

namespace xRate.Presentation.Alerts;

/// <summary>
/// Alert checks while xRate is open: after each successful sync of the shared cache
/// (<see cref="IRatesService.SyncStateChanged"/>: not syncing, <see cref="SyncStatus.Ok"/>), at most once per
/// <see cref="IRatesService.LastSyncUtc"/>, through <see cref="AlertCheckPipeline"/> (checker reading the cache:
/// no network call). <see cref="Start"/> also checks the rates already in the cache. Runs never overlap.
/// </summary>
public sealed class AlertMonitor : IDisposable
{
    private readonly IRatesService _rates;
    private readonly AlertCheckPipeline _pipeline;
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _runGate = new(1, 1);
    private readonly object _gate = new();
    private DateTime? _lastCheckedSync;
    private Task _lastRun = Task.CompletedTask;
    private bool _started;
    private bool _disposed;

    public AlertMonitor(IRatesService rates, AlertCheckPipeline pipeline)
    {
        ArgumentNullException.ThrowIfNull(rates);
        ArgumentNullException.ThrowIfNull(pipeline);
        _rates = rates;
        _pipeline = pipeline;
    }

    /// <summary>
    /// Raised after a check that triggered alerts (any thread): alerts.json was rewritten (one-shot alerts turned
    /// off, re-armed sides) without <c>IAlertManager.Changed</c>, so a displayed list must be reloaded.
    /// </summary>
    public event EventHandler? AlertsTriggered;

    /// <summary>Last run started (tests: await it to observe its effects).</summary>
    internal Task LastRun
    {
        get { lock (_gate) return _lastRun; }
    }

    /// <summary>Starts following the syncs and checks the cached rates once. Idempotent.</summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_started || _disposed) return;
            _started = true;
        }
        _rates.SyncStateChanged += OnSyncStateChanged;
        TryRun();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
        }
        _rates.SyncStateChanged -= OnSyncStateChanged;
        _cts.Cancel();
    }

    private void OnSyncStateChanged(object? sender, EventArgs e) => TryRun();

    private void TryRun()
    {
        if (_rates.IsSyncing || _rates.LastSyncStatus != SyncStatus.Ok || _rates.LastSyncUtc is not { } syncUtc) return;

        lock (_gate)
        {
            if (_disposed || _lastCheckedSync == syncUtc) return;
            _lastCheckedSync = syncUtc;
            _lastRun = RunAsync(_cts.Token);
        }
    }

    private async Task RunAsync(CancellationToken ct)
    {
        try
        {
            await _runGate.WaitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            if (ct.IsCancellationRequested) return;
            var hits = await _pipeline.RunAsync(ct).ConfigureAwait(false);
            if (hits.Count > 0 && !ct.IsCancellationRequested) RaiseAlertsTriggered();
        }
        finally
        {
            _runGate.Release();
        }
    }

    private void RaiseAlertsTriggered()
    {
        try
        {
            AlertsTriggered?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AlertMonitor: AlertsTriggered handler failed: {ex.Message}");
        }
    }
}
