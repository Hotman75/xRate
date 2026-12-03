using System.Net;
using xRate.Core.Currencies;
using xRate.Core.Rates;
using xRate.Core.Tests.TestUtilities;
using static xRate.Core.Tests.Rates.RateTestHelpers;

namespace xRate.Core.Tests.Rates;

/// <summary>Le repli relaie les séries groupées de Frankfurter ; un échec groupé ne bascule jamais la source.</summary>
public class FailoverMultiSeriesTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly DateOnly From = new(2026, 11, 20);
    private static readonly DateOnly To = new(2026, 11, 29);
    private static readonly CurrencyCode[] Quotes = [Code("USD"), Code("GBP")];

    [Fact]
    public async Task PrimaryUp_RelaysGroupedSeries()
    {
        var handler = new RoutingHttpHandler()
            .On("rates?from=", HttpStatusCode.OK, Fixture("frankfurter-timeseries-daily.json"));
        var provider = Failover(handler, new ManualTimeProvider(Now));

        var result = await provider.GetMultiSeriesAsync(Code("EUR"), Quotes, From, To, SeriesGrouping.Day, Ct);

        Assert.NotNull(result);
        Assert.Equal(2, result.Count);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task GroupedFailure_IsNullWithoutMarkingPrimaryDown()
    {
        var handler = new RoutingHttpHandler()
            .On("rates?from=", HttpStatusCode.ServiceUnavailable);
        var provider = Failover(handler, new ManualTimeProvider(Now));

        var result = await provider.GetMultiSeriesAsync(Code("EUR"), Quotes, From, To, SeriesGrouping.Day, Ct);

        Assert.Null(result);
        Assert.False(provider.IsPrimaryDown);
    }

    [Fact]
    public async Task GroupedException_IsNull()
    {
        var handler = new RoutingHttpHandler()
            .On(url => url.Contains("rates?from=", StringComparison.Ordinal), _ => throw new HttpRequestException("boom"));
        var provider = Failover(handler, new ManualTimeProvider(Now));

        Assert.Null(await provider.GetMultiSeriesAsync(Code("EUR"), Quotes, From, To, SeriesGrouping.Day, Ct));
        Assert.False(provider.IsPrimaryDown);
    }

    [Fact]
    public async Task PrimaryDown_IsNullWithoutRequest()
    {
        var handler = new RoutingHttpHandler()
            .On(IsAllRates, _ => RoutingHttpHandler.Response(HttpStatusCode.ServiceUnavailable))
            .On(IsFawazEur, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture("fawaz-eur-latest.json")));
        var provider = Failover(handler, new ManualTimeProvider(Now));
        await provider.GetLatestAsync(Code("EUR"), null, Ct);
        Assert.True(provider.IsPrimaryDown);
        int before = handler.Requests.Count;

        Assert.Null(await provider.GetMultiSeriesAsync(Code("EUR"), Quotes, From, To, SeriesGrouping.Day, Ct));
        Assert.Equal(before, handler.Requests.Count);
    }
}
