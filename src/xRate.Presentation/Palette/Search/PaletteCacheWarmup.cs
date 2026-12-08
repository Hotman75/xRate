namespace xRate.Presentation.Palette.Search;

/// <summary>
/// Silent preload of the shared rates cache when it is still empty (right after the install, before the app or
/// the extension page ever synced): the root-search fallback stays "cache only" on each keystroke, this warm-up runs
/// in the background, then <c>loaded</c> lets the caller show the conversion. One preload at a time; after a
/// successful one (the cache is no longer empty) it never starts again; after a failed one (exception, or cache still
/// empty, e.g. offline) a new attempt is allowed once <see cref="DefaultRetryDelay"/> (or the given delay) has passed.
/// Never throws.
/// </summary>
public sealed class PaletteCacheWarmup
{
    /// <summary>Minimal delay between a failed preload and the next attempt.</summary>
    public static readonly TimeSpan DefaultRetryDelay = TimeSpan.FromSeconds(60);

    private const int Idle = 0;
    private const int InProgress = 1;
    private const int Succeeded = 2;
    private const int Failed = 3;

    private readonly Func<bool> _isCacheEmpty;
    private readonly Func<CancellationToken, Task> _warm;
    private readonly Action _loaded;
    private readonly TimeProvider _time;
    private readonly TimeSpan _retryDelay;
    private int _state;
    private int _everStarted;
    private long _retryAtUtcTicks;

    /// <param name="isCacheEmpty">True while the shared cache holds no rates (never synced).</param>
    /// <param name="warm">Preload of the cache (network allowed), e.g. <c>CurrencyService.RefreshIfStaleAsync</c>.</param>
    /// <param name="loaded">Called after a successful preload (on a thread-pool thread).</param>
    /// <param name="timeProvider">Clock of the retry delay (tests); <see cref="TimeProvider.System"/> by default.</param>
    /// <param name="retryDelay">Minimal delay before retrying after a failure; <see cref="DefaultRetryDelay"/> by default.</param>
    public PaletteCacheWarmup(
        Func<bool> isCacheEmpty,
        Func<CancellationToken, Task> warm,
        Action loaded,
        TimeProvider? timeProvider = null,
        TimeSpan? retryDelay = null)
    {
        ArgumentNullException.ThrowIfNull(isCacheEmpty);
        ArgumentNullException.ThrowIfNull(warm);
        ArgumentNullException.ThrowIfNull(loaded);
        _isCacheEmpty = isCacheEmpty;
        _warm = warm;
        _loaded = loaded;
        _time = timeProvider ?? TimeProvider.System;
        _retryDelay = retryDelay is { } d && d > TimeSpan.Zero ? d : DefaultRetryDelay;
    }

    /// <summary>The last preload started by <see cref="TryStart"/>; null until then (tests await it).</summary>
    public Task? Running { get; private set; }

    /// <summary>True once a preload has been started (successful or not).</summary>
    public bool HasStarted => Volatile.Read(ref _everStarted) == 1;

    /// <summary>
    /// Starts the preload in the background if the cache is empty, no preload is running or has succeeded, and the
    /// retry delay after a failure has passed; true when this call started it. Cheap and safe on each keystroke
    /// (a non-empty cache starts nothing).
    /// </summary>
    public bool TryStart()
    {
        int state = Volatile.Read(ref _state);
        if (state is InProgress or Succeeded) return false;
        if (state == Failed && _time.GetUtcNow().UtcTicks < Volatile.Read(ref _retryAtUtcTicks)) return false;
        if (!IsCacheEmpty()) return false;
        if (Interlocked.CompareExchange(ref _state, InProgress, state) != state) return false;

        Volatile.Write(ref _everStarted, 1);
        Running = Task.Run(RunAsync);
        return true;
    }

    private bool IsCacheEmpty()
    {
        try
        {
            return _isCacheEmpty();
        }
#pragma warning disable CA1031 // An unreadable cache state starts nothing (checked again on the next query).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Rates cache state unavailable: {ex.Message}");
            return false;
        }
    }

    private async Task RunAsync()
    {
        try
        {
            await _warm(CancellationToken.None).ConfigureAwait(false);
            // A preload that returns without filling the cache (offline, HTTP error reported as a status) failed too.
            if (IsCacheEmpty())
            {
                MarkFailed("cache still empty");
                return;
            }
            Volatile.Write(ref _state, Succeeded);
            _loaded();
        }
#pragma warning disable CA1031 // Background task: logged, never rethrown (the fallback stays hidden).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            if (Volatile.Read(ref _state) == InProgress) MarkFailed(ex.Message);
            else System.Diagnostics.Debug.WriteLine($"Rates cache warm-up callback failed: {ex.Message}");
        }
    }

    private void MarkFailed(string reason)
    {
        System.Diagnostics.Debug.WriteLine($"Rates cache warm-up failed ({reason}), next attempt in {_retryDelay.TotalSeconds:0} s.");
        Volatile.Write(ref _retryAtUtcTicks, (_time.GetUtcNow() + _retryDelay).UtcTicks);
        Volatile.Write(ref _state, Failed);
    }
}
