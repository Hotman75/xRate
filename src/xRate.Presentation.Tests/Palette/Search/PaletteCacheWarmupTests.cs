using xRate.Core.Tests.TestUtilities;
using xRate.Presentation.Palette.Search;

namespace xRate.Presentation.Tests.Palette.Search;

/// <summary>
/// <see cref="PaletteCacheWarmup"/>: silent preload of an empty cache, never on a filled cache, never twice after a
/// success, retried no sooner than the retry delay after a failure, never throwing (the root-search fallback stays
/// cache only).
/// </summary>
public class PaletteCacheWarmupTests
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(60);

    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private volatile bool _empty = true;
    private int _warmCount;
    private int _loadedCount;

    // A successful preload fills the cache.
    private Func<Task> _warm;

    public PaletteCacheWarmupTests()
    {
        _warm = () =>
        {
            _empty = false;
            return Task.CompletedTask;
        };
    }

    private PaletteCacheWarmup Create() => new(
        () => _empty,
        _ =>
        {
            Interlocked.Increment(ref _warmCount);
            return _warm();
        },
        () => Interlocked.Increment(ref _loadedCount),
        _clock,
        RetryDelay);

    [Fact]
    public async Task EmptyCache_StartsOnce_ThenCallsLoaded()
    {
        var warmup = Create();

        Assert.True(warmup.TryStart());
        Assert.False(warmup.TryStart());
        await warmup.Running!;
        Assert.False(warmup.TryStart());

        Assert.Equal(1, _warmCount);
        Assert.Equal(1, _loadedCount);
        Assert.True(warmup.HasStarted);
    }

    [Fact]
    public void FilledCache_StartsNothing()
    {
        _empty = false;
        var warmup = Create();

        Assert.False(warmup.TryStart());

        Assert.Null(warmup.Running);
        Assert.False(warmup.HasStarted);
        Assert.Equal(0, _warmCount);
    }

    [Fact]
    public async Task CacheEmptiedLater_StillStartsOnce()
    {
        _empty = false;
        var warmup = Create();
        Assert.False(warmup.TryStart());

        _empty = true;
        Assert.True(warmup.TryStart());
        await warmup.Running!;

        Assert.Equal(1, _warmCount);
    }

    [Fact]
    public async Task FailedPreload_NeverThrows_NorRetriesBeforeTheDelay_NorCallsLoaded()
    {
        _warm = () => Task.FromException(new HttpRequestException("offline"));
        var warmup = Create();

        Assert.True(warmup.TryStart());
        await warmup.Running!;
        Assert.False(warmup.TryStart());
        _clock.Advance(RetryDelay - TimeSpan.FromSeconds(1));
        Assert.False(warmup.TryStart());

        Assert.Equal(1, _warmCount);
        Assert.Equal(0, _loadedCount);
    }

    [Fact]
    public async Task FailedPreload_RetriesAfterTheDelay_ThenStopsOnSuccess()
    {
        int failures = 1;
        _warm = () =>
        {
            if (Interlocked.Decrement(ref failures) >= 0) return Task.FromException(new HttpRequestException("offline"));
            _empty = false;
            return Task.CompletedTask;
        };
        var warmup = Create();

        Assert.True(warmup.TryStart());
        await warmup.Running!;
        _clock.Advance(RetryDelay);
        Assert.True(warmup.TryStart());
        await warmup.Running!;
        _clock.Advance(RetryDelay);
        _empty = true;
        Assert.False(warmup.TryStart());

        Assert.Equal(2, _warmCount);
        Assert.Equal(1, _loadedCount);
    }

    [Fact]
    public async Task PreloadLeavingTheCacheEmpty_CountsAsFailed_AndIsRetriedAfterTheDelay()
    {
        _warm = () => Task.CompletedTask; // offline: RefreshIfStaleAsync returns a status, the cache stays empty
        var warmup = Create();

        Assert.True(warmup.TryStart());
        await warmup.Running!;
        Assert.False(warmup.TryStart());
        Assert.Equal(0, _loadedCount);

        _clock.Advance(RetryDelay);
        Assert.True(warmup.TryStart());
        await warmup.Running!;

        Assert.Equal(2, _warmCount);
        Assert.Equal(0, _loadedCount);
    }

    [Fact]
    public async Task FailedPreload_CacheFilledMeanwhile_DoesNotRetry()
    {
        _warm = () => Task.FromException(new HttpRequestException("offline"));
        var warmup = Create();
        Assert.True(warmup.TryStart());
        await warmup.Running!;

        _empty = false; // filled by the app or the extension page
        _clock.Advance(RetryDelay);

        Assert.False(warmup.TryStart());
        Assert.Equal(1, _warmCount);
    }

    [Fact]
    public async Task ThrowingLoaded_IsSwallowed_AndDoesNotRetry()
    {
        var warmup = new PaletteCacheWarmup(
            () => _empty, _ => { _empty = false; return Task.CompletedTask; }, () => throw new InvalidOperationException("ui"),
            _clock, RetryDelay);

        Assert.True(warmup.TryStart());
        await warmup.Running!;
        _empty = true;
        _clock.Advance(RetryDelay);

        Assert.False(warmup.TryStart());
    }

    [Fact]
    public async Task SynchronousThrow_IsSwallowed()
    {
        _warm = () => throw new InvalidOperationException("boom");
        var warmup = Create();

        Assert.True(warmup.TryStart());
        await warmup.Running!;

        Assert.Equal(0, _loadedCount);
    }

    [Fact]
    public void FailingCacheCheck_StartsNothing_AndAllowsALaterStart()
    {
        bool fail = true;
        var warmup = new PaletteCacheWarmup(
            () => fail ? throw new IOException("locked") : true, _ => Task.CompletedTask, () => { }, _clock, RetryDelay);

        Assert.False(warmup.TryStart());
        fail = false;
        Assert.True(warmup.TryStart());
    }

    [Fact]
    public void ConcurrentStarts_OnlyOneWins()
    {
        var gate = new TaskCompletionSource();
        _warm = () => gate.Task;
        var warmup = Create();

        int wins = 0;
        Parallel.For(0, 32, _ =>
        {
            if (warmup.TryStart()) Interlocked.Increment(ref wins);
        });
        gate.SetResult();

        Assert.Equal(1, wins);
    }

    [Fact]
    public void NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new PaletteCacheWarmup(null!, _ => Task.CompletedTask, () => { }));
        Assert.Throws<ArgumentNullException>(() => new PaletteCacheWarmup(() => true, null!, () => { }));
        Assert.Throws<ArgumentNullException>(() => new PaletteCacheWarmup(() => true, _ => Task.CompletedTask, null!));
    }
}
