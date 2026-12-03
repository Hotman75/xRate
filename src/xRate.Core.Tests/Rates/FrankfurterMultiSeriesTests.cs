using System.Net;
using xRate.Core.Rates;
using static xRate.Core.Tests.Rates.RateTestHelpers;

namespace xRate.Core.Tests.Rates;

/// <summary>Séries groupées Frankfurter (phase 11) : une requête pour plusieurs paires. Aucun accès réseau.</summary>
public class FrankfurterMultiSeriesTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly DateOnly From = new(2026, 11, 20);
    private static readonly DateOnly To = new(2026, 11, 29);

    [Fact]
    public async Task Grouped_SortsQuotesInUrlAndSplitsSeriesPerQuote()
    {
        var handler = new RoutingHttpHandler()
            .On("rates?from=2026-11-20&to=2026-11-29&base=EUR&quotes=GBP,JPY,USD", HttpStatusCode.OK, Fixture("frankfurter-timeseries-daily.json"));

        var result = await Frankfurter(handler).GetMultiSeriesAsync(Code("EUR"), [Code("USD"), Code("GBP"), Code("JPY"), Code("USD"), Code("EUR")], From, To, SeriesGrouping.Day, Ct);

        Assert.NotNull(result);
        Assert.Equal(["GBP", "JPY", "USD"], result.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(0.83683, result["GBP"].Points[0].Rate);
        Assert.Equal(1.0987, result["usd"].Points[0].Rate); // clés insensibles à la casse
        Assert.All(result.Values, s => Assert.Equal(s.Points.OrderBy(p => p.Date), s.Points));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Grouped_Monthly_AddsGroupParameter()
    {
        var handler = new RoutingHttpHandler()
            .On("&group=month", HttpStatusCode.OK, """[{"date":"1999-01-01","base":"EUR","quote":"USD","rate":1.16},{"date":"1999-01-01","base":"EUR","quote":"GBP","rate":0.70}]""");

        var result = await Frankfurter(handler).GetMultiSeriesAsync(Code("EUR"), [Code("USD"), Code("GBP")], new DateOnly(1999, 1, 4), new DateOnly(2026, 11, 30), SeriesGrouping.Month, Ct);

        Assert.NotNull(result);
        Assert.Equal(2, result.Count);
        Assert.Equal("https://frankfurter.invalid/v2/rates?from=1999-01-04&to=2026-11-30&base=EUR&quotes=GBP,USD&group=month", handler.Requests[0].Url);
    }

    [Fact]
    public async Task Grouped_422_IsNullSoTheCallerFallsBackPerPair()
    {
        var handler = new RoutingHttpHandler()
            .On("rates?from=", HttpStatusCode.UnprocessableEntity, """{"message":"invalid currency: XAG"}""");

        var result = await Frankfurter(handler).GetMultiSeriesAsync(Code("EUR"), [Code("USD"), Code("XAG")], From, To, SeriesGrouping.Day, Ct);

        Assert.Null(result);
        Assert.Single(handler.Requests); // pas de nouvelle tentative
    }

    [Fact]
    public async Task Grouped_ServerError_IsNull()
    {
        var handler = new RoutingHttpHandler().On("rates?from=", HttpStatusCode.ServiceUnavailable);

        Assert.Null(await Frankfurter(handler).GetMultiSeriesAsync(Code("EUR"), [Code("USD"), Code("GBP")], From, To, SeriesGrouping.Week, Ct));
    }

    [Fact]
    public async Task Grouped_EmptyArray_IsEmptyResultNotNull()
    {
        var handler = new RoutingHttpHandler().On("rates?from=", HttpStatusCode.OK, "[]");

        var result = await Frankfurter(handler).GetMultiSeriesAsync(Code("EUR"), [Code("USD"), Code("GBP")], From, To, SeriesGrouping.Week, Ct);

        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public async Task Grouped_InvertedRangeOrNoQuote_IsEmptyWithoutRequest()
    {
        var handler = new RoutingHttpHandler();
        var provider = Frankfurter(handler);

        Assert.Empty((await provider.GetMultiSeriesAsync(Code("EUR"), [Code("USD")], To, From, SeriesGrouping.Day, Ct))!);
        Assert.Empty((await provider.GetMultiSeriesAsync(Code("EUR"), [Code("EUR")], From, To, SeriesGrouping.Day, Ct))!);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Grouped_DailyEndingToday_CompletesLaggingQuotesWithOneLatestRequest()
    {
        var handler = new RoutingHttpHandler()
            .On("rates?from=", HttpStatusCode.OK, Fixture("frankfurter-timeseries-daily.json"))
            .On("rates?base=EUR&quotes=GBP,USD", HttpStatusCode.OK,
                """[{"date":"2026-11-30","base":"EUR","quote":"GBP","rate":0.84},{"date":"2026-11-30","base":"EUR","quote":"USD","rate":1.1}]""");

        var result = await Frankfurter(handler).GetMultiSeriesAsync(Code("EUR"), [Code("USD"), Code("GBP")], From, new DateOnly(2026, 11, 30), SeriesGrouping.Day, Ct);

        Assert.NotNull(result);
        Assert.Equal(1.1, result["USD"].Points[^1].Rate);
        Assert.Equal(0.84, result["GBP"].Points[^1].Rate);
        Assert.Equal(new DateOnly(2026, 11, 30), result["USD"].Points[^1].Date);
        Assert.Equal(2, handler.Requests.Count);
    }
}
