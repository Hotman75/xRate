using xRate.Presentation.Palette.Search;

namespace xRate.Presentation.Tests.Palette.Search;

/// <summary>
/// <see cref="PaletteCacheWarmup"/>: one silent preload of an empty cache per instance, never on a filled cache,
/// never throwing (the root-search fallback stays cache only).
/// </summary>
public class PaletteCacheWarmupTests
{
    private bool _empty = true;
    private int _warmCount;
    private int _loadedCount;
    private Func<Task> _warm = () => Task.CompletedTask;

    private PaletteCacheWarmup Create() => new(
        () => _empty,
        _ =>
        {
            Interlocked.Increment(ref _warmCount);
            return _warm();
        },
        () => Interlocked.Increment(ref _loadedCount));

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
    public async Task FailedPreload_NeverThrows_NorRetries_NorCallsLoaded()
    {
        _warm = () => Task.FromException(new HttpRequestException("offline"));
        var warmup = Create();

        Assert.True(warmup.TryStart());
        await warmup.Running!;
        Assert.False(warmup.TryStart());

        Assert.Equal(1, _warmCount);
        Assert.Equal(0, _loadedCount);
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
            () => fail ? throw new IOException("locked") : true, _ => Task.CompletedTask, () => { });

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
