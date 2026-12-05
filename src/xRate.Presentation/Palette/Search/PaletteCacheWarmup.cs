namespace xRate.Presentation.Palette.Search;

/// <summary>
/// One silent preload of the shared rates cache when it is still empty (right after the install, before the app or
/// the extension page ever synced): the root-search fallback stays "cache only" on each keystroke, this warm-up runs
/// once in the background, then <c>loaded</c> lets the caller show the conversion. At most one start per instance
/// (process lifetime), even if the preload fails. Never throws.
/// </summary>
public sealed class PaletteCacheWarmup
{
    private readonly Func<bool> _isCacheEmpty;
    private readonly Func<CancellationToken, Task> _warm;
    private readonly Action _loaded;
    private int _started;

    /// <param name="isCacheEmpty">True while the shared cache holds no rates (never synced).</param>
    /// <param name="warm">Preload of the cache (network allowed), e.g. <c>CurrencyService.RefreshIfStaleAsync</c>.</param>
    /// <param name="loaded">Called after a successful preload (on a thread-pool thread).</param>
    public PaletteCacheWarmup(Func<bool> isCacheEmpty, Func<CancellationToken, Task> warm, Action loaded)
    {
        ArgumentNullException.ThrowIfNull(isCacheEmpty);
        ArgumentNullException.ThrowIfNull(warm);
        ArgumentNullException.ThrowIfNull(loaded);
        _isCacheEmpty = isCacheEmpty;
        _warm = warm;
        _loaded = loaded;
    }

    /// <summary>The preload started by <see cref="TryStart"/>; null until then (tests await it).</summary>
    public Task? Running { get; private set; }

    /// <summary>True once a preload has been started (it never starts again).</summary>
    public bool HasStarted => Volatile.Read(ref _started) == 1;

    /// <summary>
    /// Starts the preload in the background if the cache is empty and no preload was ever started; true when this
    /// call started it. Cheap and safe on each keystroke (a non-empty cache starts nothing).
    /// </summary>
    public bool TryStart()
    {
        if (HasStarted || !IsCacheEmpty()) return false;
        if (Interlocked.Exchange(ref _started, 1) != 0) return false;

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
            _loaded();
        }
#pragma warning disable CA1031 // Background task: logged, never rethrown (the fallback stays hidden).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Rates cache warm-up failed: {ex.Message}");
        }
    }
}
