using System.Net;
using xRate.Core.Rates;
using static xRate.Core.Tests.Rates.RateTestHelpers;

namespace xRate.Core.Tests.Rates;

/// <summary>fawazahmed0 fallback source (jsDelivr then mirror). No network access: <see cref="RoutingHttpHandler"/>.</summary>
public class FawazProviderTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Latest_ParsesRealResponseAndRequestsLowercaseCode()
    {
        var handler = new RoutingHttpHandler().On(JsDelivrRoot + "currencies/eur.min.json", HttpStatusCode.OK, Fixture("fawaz-eur-latest.json"));

        var result = await Fawaz(handler).TryGetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(ProviderStatus.Ok, result.Status);
        var snapshot = result.Value!;
        Assert.Equal(Code("EUR"), snapshot.Base);
        Assert.Equal(1.09479927, snapshot.Rates["USD"]);
        Assert.Equal(new DateOnly(2026, 11, 29), snapshot.RatesDate);
        Assert.Equal(Now.UtcDateTime, snapshot.FetchedAtUtc);
        Assert.Equal(RateSourceNames.Fawaz, snapshot.Source);
        Assert.Equal(JsDelivrRoot + "currencies/eur.min.json", Assert.Single(handler.Requests).Url);
    }

    [Fact]
    public async Task Latest_WithQuotes_ReturnsOnlyThem()
    {
        var handler = new RoutingHttpHandler().On(IsFawazEur, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture("fawaz-eur-latest.json")));

        var snapshot = await Fawaz(handler).GetLatestAsync(Code("EUR"), [Code("GBP"), Code("JPY")], Ct);

        Assert.NotNull(snapshot);
        Assert.Equal(["GBP", "JPY"], snapshot.Rates.Keys.Order());
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Latest_JsDelivrFails_UsesMirror(HttpStatusCode status)
    {
        var handler = new RoutingHttpHandler()
            .On(JsDelivrRoot, status)
            .On(MirrorRoot + "currencies/eur.min.json", HttpStatusCode.OK, Fixture("fawaz-eur-latest.json"));

        var result = await Fawaz(handler).TryGetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(ProviderStatus.Ok, result.Status);
        Assert.Equal(2, handler.Requests.Count);
        Assert.StartsWith(MirrorRoot, handler.Requests[1].Url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Latest_JsDelivrInvalidBody_UsesMirror()
    {
        var handler = new RoutingHttpHandler()
            .On(JsDelivrRoot, HttpStatusCode.OK, "<html>oops</html>", mediaType: "text/html")
            .On(MirrorRoot, HttpStatusCode.OK, Fixture("fawaz-eur-latest.json"));

        Assert.Equal(ProviderStatus.Ok, (await Fawaz(handler).TryGetLatestAsync(Code("EUR"), null, Ct)).Status);
    }

    [Fact]
    public async Task Latest_404OnBothHosts_IsNoData()
    {
        var handler = new RoutingHttpHandler()
            .On(JsDelivrRoot, HttpStatusCode.NotFound, Fixture("fawaz-error-not-found.txt"), mediaType: "text/plain")
            .On(MirrorRoot, HttpStatusCode.NotFound);

        var result = await Fawaz(handler).TryGetLatestAsync(Code("USD"), null, Ct);

        Assert.Equal(ProviderStatus.NoData, result.Status);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Latest_BothHostsDown_IsUnavailable()
    {
        var handler = new RoutingHttpHandler()
            .On(JsDelivrRoot, HttpStatusCode.ServiceUnavailable)
            .On(MirrorRoot, HttpStatusCode.NotFound);

        Assert.Equal(ProviderStatus.Unavailable, (await Fawaz(handler).TryGetLatestAsync(Code("EUR"), null, Ct)).Status);
    }

    [Fact]
    public async Task Latest_TimeoutOnBothHosts_IsUnavailable()
    {
        var handler = new RoutingHttpHandler().On(_ => true, _ => throw new TaskCanceledException("timeout", new TimeoutException()));

        Assert.Equal(ProviderStatus.Unavailable, (await Fawaz(handler).TryGetLatestAsync(Code("EUR"), null, Ct)).Status);
    }

    [Fact]
    public async Task Latest_CallerCancelled_Throws()
    {
        // The real HTTP handler throws OperationCanceledException when the token is cancelled.
        var handler = new RoutingHttpHandler().On(_ => true, _ => throw new TaskCanceledException());
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Fawaz(handler).TryGetLatestAsync(Code("EUR"), null, cts.Token));
    }

    [Fact]
    public async Task Latest_UnknownBase_IsNoDataWithoutRequest()
    {
        var handler = new RoutingHttpHandler();

        Assert.Equal(ProviderStatus.NoData, (await Fawaz(handler).TryGetLatestAsync(Code("ZZZ"), null, Ct)).Status);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Latest_OnlyBaseInTable_IsNoData()
    {
        var handler = new RoutingHttpHandler().On(IsFawazEur, _ => RoutingHttpHandler.Response(HttpStatusCode.OK,
            """{ "date": "2026-11-29", "eur": { "eur": 1, "eurc": 1.0018 } }"""));

        Assert.Equal(ProviderStatus.NoData, (await Fawaz(handler).TryGetLatestAsync(Code("EUR"), null, Ct)).Status);
    }

    [Fact]
    public async Task SeriesAndCurrencies_AreNotSupported()
    {
        var handler = new RoutingHttpHandler();
        var provider = Fawaz(handler);
        IDetailedRateProvider detailed = provider;

        Assert.Null(await provider.GetSeriesAsync(Code("EUR"), Code("USD"), new DateOnly(2026, 1, 1), new DateOnly(2026, 11, 30), SeriesGrouping.Day, Ct));
        Assert.Null(await provider.GetCurrenciesAsync(Ct));
        Assert.Equal(ProviderStatus.NoData, (await detailed.TryGetSeriesAsync(Code("EUR"), Code("USD"), new DateOnly(2026, 1, 1), new DateOnly(2026, 11, 30), SeriesGrouping.Day, Ct)).Status);
        Assert.Equal(ProviderStatus.NoData, (await detailed.TryGetCurrenciesAsync(Ct)).Status);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public void Name_IsFawaz()
    {
        Assert.Equal(RateSourceNames.Fawaz, Fawaz(new RoutingHttpHandler()).Name);
    }
}
