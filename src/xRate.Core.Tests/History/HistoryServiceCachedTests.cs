using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.History;

public class HistoryServiceCachedTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");
    private static readonly CurrencyCode Gbp = CurrencyCode.Parse("GBP");
    private static readonly CurrencyCode Jpy = CurrencyCode.Parse("JPY");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Harness : IDisposable
    {
        public TempDirectory Temp { get; } = new();
        public ManualTimeProvider Clock { get; } = new(Start);
        public FakeMultiSeriesProvider Provider { get; } = new();
        public HistoryService Service { get; }

        public Harness()
        {
            Service = new HistoryService(Provider, new HistoryStore(Temp.File("history")), Clock);
            foreach (var (quote, points) in TimeseriesFixtures.Load("frankfurter-timeseries-daily.json"))
                Provider.SetData(quote, SeriesGrouping.Day, points);
        }

        public void Dispose() => Temp.Dispose();
    }

    [Fact]
    public void EmptyCache_NoDownload_NothingReturned()
    {
        using var h = new Harness();

        var result = h.Service.ReadCachedSparklines(Eur, [Usd, Gbp]);

        Assert.Empty(result);
        Assert.Empty(h.Provider.Calls);
    }

    [Fact]
    public async Task CachedQuotes_SameSeriesAsTheSparklines_WithoutAnyRequest()
    {
        using var h = new Harness();
        var online = await h.Service.GetSparklinesAsync(Eur, [Usd, Gbp], Ct);
        int calls = h.Provider.Calls.Count;

        var cached = h.Service.ReadCachedSparklines(Eur, [Usd, Gbp, Jpy, Eur]);

        Assert.Equal(calls, h.Provider.Calls.Count);
        Assert.Equal(["GBP", "USD"], cached.Keys.Order());
        Assert.Equal(online["USD"].Points, cached["USD"].Points);
        Assert.False(cached["USD"].IsStale);
        Assert.Equal(Usd, cached["USD"].Quote);
    }

    [Fact]
    public async Task OldCache_IsReturned_MarkedStale_StillNoRequest()
    {
        using var h = new Harness();
        await h.Service.GetSparklinesAsync(Eur, [Usd], Ct);
        int calls = h.Provider.Calls.Count;
        h.Clock.Advance(TimeSpan.FromDays(2));

        var cached = h.Service.ReadCachedSparklines(Eur, [Usd]);

        Assert.Equal(calls, h.Provider.Calls.Count);
        Assert.True(cached["USD"].IsStale);
    }

    [Fact]
    public void EmptyBase_Empty()
    {
        using var h = new Harness();

        Assert.Empty(h.Service.ReadCachedSparklines(default, [Usd]));
    }
}
