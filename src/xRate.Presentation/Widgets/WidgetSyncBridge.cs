using xRate.Core.Models;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Widgets;

/// <summary>
/// Pushes the Windows widgets from the app: after a successful sync of the shared cache (new
/// <see cref="IRatesService.LastSyncUtc"/>) or a change of the source currency or of the favorites
/// (<see cref="IPreferencesService.Changed"/>). Changes are grouped: one <see cref="IWidgetRefresher.RefreshAllAsync"/>
/// <see cref="GroupingDelay"/> after the first change of a burst. Starts following at construction.
/// </summary>
public sealed class WidgetSyncBridge : IDisposable
{
    /// <summary>Delay between the first change and the push (changes meanwhile are grouped).</summary>
    public static readonly TimeSpan GroupingDelay = TimeSpan.FromSeconds(2);

    private readonly IRatesService _rates;
    private readonly IPreferencesService _preferences;
    private readonly IWidgetRefresher _widgets;
    private readonly TimeProvider _time;
    private readonly CancellationTokenSource _cts = new();
    private readonly object _gate = new();
    private DateTime? _lastSync;
    private string _lastBoard;
    private ITimer? _timer;
    private bool _disposed;

    public WidgetSyncBridge(IRatesService rates, IPreferencesService preferences, IWidgetRefresher widgets, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(rates);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(widgets);
        ArgumentNullException.ThrowIfNull(time);
        _rates = rates;
        _preferences = preferences;
        _widgets = widgets;
        _time = time;

        _lastSync = rates.LastSyncUtc;
        _lastBoard = BoardKey(preferences.Current);
        _rates.SyncStateChanged += OnSyncStateChanged;
        _preferences.Changed += OnPreferencesChanged;
    }

    /// <summary>True while a push is scheduled (tests).</summary>
    internal bool IsPending
    {
        get { lock (_gate) return _timer is not null; }
    }

    public void Dispose()
    {
        ITimer? timer;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            timer = _timer;
            _timer = null;
        }
        _rates.SyncStateChanged -= OnSyncStateChanged;
        _preferences.Changed -= OnPreferencesChanged;
        timer?.Dispose();
        _cts.Cancel();
    }

    private void OnSyncStateChanged(object? sender, EventArgs e)
    {
        if (_rates.IsSyncing || _rates.LastSyncStatus != SyncStatus.Ok || _rates.LastSyncUtc is not { } syncUtc) return;

        lock (_gate)
        {
            if (_lastSync == syncUtc) return;
            _lastSync = syncUtc;
        }
        Schedule();
    }

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        string key = BoardKey(_preferences.Current);
        lock (_gate)
        {
            if (key == _lastBoard) return;
            _lastBoard = key;
        }
        Schedule();
    }

    private void Schedule()
    {
        lock (_gate)
        {
            if (_disposed || _timer is not null) return;
            _timer = _time.CreateTimer(_ => OnTimer(), null, GroupingDelay, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnTimer()
    {
        ITimer? timer;
        lock (_gate)
        {
            timer = _timer;
            _timer = null;
            if (_disposed) return;
        }
        timer?.Dispose();
        _ = PushAsync(_cts.Token);
    }

    private async Task PushAsync(CancellationToken ct)
    {
        try
        {
            await _widgets.RefreshAllAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"WidgetSyncBridge: widgets not pushed: {ex.Message}");
        }
    }

    /// <summary>What the widgets show from the preferences: source and favorites, in order.</summary>
    private static string BoardKey(AppPreferences? p)
    {
        if (p is null) return string.Empty;
        return (p.SourceCurrency ?? string.Empty).ToUpperInvariant() + "|"
            + string.Join(",", (p.Favorites ?? []).Select(f => (f ?? string.Empty).ToUpperInvariant()));
    }
}
