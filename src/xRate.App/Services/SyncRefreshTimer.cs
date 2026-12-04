using System;
using Microsoft.UI.Dispatching;

namespace xRate.App.Services;

/// <summary>
/// 30 s timer that refreshes the relative text of the sync footer ("synced N min ago").
/// Runs only while started AND the window is visible: <see cref="SetVisible"/> pauses it when hidden
/// and ticks once as soon as the window is visible again (the text may have aged meanwhile).
/// Must be created and used on the UI thread.
/// </summary>
public sealed class SyncRefreshTimer : IDisposable
{
    /// <summary>Default interval between two refreshes.</summary>
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(30);

    private readonly DispatcherQueueTimer _timer;
    private readonly Action _tick;
    private bool _started;
    private bool _visible = true;
    private bool _disposed;

    /// <param name="queue">UI dispatcher queue.</param>
    /// <param name="tick">Called every interval (typically <c>SyncStatusViewModel.Update</c>).</param>
    /// <param name="interval">Interval; <see cref="DefaultInterval"/> when null.</param>
    public SyncRefreshTimer(DispatcherQueue queue, Action tick, TimeSpan? interval = null)
    {
        ArgumentNullException.ThrowIfNull(queue);
        _tick = tick ?? throw new ArgumentNullException(nameof(tick));
        _timer = queue.CreateTimer();
        _timer.Interval = interval ?? DefaultInterval;
        _timer.IsRepeating = true;
        _timer.Tick += OnTick;
    }

    /// <summary>True while the timer is actually ticking.</summary>
    public bool IsRunning => _timer.IsRunning;

    /// <summary>Starts the timer (it only ticks while the window is visible).</summary>
    public void Start()
    {
        if (_disposed) return;
        _started = true;
        Apply(refreshNow: false);
    }

    /// <summary>Stops the timer.</summary>
    public void Stop()
    {
        _started = false;
        if (!_disposed) _timer.Stop();
    }

    /// <summary>Tells the timer whether the window is visible; becoming visible refreshes immediately.</summary>
    public void SetVisible(bool visible)
    {
        if (_disposed || _visible == visible) return;
        _visible = visible;
        Apply(refreshNow: visible);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _timer.Tick -= OnTick;
    }

    private void Apply(bool refreshNow)
    {
        if (_started && _visible)
        {
            if (!_timer.IsRunning)
            {
                if (refreshNow) _tick();
                _timer.Start();
            }
        }
        else
        {
            _timer.Stop();
        }
    }

    private void OnTick(DispatcherQueueTimer sender, object args)
    {
        if (!_disposed && _started && _visible) _tick();
    }
}
