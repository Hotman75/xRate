using System.Net;
using xRate.Core.Rates;
using xRate.Core.Tests.TestUtilities;
using static xRate.Core.Tests.Rates.RateTestHelpers;

namespace xRate.Core.Tests.Rates;

/// <summary>Frankfurter v2 sur des réponses réelles (fixtures). Aucun accès réseau : <see cref="RoutingHttpHandler"/>.</summary>
public class FrankfurterProviderTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Latest_AllEurRates_ParsesRealResponse()
    {
        var handler = new RoutingHttpHandler().On(IsAllRates, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture("frankfurter-rates-latest.json")));

        var result = await Frankfurter(handler).TryGetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(ProviderStatus.Ok, result.Status);
        var snapshot = result.Value!;
        Assert.Equal(Code("EUR"), snapshot.Base);
        Assert.Equal(1.6499, snapshot.Rates["AUD"]);
        Assert.Equal(0.000018234, snapshot.Rates["btc"]); // insensible à la casse
        Assert.Equal(new DateOnly(2026, 11, 30), snapshot.RatesDate); // date la plus récente
        Assert.Equal(Now.UtcDateTime, snapshot.FetchedAtUtc);
        Assert.Equal(RateSourceNames.Frankfurter, snapshot.Source);
        Assert.Equal(FrankfurterRoot + "rates", Assert.Single(handler.Requests).Url);
    }

    [Fact]
    public async Task Latest_BaseAndQuotes_SendsSortedQuotesAndAddsIdentity()
    {
        var handler = new RoutingHttpHandler()
            .On("rates?base=USD&quotes=EUR,GBP,JPY", HttpStatusCode.OK, Fixture("frankfurter-rates-base-quotes.json"));

        var snapshot = await Frankfurter(handler).GetLatestAsync(Code("USD"), [Code("JPY"), Code("USD"), Code("EUR"), Code("GBP"), Code("JPY")], Ct);

        Assert.NotNull(snapshot);
        Assert.Equal(0.91173, snapshot.Rates["EUR"]);
        Assert.Equal(159.45, snapshot.Rates["JPY"]);
        Assert.Equal(1.0, snapshot.Rates["USD"]);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Latest_UnknownCodesAreNeverSent()
    {
        var handler = new RoutingHttpHandler();
        var provider = Frankfurter(handler);

        Assert.Equal(ProviderStatus.NoData, (await provider.TryGetLatestAsync(Code("ZZZ"), null, Ct)).Status);
        Assert.Equal(ProviderStatus.NoData, (await provider.TryGetLatestAsync(Code("EUR"), [Code("ZZZ")], Ct)).Status);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Latest_OnlyTheBaseAsQuote_ReturnsIdentityWithoutRequest()
    {
        var handler = new RoutingHttpHandler();

        var result = await Frankfurter(handler).TryGetLatestAsync(Code("EUR"), [Code("EUR")], Ct);

        Assert.Equal(ProviderStatus.Ok, result.Status);
        Assert.Equal(1.0, Assert.Single(result.Value!.Rates).Value);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Latest_422OnAQuote_RetriesWithoutIt()
    {
        var handler = new RoutingHttpHandler()
            .On("quotes=USD,VES", HttpStatusCode.UnprocessableEntity, """{"status":422,"message":"invalid currency: VES"}""")
            .On(u => u.EndsWith("quotes=USD", StringComparison.Ordinal), _ => RoutingHttpHandler.Response(HttpStatusCode.OK,
                """[{"date":"2026-11-30","base":"EUR","quote":"USD","rate":1.0969}]"""));

        var result = await Frankfurter(handler).TryGetLatestAsync(Code("EUR"), [Code("VES"), Code("USD")], Ct);

        Assert.Equal(ProviderStatus.Ok, result.Status);
        Assert.Equal(1.0969, Assert.Single(result.Value!.Rates).Value);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Latest_422OnTheOnlyQuote_IsNoDataNotOutage()
    {
        var handler = new RoutingHttpHandler()
            .On("quotes=VES", HttpStatusCode.UnprocessableEntity, """{"status":422,"message":"invalid currency: VES"}""");

        var result = await Frankfurter(handler).TryGetLatestAsync(Code("EUR"), [Code("VES")], Ct);

        Assert.Equal(ProviderStatus.NoData, result.Status);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Latest_422NamingAnotherCode_StopsWithNoData()
    {
        var handler = new RoutingHttpHandler()
            .On("rates?base=", HttpStatusCode.UnprocessableEntity, Fixture("frankfurter-error-invalid-currency.json"));

        var result = await Frankfurter(handler).TryGetLatestAsync(Code("USD"), [Code("EUR"), Code("GBP")], Ct);

        Assert.Equal(ProviderStatus.NoData, result.Status);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Latest_EmptyArray_IsNoData()
    {
        var handler = new RoutingHttpHandler().On("rates", HttpStatusCode.OK, Fixture("frankfurter-rates-empty.json"));

        var result = await Frankfurter(handler).TryGetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(ProviderStatus.NoData, result.Status);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    public async Task Latest_ServerErrors_AreUnavailable(HttpStatusCode status)
    {
        var handler = new RoutingHttpHandler().On("rates", status);

        var result = await Frankfurter(handler).TryGetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(ProviderStatus.Unavailable, result.Status);
        Assert.Null(result.Value);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task Latest_ClientErrorsOtherThan422_AreUnavailable(HttpStatusCode status)
    {
        // API bloquée ou déplacée : panne (repli), pas « pas de données ».
        var handler = new RoutingHttpHandler().On("rates", status);

        var result = await Frankfurter(handler).TryGetLatestAsync(Code("EUR"), [Code("USD")], Ct);

        Assert.Equal(ProviderStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task Series_404_IsStillNoData()
    {
        var handler = new RoutingHttpHandler().On("rates?from=", HttpStatusCode.NotFound);

        var result = await Frankfurter(handler).TryGetSeriesAsync(Code("EUR"), Code("USD"), new DateOnly(2026, 1, 1), new DateOnly(2026, 11, 30), SeriesGrouping.Week, Ct);

        Assert.Equal(ProviderStatus.NoData, result.Status);
    }

    [Fact]
    public async Task Latest_ResponseOverSizeLimit_IsUnavailable()
    {
        var huge = new string(' ', (int)ProviderHttpClient.MaxResponseBytes + 1024) + "[]";
        var handler = new RoutingHttpHandler().On("rates", HttpStatusCode.OK, huge);
        var client = ProviderHttpClient.Create(new Uri(FrankfurterRoot), handler);

        var result = await new FrankfurterProvider(client, new ManualTimeProvider(Now)).TryGetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(ProviderStatus.Unavailable, result.Status);
        Assert.Equal(ProviderHttpClient.MaxResponseBytes, client.MaxResponseContentBufferSize);
        Assert.Equal(Timeout.InfiniteTimeSpan, client.Timeout);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"status":200}""")]
    public async Task Latest_InvalidBody_IsUnavailable(string body)
    {
        var handler = new RoutingHttpHandler().On("rates", HttpStatusCode.OK, body);

        var result = await Frankfurter(handler).TryGetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(ProviderStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task Latest_Timeout_IsUnavailable()
    {
        // HttpClient signale son délai dépassé par une TaskCanceledException (jeton de l'appelant non annulé).
        var handler = new RoutingHttpHandler().On(_ => true, _ => throw new TaskCanceledException("timeout", new TimeoutException()));

        var result = await Frankfurter(handler).TryGetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(ProviderStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task Latest_NetworkError_IsUnavailable()
    {
        var handler = new RoutingHttpHandler().On(_ => true, _ => throw new HttpRequestException("no route"));

        Assert.Null(await Frankfurter(handler).GetLatestAsync(Code("EUR"), null, Ct));
    }

    [Fact]
    public async Task Latest_CallerCancelled_Throws()
    {
        // Le vrai handler HTTP lève OperationCanceledException quand le jeton est annulé.
        var handler = new RoutingHttpHandler().On(_ => true, _ => throw new TaskCanceledException());
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Frankfurter(handler).TryGetLatestAsync(Code("EUR"), null, cts.Token));
    }

    [Fact]
    public async Task Latest_Etag_SendsIfNoneMatchAndReuses304Body()
    {
        int calls = 0;
        var handler = new RoutingHttpHandler().On(IsAllRates, _ => ++calls == 1
            ? RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture("frankfurter-rates-latest.json"), "\"v1\"")
            : RoutingHttpHandler.Response(HttpStatusCode.NotModified));
        var provider = Frankfurter(handler);

        var first = await provider.TryGetLatestAsync(Code("EUR"), null, Ct);
        var second = await provider.TryGetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(ProviderStatus.Ok, second.Status);
        Assert.Equal(first.Value!.Rates, second.Value!.Rates);
        Assert.Equal(first.Value.RatesDate, second.Value.RatesDate);
        Assert.Null(handler.Requests[0].IfNoneMatch);
        Assert.Equal("\"v1\"", handler.Requests[1].IfNoneMatch);
    }

    [Fact]
    public async Task Latest_304WithoutCachedBody_IsUnavailable()
    {
        var handler = new RoutingHttpHandler().On("rates", HttpStatusCode.NotModified);

        var result = await Frankfurter(handler).TryGetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(ProviderStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task Latest_ResponseWithoutEtag_SendsNoIfNoneMatch()
    {
        var handler = new RoutingHttpHandler().On("rates", HttpStatusCode.OK, Fixture("frankfurter-rates-latest.json"));
        var provider = Frankfurter(handler);

        await provider.TryGetLatestAsync(Code("EUR"), null, Ct);
        await provider.TryGetLatestAsync(Code("EUR"), null, Ct);

        Assert.All(handler.Requests, r => Assert.Null(r.IfNoneMatch));
    }

    [Fact]
    public async Task Series_Daily_ReturnsSortedPointsOfTheQuote()
    {
        var handler = new RoutingHttpHandler()
            .On("rates?from=2026-11-20&to=2026-11-29&base=EUR&quotes=USD", HttpStatusCode.OK, Fixture("frankfurter-timeseries-daily.json"));

        var series = await Frankfurter(handler).GetSeriesAsync(Code("EUR"), Code("USD"), new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 29), SeriesGrouping.Day, Ct);

        Assert.NotNull(series);
        Assert.Equal(new DateOnly(2026, 11, 20), series.Points[0].Date);
        Assert.Equal(1.0987, series.Points[0].Rate);
        Assert.Equal(new DateOnly(2026, 11, 29), series.Points[^1].Date);
        Assert.Equal(series.Points.OrderBy(p => p.Date), series.Points);
        Assert.Single(handler.Requests); // série déjà complète : pas d'appel « latest »
    }

    [Fact]
    public async Task Series_DailyEndingYesterday_IsCompletedWithLatestRate()
    {
        var handler = new RoutingHttpHandler()
            .On("rates?from=", HttpStatusCode.OK, Fixture("frankfurter-timeseries-daily.json"))
            .On("rates?base=EUR&quotes=USD", HttpStatusCode.OK, """[{"date":"2026-11-30","base":"EUR","quote":"USD","rate":1.1}]""");

        var series = await Frankfurter(handler).GetSeriesAsync(Code("EUR"), Code("USD"), new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 30), SeriesGrouping.Day, Ct);

        Assert.NotNull(series);
        Assert.Equal(new DateOnly(2026, 11, 30), series.Points[^1].Date);
        Assert.Equal(1.1, series.Points[^1].Rate);
    }

    [Fact]
    public async Task Series_InvertedRange_IsNoDataWithoutRequest()
    {
        var handler = new RoutingHttpHandler();

        var result = await Frankfurter(handler).TryGetSeriesAsync(Code("EUR"), Code("USD"), new DateOnly(2026, 11, 30), new DateOnly(2026, 11, 1), SeriesGrouping.Day, Ct);

        Assert.Equal(ProviderStatus.NoData, result.Status);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Series_ServerError_IsUnavailable()
    {
        var handler = new RoutingHttpHandler().On("rates?from=", HttpStatusCode.ServiceUnavailable);

        var result = await Frankfurter(handler).TryGetSeriesAsync(Code("EUR"), Code("USD"), new DateOnly(2026, 1, 1), new DateOnly(2026, 11, 30), SeriesGrouping.Week, Ct);

        Assert.Equal(ProviderStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task Currencies_ParsesRealCatalog()
    {
        var handler = new RoutingHttpHandler().On(FrankfurterRoot + "currencies", HttpStatusCode.OK, Fixture("frankfurter-currencies.json"));

        var result = await Frankfurter(handler).TryGetCurrenciesAsync(Ct);

        Assert.Equal(ProviderStatus.Ok, result.Status);
        Assert.Contains(result.Value!, c => c.Code == Code("USD"));
    }

    [Fact]
    public async Task Currencies_ServerError_IsUnavailable()
    {
        var handler = new RoutingHttpHandler().On("currencies", HttpStatusCode.BadGateway);

        Assert.Equal(ProviderStatus.Unavailable, (await Frankfurter(handler).TryGetCurrenciesAsync(Ct)).Status);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, false)]
    [InlineData(HttpStatusCode.NotFound, false)]
    [InlineData(HttpStatusCode.UnprocessableEntity, false)]
    [InlineData(HttpStatusCode.RequestTimeout, true)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.InternalServerError, true)]
    [InlineData(HttpStatusCode.MovedPermanently, true)]
    public void Classify_SeparatesOutagesFromMissingData(HttpStatusCode code, bool outage)
    {
        Assert.Equal(outage ? ProviderStatus.Unavailable : ProviderStatus.NoData, FrankfurterProvider.Classify(code));
    }
}
