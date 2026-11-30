using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.History;

public class HistoryStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");

    private static HistoryFile SampleFile(DateTimeOffset lastAccess) => new()
    {
        LastAccessUtc = lastAccess,
        Daily = new HistorySection
        {
            CoveredFrom = new DateOnly(2026, 11, 23),
            CoveredTo = new DateOnly(2026, 11, 30),
            FetchedAtUtc = Now,
            Points =
            [
                new HistoryPointDto { Date = new DateOnly(2026, 11, 28), Rate = 1.09 },
                new HistoryPointDto { Date = new DateOnly(2026, 11, 29), Rate = 1.1 }
            ]
        }
    };

    [Fact]
    public async Task Update_CreatesDirectoryOnDemand_AndRoundTrips()
    {
        using var temp = new TempDirectory();
        string dir = temp.File("history");
        var store = new HistoryStore(dir);
        Assert.False(Directory.Exists(dir));

        await store.UpdateAsync(Eur, Usd, _ => SampleFile(Now));

        Assert.True(File.Exists(Path.Combine(dir, "EUR-USD.json")));
        var loaded = store.Load(Eur, Usd);
        Assert.NotNull(loaded);
        Assert.Equal("EUR", loaded.Base);
        Assert.Equal("USD", loaded.Quote);
        Assert.Equal(Now, loaded.LastAccessUtc);
        Assert.Equal(new DateOnly(2026, 11, 23), loaded.Daily!.CoveredFrom);
        Assert.Equal([1.09, 1.1], loaded.Daily.Points.Select(p => p.Rate));
        Assert.Null(loaded.Monthly);
    }

    [Fact]
    public void Load_MissingFile_ReturnsNull()
    {
        using var temp = new TempDirectory();
        Assert.Null(new HistoryStore(temp.File("history")).Load(Eur, Usd));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[1,2,3]")]
    [InlineData("{\"schema\":99,\"base\":\"EUR\",\"quote\":\"USD\"}")]
    [InlineData("{\"schema\":1,\"base\":\"EUR\",\"quote\":\"GBP\"}")]
    public async Task Load_UnusableFile_ReturnsNull_AndNextWriteReplacesIt(string content)
    {
        using var temp = new TempDirectory();
        var store = new HistoryStore(temp.Path);
        await File.WriteAllTextAsync(store.GetPath(Eur, Usd), content, TestContext.Current.CancellationToken);

        Assert.Null(store.Load(Eur, Usd));

        await store.UpdateAsync(Eur, Usd, current =>
        {
            Assert.Null(current);
            return SampleFile(Now);
        });
        Assert.NotNull(store.Load(Eur, Usd));
    }

    [Fact]
    public async Task Load_DropsInvalidPoints_SortsAndDeduplicates()
    {
        using var temp = new TempDirectory();
        var store = new HistoryStore(temp.Path);
        const string json = """
            {"schema":1,"base":"EUR","quote":"USD","lastAccessUtc":"2026-11-30T12:00:00+00:00",
             "daily":{"from":"2026-11-20","to":"2026-11-30","fetchedAtUtc":"2026-11-30T12:00:00+00:00",
               "points":[{"d":"2026-11-25","r":1.2},{"d":"2026-11-21","r":-1},{"d":"2026-11-22","r":0},
                         {"d":"2026-11-24","r":1.1},{"d":"2026-11-25","r":1.3}]},
             "monthly":{"from":"2026-11-30","to":"2026-11-01","fetchedAtUtc":"2026-11-30T12:00:00+00:00","points":[]}}
            """;
        await File.WriteAllTextAsync(store.GetPath(Eur, Usd), json, TestContext.Current.CancellationToken);

        var loaded = store.Load(Eur, Usd);

        Assert.NotNull(loaded);
        Assert.Equal([new DateOnly(2026, 11, 24), new DateOnly(2026, 11, 25)], loaded.Daily!.Points.Select(p => p.Date));
        Assert.Equal(1.3, loaded.Daily.Points[1].Rate);
        Assert.Null(loaded.Monthly); // from > to: inconsistent section dropped
    }

    [Fact]
    public async Task Update_ReturningNull_DoesNotWrite()
    {
        using var temp = new TempDirectory();
        var store = new HistoryStore(temp.File("history"));

        var result = await store.UpdateAsync(Eur, Usd, _ => null);

        Assert.Null(result);
        Assert.False(Directory.Exists(store.Directory));
    }

    [Fact]
    public async Task Purge_DeletesFilesNotReadFor90Days_KeepsOthers()
    {
        using var temp = new TempDirectory();
        var store = new HistoryStore(temp.Path);
        var gbp = CurrencyCode.Parse("GBP");
        var jpy = CurrencyCode.Parse("JPY");

        await store.UpdateAsync(Eur, Usd, _ => SampleFile(Now.AddDays(-89)));   // kept
        await store.UpdateAsync(Eur, gbp, _ => SampleFile(Now.AddDays(-91)));   // purged

        string corrupted = store.GetPath(Eur, jpy);                              // purged (old write time)
        await File.WriteAllTextAsync(corrupted, "{ broken", TestContext.Current.CancellationToken);
        File.SetLastWriteTimeUtc(corrupted, Now.AddDays(-120).UtcDateTime);

        string foreign = temp.File("notes.json");                                // not a pair file: untouched
        await File.WriteAllTextAsync(foreign, "{}", TestContext.Current.CancellationToken);
        File.SetLastWriteTimeUtc(foreign, Now.AddDays(-365).UtcDateTime);

        int deleted = store.Purge(Now, TimeSpan.FromDays(90));

        Assert.Equal(2, deleted);
        Assert.True(File.Exists(store.GetPath(Eur, Usd)));
        Assert.False(File.Exists(store.GetPath(Eur, gbp)));
        Assert.False(File.Exists(corrupted));
        Assert.True(File.Exists(foreign));
    }

    [Fact]
    public async Task Update_WaitsForCrossProcessLock()
    {
        using var temp = new TempDirectory();
        string lockName = $@"Local\xRate.Tests.History.{Guid.NewGuid():N}";
        var store = new HistoryStore(temp.Path, lockName);

        // Another process (simulated) holds the history lock.
        var other = await xRate.Core.Alerts.NamedMutexLock.AcquireAsync(lockName, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var update = store.UpdateAsync(Eur, Usd, _ => SampleFile(Now));
        await Task.Delay(200, TestContext.Current.CancellationToken);
        Assert.False(update.IsCompleted);
        Assert.Null(store.Load(Eur, Usd));

        other.Dispose();
        Assert.NotNull(await update.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.NotNull(store.Load(Eur, Usd));
    }

    [Fact]
    public async Task Update_LockTimeout_StillWrites()
    {
        using var temp = new TempDirectory();
        string lockName = $@"Local\xRate.Tests.History.{Guid.NewGuid():N}";
        var store = new HistoryStore(temp.Path, lockName, TimeSpan.FromMilliseconds(100));

        using var other = await xRate.Core.Alerts.NamedMutexLock.AcquireAsync(lockName, TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await store.UpdateAsync(Eur, Usd, _ => SampleFile(Now));

        Assert.NotNull(store.Load(Eur, Usd));
    }

    [Fact]
    public void Purge_MissingDirectory_ReturnsZero()
    {
        using var temp = new TempDirectory();
        Assert.Equal(0, new HistoryStore(temp.File("history")).Purge(Now, TimeSpan.FromDays(90)));
    }

    [Theory]
    [InlineData("EUR-USD.json", true)]
    [InlineData("usd-usdt.json", true)]
    [InlineData("EUR-USD-GBP.json", false)]
    [InlineData("EURUSD.json", false)]
    [InlineData("E1R-USD.json", false)]
    [InlineData("EUR-USD.txt", false)]
    public void IsPairFileName_RecognizesPairFiles(string name, bool expected) =>
        Assert.Equal(expected, HistoryStore.IsPairFileName(name));
}
