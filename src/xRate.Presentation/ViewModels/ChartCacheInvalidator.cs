using xRate.Core.Services;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Clears the session cache of the chart series (phase 11 T22) when the rates are refreshed: each completed sync with
/// a new <see cref="IRatesService.LastSyncUtc"/> calls <see cref="ChartViewModel.InvalidateSeriesCache"/> on the UI thread.
/// </summary>
internal sealed class ChartCacheInvalidator : IDisposable
{
    private readonly IRatesService _rates;
    private readonly IUiDispatcher _dispatcher;
    private readonly ChartViewModel _chart;
    private readonly object _gate = new();
    private DateTime? _lastSync;
    private bool _disposed;

    public ChartCacheInvalidator(IRatesService rates, IUiDispatcher dispatcher, ChartViewModel chart)
    {
        _rates = rates ?? throw new ArgumentNullException(nameof(rates));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _chart = chart ?? throw new ArgumentNullException(nameof(chart));
        _lastSync = rates.LastSyncUtc;
        _rates.SyncStateChanged += OnSyncStateChanged;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
        }
        _rates.SyncStateChanged -= OnSyncStateChanged;
    }

    private void OnSyncStateChanged(object? sender, EventArgs e)
    {
        if (_rates.IsSyncing) return;
        DateTime? sync = _rates.LastSyncUtc;
        lock (_gate)
        {
            if (_disposed || sync == _lastSync) return;
            _lastSync = sync;
        }

        if (_dispatcher.HasThreadAccess) Invalidate();
        else _dispatcher.Post(Invalidate);
    }

    private void Invalidate()
    {
        lock (_gate)
        {
            if (_disposed) return;
        }
        _chart.InvalidateSeriesCache();
    }
}
