using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.History;

/// <summary>Phase 11 : plusieurs paires sur une plage libre (Comparer + Personnalisé / zoom).</summary>
public class HistoryRangeServiceManyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");
    private static readonly CurrencyCode Gbp = CurrencyCode.Parse("GBP");
    private static readonly CurrencyCode Jpy = CurrencyCode.Parse("JPY");
    private static readonly CurrencyCode Chf = CurrencyCode.Parse("CHF");
    private static readonly DateOnly From = new(2024, 1, 1);
    private static readonly DateOnly To = From.AddDays(30);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static HistoryRangeService Service(FakeSeriesProvider provider) => new(provider, new ManualTimeProvider(Now));

    private static T WithDaily<T>(T provider, int count = 31, params string[] quotes) where T : FakeSeriesProvider
    {
        foreach (var quote in quotes.Length == 0 ? ["USD", "GBP", "JPY"] : quotes)
            provider.SetData(quote, SeriesGrouping.Day, Enumerable.Range(0, count).Select(i => new RatePoint(From.AddDays(i), 1 + i % 17 * 0.01)));
        return provider;
    }

    [Fact]
    public async Task Many_OneGroupedRequest_PairsCachedForLaterSingleCalls()
    {
        var provider = WithDaily(new FakeMultiSeriesProvider());
        var service = Service(provider);

        var many = await service.GetManyAsync(Eur, [Usd, Jpy, Gbp, Usd, Eur], From, To, HistoryDetail.Chart, Ct);
        var single = await service.GetRangeAsync(Eur, Usd, From, To, HistoryDetail.Full, Ct);

        var call = Assert.Single(provider.Calls);
        Assert.Equal(["GBP", "JPY", "USD"], call.Quotes);
        Assert.Equal(SeriesGrouping.Day, call.Grouping);
        Assert.Equal(["GBP", "JPY", "USD"], many.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(31, many["usd"].Points.Count);
        Assert.Equal(many["USD"].Points, single!.Points);
    }

    [Fact]
    public async Task Many_CachedPairsExcludedFromGroupedRequest()
    {
        var provider = WithDaily(new FakeMultiSeriesProvider());
        var service = Service(provider);
        await service.GetRangeAsync(Eur, Usd, From, To, HistoryDetail.Chart, Ct);

        var many = await service.GetManyAsync(Eur, [Usd, Gbp, Jpy], From, To, HistoryDetail.Chart, Ct);

        Assert.Equal(2, provider.Calls.Count);
        Assert.Equal(["GBP", "JPY"], provider.Calls[1].Quotes);
        Assert.Equal(3, many.Count);
    }

    [Fact]
    public async Task Many_PairAbsentFromGroupedAnswer_NoDataConfirmedBySinglePairRequest()
    {
        var provider = WithDaily(new FakeMultiSeriesProvider(), quotes: ["USD", "GBP"]);

        var many = await Service(provider).GetManyAsync(Eur, [Usd, Gbp, Chf], From, To, HistoryDetail.Chart, Ct);

        Assert.Equal(2, provider.Calls.Count); // groupée + CHF seule
        Assert.Equal(["CHF"], provider.Calls[1].Quotes);
        Assert.Equal(["GBP", "USD"], many.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Many_PairAbsentFromGroupedAnswer_ServedBySinglePairRequest()
    {
        var provider = WithDaily(new FakeMultiSeriesProvider());
        provider.OmitFromGrouped.Add("JPY");

        var many = await Service(provider).GetManyAsync(Eur, [Usd, Gbp, Jpy], From, To, HistoryDetail.Chart, Ct);

        Assert.Equal(2, provider.Calls.Count);
        Assert.Equal(["JPY"], provider.Calls[1].Quotes);
        Assert.Equal(["GBP", "JPY", "USD"], many.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(31, many["JPY"].Points.Count);
    }

    [Fact]
    public async Task Many_GroupedNull_FallsBackToOneRequestPerPair()
    {
        var provider = WithDaily(new GroupedNullProvider());

        var many = await Service(provider).GetManyAsync(Eur, [Usd, Gbp, Jpy], From, To, HistoryDetail.Chart, Ct);

        Assert.Equal(4, provider.Calls.Count);
        Assert.Equal(3, many.Count);
    }

    [Fact]
    public async Task Many_WithoutGroupedSupport_OneRequestPerPair()
    {
        var provider = WithDaily(new FakeSeriesProvider());

        var many = await Service(provider).GetManyAsync(Eur, [Usd, Gbp], From, To, HistoryDetail.Chart, Ct);

        Assert.Equal(2, provider.Calls.Count);
        Assert.Equal(2, many.Count);
    }

    [Fact]
    public async Task Many_ChartDetailDownsampled_FullComplete()
    {
        var to = From.AddDays(300);
        var provider = WithDaily(new FakeMultiSeriesProvider(), count: 301);
        var service = Service(provider);

        var chart = await service.GetManyAsync(Eur, [Usd, Gbp], From, to, HistoryDetail.Chart, Ct);
        var full = await service.GetManyAsync(Eur, [Usd, Gbp], From, to, HistoryDetail.Full, Ct);

        Assert.InRange(chart["USD"].Points.Count, 2, HistoryRangeService.MaxChartPoints);
        Assert.Equal(301, full["USD"].Points.Count);
        Assert.Single(provider.Calls);
    }

    [Fact]
    public async Task Many_InvalidRange_EmptyWithoutRequest()
    {
        var provider = WithDaily(new FakeMultiSeriesProvider());
        var service = Service(provider);

        Assert.Empty(await service.GetManyAsync(Eur, [Usd, Gbp], To, From, HistoryDetail.Chart, Ct));
        Assert.Empty(await service.GetManyAsync(Eur, [Usd, Gbp], new DateOnly(1990, 1, 1), To, HistoryDetail.Chart, Ct));
        Assert.Empty(await service.GetManyAsync(Eur, [Eur], From, To, HistoryDetail.Chart, Ct));
        Assert.Empty(provider.Calls);
    }

    [Fact]
    public async Task Many_CancelledToken_Throws()
    {
        var service = Service(new FakeMultiSeriesProvider());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.GetManyAsync(Eur, [Usd, Gbp], From, To, HistoryDetail.Chart, new CancellationToken(canceled: true)));
    }
}
