using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.History;

public class HistoryServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");
    private static readonly CurrencyCode Gbp = CurrencyCode.Parse("GBP");
    private static readonly CurrencyCode Jpy = CurrencyCode.Parse("JPY");
    private static readonly CurrencyCode Chf = CurrencyCode.Parse("CHF");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private sealed class Harness : IDisposable
    {
        public TempDirectory Temp { get; } = new();
        public ManualTimeProvider Clock { get; } = new(Start);
        public HistoryStore Store { get; }
        public FakeSeriesProvider Provider { get; }
        public HistoryService Service { get; }

        public Harness(FakeSeriesProvider? provider = null)
        {
            Store = new HistoryStore(Temp.File("history"));
            Provider = provider ?? new FakeMultiSeriesProvider();
            Service = new HistoryService(Provider, Store, Clock);
        }

        public void LoadDailyFixture(string fileName)
        {
            foreach (var (quote, points) in TimeseriesFixtures.Load(fileName))
                Provider.SetData(quote, SeriesGrouping.Day, points);
        }

        public void Dispose() => Temp.Dispose();
    }

    // ---- Series: cache first, incremental ----

    [Fact]
    public async Task FirstCall_DownloadsRange_ThenServesCache()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");

        var first = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);
        var second = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);

        var call = Assert.Single(h.Provider.Calls);
        Assert.Equal(("EUR", D(11, 23), Today, SeriesGrouping.Day), (call.Base, call.From, call.To, call.Grouping));
        Assert.Equal(["USD"], call.Quotes);
        Assert.NotNull(first);
        Assert.False(first.IsStale);
        Assert.Equal(D(11, 23), first.Points[0].Date);
        Assert.Equal(D(11, 29), first.Points[^1].Date); // the series stops the day before
        Assert.Equal(7, first.Points.Count);
        Assert.Equal(first.Points, second!.Points);
        Assert.True(File.Exists(h.Store.GetPath(Eur, Usd)));
    }

    [Fact]
    public async Task SameDayAfterRefreshInterval_RefreshesTodayOnly()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);

        h.Clock.Advance(TimeSpan.FromMinutes(30));
        await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);
        Assert.Single(h.Provider.Calls);

        h.Clock.Advance(TimeSpan.FromHours(1));
        await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);

        Assert.Equal(2, h.Provider.Calls.Count);
        Assert.Equal((Today, Today), (h.Provider.Calls[1].From, h.Provider.Calls[1].To));
    }

    [Fact]
    public async Task NextDay_DownloadsOnlyMissingDays()
    {
        using var h = new Harness();
        h.Provider.SetData("USD", SeriesGrouping.Day, TimeseriesFixtures.Daily(D(10, 1), D(11, 29)));
        await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Month, Ct);

        h.Provider.SetData("USD", SeriesGrouping.Day, TimeseriesFixtures.Daily(D(10, 1), D(11, 30)));
        h.Clock.Advance(TimeSpan.FromDays(1));
        var series = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Month, Ct);

        Assert.Equal(2, h.Provider.Calls.Count);
        Assert.Equal((D(11, 30), D(12, 1)), (h.Provider.Calls[1].From, h.Provider.Calls[1].To));
        Assert.Equal(D(11, 30), series!.Points[^1].Date);
        Assert.Equal(D(11, 1), series.Points[0].Date);
    }

    [Fact]
    public async Task Gaps_AreNotDownloadedAgain_LatePointsAreCaughtUp()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily-gaps.json");
        var xau = CurrencyCode.Parse("XAU");
        var btc = CurrencyCode.Parse("BTC");

        var gold = await h.Service.GetSeriesAsync(Eur, xau, HistoryRange.Week, Ct);
        var bitcoin = await h.Service.GetSeriesAsync(Eur, btc, HistoryRange.Week, Ct);
        Assert.DoesNotContain(gold!.Points, p => p.Date == D(11, 28)); // hole kept, not invented
        Assert.Equal(D(11, 28), bitcoin!.Points[^1].Date);              // BTC published a day late

        // Next day: BTC's 29/11 is now available.
        var btcPoints = TimeseriesFixtures.Load("frankfurter-timeseries-daily-gaps.json")["BTC"];
        btcPoints.Add(new RatePoint(D(11, 29), 0.0000185));
        h.Provider.SetData("BTC", SeriesGrouping.Day, btcPoints);
        h.Provider.ClearCalls();
        h.Clock.Advance(TimeSpan.FromDays(1));

        await h.Service.GetSeriesAsync(Eur, xau, HistoryRange.Week, Ct);
        bitcoin = await h.Service.GetSeriesAsync(Eur, btc, HistoryRange.Week, Ct);

        Assert.Equal(D(11, 30), h.Provider.Calls[0].From); // XAU: last point 29/11, the 28/11 hole is not refetched
        Assert.Equal(D(11, 29), h.Provider.Calls[1].From); // BTC: from the day after its last point
        Assert.Equal(D(11, 29), bitcoin!.Points[^1].Date);
    }

    [Fact]
    public async Task LongerRange_DownloadsOnlyTheHead()
    {
        using var h = new Harness();
        h.Provider.SetData("USD", SeriesGrouping.Day, TimeseriesFixtures.Daily(D(10, 1), D(11, 29)));
        await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);

        var month = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Month, Ct);

        Assert.Equal((D(10, 30), D(11, 22)), (h.Provider.Calls[1].From, h.Provider.Calls[1].To));
        Assert.Equal(D(10, 30), month!.Points[0].Date);
        Assert.Equal(31, month.Points.Count);
    }

    [Fact]
    public async Task EmptyResponse_ReturnsNull_AndIsCached()
    {
        using var h = new Harness();

        Assert.Null(await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct));
        Assert.Null(await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct));
        Assert.Single(h.Provider.Calls);
    }

    [Fact]
    public async Task InvalidArguments_ReturnNull_WithoutRequest()
    {
        using var h = new Harness();

        Assert.Null(await h.Service.GetSeriesAsync(Eur, Eur, HistoryRange.Week, Ct));
        Assert.Null(await h.Service.GetSeriesAsync(default, Usd, HistoryRange.Week, Ct));
        Assert.Null(await h.Service.GetSeriesAsync(Eur, Usd, (HistoryRange)42, Ct));
        Assert.Empty(h.Provider.Calls);
    }

    // ---- Offline / failures ----

    [Fact]
    public async Task Offline_WithCache_ReturnsStaleCache()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        var fresh = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);

        h.Provider.Offline = true;
        h.Clock.Advance(TimeSpan.FromDays(1));
        var stale = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);

        Assert.NotNull(stale);
        Assert.True(stale.IsStale);
        Assert.Equal(D(11, 29), stale.Points[^1].Date);
        Assert.Equal(fresh!.Points[^1], stale.Points[^1]);
    }

    [Fact]
    public async Task Offline_WithoutCache_ReturnsNull()
    {
        using var h = new Harness();
        h.Provider.Offline = true;

        Assert.Null(await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Year, Ct));
    }

    [Fact]
    public async Task ProviderThrows_NeverThrows_ServesCache()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);

        h.Provider.Throws = true;
        h.Clock.Advance(TimeSpan.FromDays(1));

        var series = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);
        var sparklines = await h.Service.GetSparklinesAsync(Eur, [Gbp], Ct);

        Assert.True(series!.IsStale);
        Assert.Empty(sparklines); // no GBP cache
    }

    [Fact]
    public async Task CorruptedCacheFile_IsIgnoredAndReplaced()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        Directory.CreateDirectory(h.Store.Directory);
        await File.WriteAllTextAsync(h.Store.GetPath(Eur, Usd), "{ corrupted", Ct);

        var series = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);

        Assert.Equal(7, series!.Points.Count);
        Assert.NotNull(h.Store.Load(Eur, Usd));
    }

    // ---- 1Y / 5Y ----

    [Fact]
    public async Task Year_DailyRequest_DownsampledForDisplay()
    {
        using var h = new Harness();
        h.Provider.SetData("USD", SeriesGrouping.Day, TimeseriesFixtures.Daily(new DateOnly(2025, 10, 1), D(11, 29)));

        var series = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Year, Ct);

        var call = Assert.Single(h.Provider.Calls);
        Assert.Equal((new DateOnly(2025, 11, 30), Today, SeriesGrouping.Day), (call.From, call.To, call.Grouping));
        Assert.NotNull(series);
        Assert.InRange(series.Points.Count, 2, 200);
        Assert.Equal(new DateOnly(2025, 11, 30), series.Points[0].Date);
        Assert.Equal(D(11, 29), series.Points[^1].Date);
        Assert.Equal(365, h.Store.Load(Eur, Usd)!.Daily!.Points.Count); // full resolution kept in cache
    }

    [Fact]
    public async Task FiveYears_MonthlyRequest_ThenRefreshesCurrentBucketOnly()
    {
        using var h = new Harness();
        h.Provider.SetData("USD", SeriesGrouping.Month, TimeseriesFixtures.Load("frankfurter-timeseries-month-5y.json")["USD"]);

        var series = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.FiveYears, Ct);

        var call = Assert.Single(h.Provider.Calls);
        Assert.Equal((new DateOnly(2021, 11, 30), Today, SeriesGrouping.Month), (call.From, call.To, call.Grouping));
        Assert.NotNull(series);
        Assert.Equal(61, series.Points.Count);
        Assert.Equal(new DateOnly(2021, 11, 1), series.Points[0].Date); // bucket of the start date kept
        Assert.Equal(D(11, 1), series.Points[^1].Date);
        Assert.Null(h.Store.Load(Eur, Usd)!.Daily);                     // monthly data stored apart

        h.Clock.Advance(TimeSpan.FromDays(1));
        series = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.FiveYears, Ct);

        Assert.Equal((D(11, 1), D(12, 1), SeriesGrouping.Month), (h.Provider.Calls[1].From, h.Provider.Calls[1].To, h.Provider.Calls[1].Grouping));
        Assert.Equal(new DateOnly(2021, 12, 1), series!.Points[0].Date);
    }

    // ---- Sparklines ----

    [Fact]
    public async Task Sparklines_OneGroupedRequest_SortedQuotes_StableRange()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");

        var result = await h.Service.GetSparklinesAsync(Eur, [Usd, Jpy, Gbp, Eur, Usd], Ct);

        var call = Assert.Single(h.Provider.Calls);
        Assert.Equal(["GBP", "JPY", "USD"], call.Quotes);
        Assert.Equal((D(11, 22), Today, SeriesGrouping.Day), (call.From, call.To, call.Grouping));
        Assert.Equal(["GBP", "JPY", "USD"], result.Keys.Order());
        Assert.All(result.Values, s =>
        {
            Assert.False(s.IsStale);
            Assert.Equal(D(11, 23), s.Points[0].Date);
            Assert.Equal(7, s.Points.Count);
        });
        Assert.Equal(Jpy, result["JPY"].Quote);
    }

    [Fact]
    public async Task Sparklines_SecondCall_ServedFromCache_AndSharedWithChart()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        await h.Service.GetSparklinesAsync(Eur, [Usd, Gbp], Ct);

        var again = await h.Service.GetSparklinesAsync(Eur, [Gbp, Usd], Ct);
        var week = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);

        Assert.Single(h.Provider.Calls);
        Assert.Equal(2, again.Count);
        Assert.Equal(7, week!.Points.Count);
    }

    [Fact]
    public async Task Sparklines_NewFavorite_RefetchesWholeGroup()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        await h.Service.GetSparklinesAsync(Eur, [Usd, Gbp], Ct);

        await h.Service.GetSparklinesAsync(Eur, [Usd, Gbp, Jpy], Ct);

        Assert.Equal(2, h.Provider.Calls.Count);
        Assert.Equal(["GBP", "JPY", "USD"], h.Provider.Calls[1].Quotes);
    }

    [Fact]
    public async Task Sparklines_WithoutGroupedSupport_FallsBackToOneRequestPerQuote()
    {
        using var h = new Harness(new FakeSeriesProvider());
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");

        var result = await h.Service.GetSparklinesAsync(Eur, [Usd, Gbp, Jpy], Ct);

        Assert.Equal(3, h.Provider.Calls.Count);
        Assert.All(h.Provider.Calls, c => Assert.Equal((D(11, 22), Today), (c.From, c.To)));
        Assert.Equal(3, result.Count);
    }

    [Fact]
    public async Task Sparklines_Offline_ServesStaleCache_QuotesWithoutDataAbsent()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        var fresh = await h.Service.GetSparklinesAsync(Eur, [Usd, Gbp, Chf], Ct);
        Assert.False(fresh.ContainsKey("CHF")); // no data for CHF

        h.Provider.Offline = true;
        h.Clock.Advance(TimeSpan.FromDays(1));
        var stale = await h.Service.GetSparklinesAsync(Eur, [Usd, Gbp, Chf], Ct);

        Assert.Equal(["GBP", "USD"], stale.Keys.Order());
        Assert.All(stale.Values, s => Assert.True(s.IsStale));
    }

    [Fact]
    public async Task Sparklines_EmptyOrBaseOnly_NoRequest()
    {
        using var h = new Harness();

        Assert.Empty(await h.Service.GetSparklinesAsync(Eur, [], Ct));
        Assert.Empty(await h.Service.GetSparklinesAsync(Eur, [Eur], Ct));
        Assert.Empty(h.Provider.Calls);
    }

    // ---- Concurrency / cancellation ----

    [Fact]
    public async Task ConcurrentIdenticalSeriesRequests_ShareOneDownload()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        var gate = new TaskCompletionSource();
        h.Provider.Gate = gate.Task;

        var a = h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);
        var b = h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);
        var other = h.Service.GetSeriesAsync(Eur, Gbp, HistoryRange.Week, Ct);
        gate.SetResult();
        var results = await Task.WhenAll(a, b, other);

        Assert.Equal(2, h.Provider.Calls.Count);
        Assert.Same(results[0], results[1]);
        Assert.NotNull(results[2]);
    }

    [Fact]
    public async Task ConcurrentIdenticalSparklineRequests_ShareOneDownload()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        var gate = new TaskCompletionSource();
        h.Provider.Gate = gate.Task;

        var a = h.Service.GetSparklinesAsync(Eur, [Usd, Gbp], Ct);
        var b = h.Service.GetSparklinesAsync(Eur, [Gbp, Usd], Ct);
        gate.SetResult();
        var results = await Task.WhenAll(a, b);

        Assert.Single(h.Provider.Calls);
        Assert.Equal(2, results[0].Count);
        Assert.Same(results[0], results[1]);
    }

    [Fact]
    public async Task ConcurrentSeriesAndSparklines_SamePair_BothSaved()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        h.Provider.SetData("USD", SeriesGrouping.Month, TimeseriesFixtures.Load("frankfurter-timeseries-month-5y.json")["USD"]);

        await Task.WhenAll(
            h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.FiveYears, Ct),
            h.Service.GetSparklinesAsync(Eur, [Usd], Ct));

        var file = h.Store.Load(Eur, Usd);
        Assert.NotNull(file!.Daily);
        Assert.NotNull(file.Monthly);
    }

    [Fact]
    public async Task CallerCancellation_ReturnsNull_DownloadStillFillsCache()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        var gate = new TaskCompletionSource();
        h.Provider.Gate = gate.Task;
        using var cts = new CancellationTokenSource();

        var pending = h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, cts.Token);
        var pendingSparklines = h.Service.GetSparklinesAsync(Eur, [Gbp], cts.Token);
        await cts.CancelAsync();

        Assert.Null(await pending);
        Assert.Empty(await pendingSparklines);

        gate.SetResult();
        h.Provider.Gate = null;
        await WaitUntilAsync(() => h.Store.Load(Eur, Usd) is not null && h.Store.Load(Eur, Gbp) is not null);
        var cached = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);
        Assert.NotNull(cached);
        Assert.Equal(2, h.Provider.Calls.Count);
    }

    // ---- Purge ----

    [Fact]
    public async Task FirstUse_PurgesFilesNotReadFor90Days()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        await h.Store.UpdateAsync(Eur, Jpy, _ => new HistoryFile { LastAccessUtc = Start.AddDays(-100) });
        await h.Store.UpdateAsync(Eur, Chf, _ => new HistoryFile { LastAccessUtc = Start.AddDays(-10) });

        await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);

        Assert.False(File.Exists(h.Store.GetPath(Eur, Jpy)));
        Assert.True(File.Exists(h.Store.GetPath(Eur, Chf)));
        Assert.True(File.Exists(h.Store.GetPath(Eur, Usd)));
    }

    [Fact]
    public async Task ReadingFromCache_RefreshesAccessStamp_AtMostDaily()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Month, Ct);
        h.Provider.Offline = true;

        h.Clock.Advance(TimeSpan.FromDays(2));
        await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Month, Ct);

        Assert.Equal(Start, h.Store.Load(Eur, Usd)!.LastAccessUtc); // failed refresh: stamp untouched

        h.Provider.Offline = false;
        await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Month, Ct);
        h.Clock.Advance(TimeSpan.FromMinutes(5));
        await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Month, Ct); // from cache

        Assert.Equal(Start.AddDays(2), h.Store.Load(Eur, Usd)!.LastAccessUtc);
    }

    // ---- Phase 11: several series on the same range (Compare mode) ----

    [Fact]
    public async Task SeriesMany_ReturnsOneSeriesPerQuote_SameAsSingleCalls()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");

        var many = await h.Service.GetSeriesManyAsync(Eur, [Usd, Gbp, Jpy], HistoryRange.Week, Ct);

        Assert.Equal(["GBP", "JPY", "USD"], many.Keys.Order());
        Assert.Equal(Gbp, many["gbp"].Quote); // keys are case-insensitive
        var single = await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);
        Assert.Equal(single!.Points, many["USD"].Points);
    }

    [Fact]
    public async Task SeriesMany_SkipsBaseDuplicatesAndMissingSeries()
    {
        using var h = new Harness();
        h.LoadDailyFixture("frankfurter-timeseries-daily.json");
        h.Provider.Offline = true;
        await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct); // nothing cached while offline

        h.Provider.Offline = false;
        await h.Service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct); // USD cached
        h.Provider.Offline = true;
        h.Provider.ClearCalls();

        var many = await h.Service.GetSeriesManyAsync(Eur, [Usd, Eur, Usd, Chf], HistoryRange.Week, Ct);

        Assert.Equal(["USD"], many.Keys);
        Assert.DoesNotContain(h.Provider.Calls, c => c.Quotes.Contains("EUR"));
    }

    [Fact]
    public async Task SeriesMany_EmptyQuotes_ReturnsEmpty()
    {
        using var h = new Harness();

        Assert.Empty(await h.Service.GetSeriesManyAsync(Eur, [], HistoryRange.Month, Ct));
        Assert.Empty(h.Provider.Calls);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (int i = 0; i < 200 && !condition(); i++) await Task.Delay(10, Ct);
        Assert.True(condition());
    }
}
