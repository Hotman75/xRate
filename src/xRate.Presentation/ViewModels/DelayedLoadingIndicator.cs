using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Loading ring shown only when a load lasts more than <see cref="Delay"/> (phase 11 T22): a series served from a cache
/// never flashes the ring. <see cref="Start"/> when the load begins, <see cref="Stop"/> when it ends; the visibility is
/// pushed to <c>apply</c> on the UI thread. A timer of an earlier load never shows the ring of a later one.
/// </summary>
internal sealed class DelayedLoadingIndicator : IDisposable
{
    /// <summary>Delay before the ring appears.</summary>
    public static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(150);

    private readonly Func<TimeProvider> _time;
    private readonly IUiDispatcher _dispatcher;
    private readonly Action<bool> _apply;
    private ITimer? _timer;
    private int _generation;
    private bool _disposed;

    /// <param name="time">Clock of the delay (read at each start: the owner may set it after construction).</param>
    /// <param name="dispatcher">UI thread (the timer fires on the thread pool).</param>
    /// <param name="apply">Receives the visibility of the ring, on the UI thread.</param>
    public DelayedLoadingIndicator(Func<TimeProvider> time, IUiDispatcher dispatcher, Action<bool> apply)
    {
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _apply = apply ?? throw new ArgumentNullException(nameof(apply));
    }

    /// <summary>A load began: the ring appears after <see cref="Delay"/> unless <see cref="Stop"/> comes first.</summary>
    public void Start()
    {
        if (_disposed) return;
        _timer?.Dispose();
        int generation = ++_generation;
        _timer = _time().CreateTimer(
            _ => _dispatcher.Post(() =>
            {
                if (!_disposed && generation == _generation) _apply(true);
            }),
            null,
            Delay,
            Timeout.InfiniteTimeSpan);
    }

    /// <summary>The load ended (or was abandoned): the ring disappears at once.</summary>
    public void Stop()
    {
        _generation++;
        _timer?.Dispose();
        _timer = null;
        if (!_disposed) _apply(false);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _generation++;
        _timer?.Dispose();
        _timer = null;
    }
}
