using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Parsing;
using xRate.Core.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.History;

/// <summary>Phase 11 : plusieurs séries d'une même base (mode Comparer), requête groupée et repli par paire.</summary>
public sealed class HistoryServiceManyTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");
    private static readonly CurrencyCode Gbp = CurrencyCode.Parse("GBP");
    private static readonly CurrencyCode Jpy = CurrencyCode.Parse("JPY");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly TempDirectory _temp = new();
    private readonly ManualTimeProvider _clock = new(Start);

    public void Dispose() => _temp.Dispose();

    private HistoryService Service(FakeSeriesProvider provider) =>
        new(provider, new HistoryStore(_temp.File("history")), _clock);

    private static void LoadDaily(FakeSeriesProvider provider)
    {
        foreach (var (quote, points) in TimeseriesFixtures.Load("frankfurter-timeseries-daily.json"))
            provider.SetData(quote, SeriesGrouping.Day, points);
    }

    [Fact]
    public async Task SeriesMany_OneGroupedRequest_SortedQuotes()
    {
        var provider = new FakeMultiSeriesProvider();
        LoadDaily(provider);

        var many = await Service(provider).GetSeriesManyAsync(Eur, [Usd, Jpy, Gbp], HistoryRange.Month, Ct);

        var call = Assert.Single(provider.Calls);
        Assert.Equal(["GBP", "JPY", "USD"], call.Quotes);
        Assert.Equal((HistoryRange.Month.From(Today), Today, SeriesGrouping.Day), (call.From, call.To, call.Grouping));
        Assert.Equal(3, many.Count);
    }

    [Fact]
    public async Task SeriesMany_FreshPairsAreNotRequestedAgain()
    {
        var provider = new FakeMultiSeriesProvider();
        LoadDaily(provider);
        var service = Service(provider);
        await service.GetSeriesAsync(Eur, Usd, HistoryRange.Month, Ct);

        var many = await service.GetSeriesManyAsync(Eur, [Usd, Gbp, Jpy], HistoryRange.Month, Ct);

        Assert.Equal(2, provider.Calls.Count);
        Assert.Equal(["GBP", "JPY"], provider.Calls[1].Quotes);
        Assert.Equal(3, many.Count);
    }

    [Fact]
    public async Task SeriesMany_GroupedNull_FallsBackToOneRequestPerPair()
    {
        var provider = new GroupedNullProvider();
        LoadDaily(provider);

        var many = await Service(provider).GetSeriesManyAsync(Eur, [Usd, Gbp, Jpy], HistoryRange.Week, Ct);

        Assert.Equal(4, provider.Calls.Count); // 1 groupée + 3 par paire
        Assert.Equal(3, provider.Calls[0].Quotes.Count);
        Assert.All(provider.Calls.Skip(1), c => Assert.Single(c.Quotes));
        Assert.Equal(["GBP", "JPY", "USD"], many.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task SeriesMany_QuoteAbsentFromGroupedAnswer_ServedBySinglePairRequest()
    {
        var provider = new FakeMultiSeriesProvider();
        LoadDaily(provider);
        provider.OmitFromGrouped.Add("JPY");
        var service = Service(provider);

        var many = await service.GetSeriesManyAsync(Eur, [Usd, Gbp, Jpy], HistoryRange.Month, Ct);
        provider.ClearCalls();
        var again = await service.GetSeriesManyAsync(Eur, [Usd, Gbp, Jpy], HistoryRange.Month, Ct);

        Assert.Equal(["GBP", "JPY", "USD"], many.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(many["JPY"].Points, again["JPY"].Points);
        Assert.Empty(provider.Calls); // JPY cached with its points, not as "no data"
    }

    [Fact]
    public async Task SeriesMany_QuoteAbsentFromGroupedAnswer_FailedPairRequest_NotRecordedAsNoData()
    {
        var provider = new FakeMultiSeriesProvider();
        LoadDaily(provider);
        var service = Service(provider);
        await service.GetSeriesAsync(Eur, Jpy, HistoryRange.Month, Ct); // JPY cached
        _clock.Advance(TimeSpan.FromHours(2));                           // refresh due: a new download is planned
        provider.OmitFromGrouped.Add("JPY");
        provider.PairsOffline = true;

        var many = await service.GetSeriesManyAsync(Eur, [Usd, Gbp, Jpy], HistoryRange.Month, Ct);

        Assert.True(many["JPY"].IsStale); // the pair request failed: cached points kept, flagged stale
        Assert.NotEmpty(many["JPY"].Points);
        Assert.False(many["USD"].IsStale);
    }

    [Fact]
    public async Task SeriesMany_GroupedThrows_FallsBackAndNeverThrows()
    {
        var provider = new FakeMultiSeriesProvider { Throws = true };
        LoadDaily(provider);

        var many = await Service(provider).GetSeriesManyAsync(Eur, [Usd, Gbp], HistoryRange.Week, Ct);

        Assert.Empty(many);
        Assert.Equal(3, provider.Calls.Count); // groupée puis une par paire, toutes en échec
    }

    [Fact]
    public async Task SeriesMany_Max_OneMonthlyGroupedRequestBackToMinDate()
    {
        var provider = new FakeMultiSeriesProvider();
        provider.SetData("USD", SeriesGrouping.Month, HistoryServiceLongRangesTests.Monthly(new DateOnly(1999, 1, 1)));
        provider.SetData("GBP", SeriesGrouping.Month, HistoryServiceLongRangesTests.Monthly(new DateOnly(2005, 1, 1)));

        var many = await Service(provider).GetSeriesManyAsync(Eur, [Usd, Gbp], HistoryRange.Max, Ct);

        var call = Assert.Single(provider.Calls);
        Assert.Equal((QueryDateParser.MinDate, Today, SeriesGrouping.Month), (call.From, call.To, call.Grouping));
        Assert.Equal(new DateOnly(1999, 1, 1), many["USD"].Points[0].Date);
        Assert.Equal(new DateOnly(2005, 1, 1), many["GBP"].Points[0].Date); // série tardive : depuis sa propre date
    }

    [Fact]
    public async Task SeriesMany_InvalidRange_ReturnsEmptyWithoutRequest()
    {
        var provider = new FakeMultiSeriesProvider();

        Assert.Empty(await Service(provider).GetSeriesManyAsync(Eur, [Usd, Gbp], (HistoryRange)99, Ct));
        Assert.Empty(provider.Calls);
    }
}
