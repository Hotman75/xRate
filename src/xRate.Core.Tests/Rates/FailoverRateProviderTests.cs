using System.Net;
using xRate.Core.Rates;
using xRate.Core.Tests.TestUtilities;
using static xRate.Core.Tests.Rates.RateTestHelpers;

namespace xRate.Core.Tests.Rates;

/// <summary>Repli Frankfurter → fawazahmed0 uniquement en cas de panne. Aucun accès réseau.</summary>
public class FailoverRateProviderTests
{
    private const string FawazEur = "/currencies/eur.min.json";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static RoutingHttpHandler FrankfurterDown() => new RoutingHttpHandler()
        .On(IsAllRates, _ => RoutingHttpHandler.Response(HttpStatusCode.ServiceUnavailable))
        .On(IsFawazEur, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture("fawaz-eur-latest.json")));

    [Fact]
    public async Task FrankfurterUp_UsesItAndNeverCallsFallback()
    {
        var handler = new RoutingHttpHandler()
            .On(IsAllRates, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture("frankfurter-rates-latest.json")))
            .On(IsFawazEur, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture("fawaz-eur-latest.json")));
        var provider = Failover(handler, new ManualTimeProvider(Now));

        var snapshot = await provider.GetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(RateSourceNames.Frankfurter, snapshot!.Source);
        Assert.Equal(RateSourceNames.Frankfurter, provider.Name);
        Assert.False(provider.IsPrimaryDown);
        Assert.Equal(0, handler.Count(FawazEur));
    }

    [Fact]
    public async Task FrankfurterDown_FallsBackAndReportsFawaz()
    {
        var handler = FrankfurterDown();
        var provider = Failover(handler, new ManualTimeProvider(Now));

        var result = await provider.TryGetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(ProviderStatus.Ok, result.Status);
        Assert.Equal(RateSourceNames.Fawaz, result.Value!.Source);
        Assert.Equal(1.09479927, result.Value.Rates["USD"]);
        Assert.Equal(RateSourceNames.Fawaz, provider.Name);
        Assert.True(provider.IsPrimaryDown);
    }

    [Fact]
    public async Task FrankfurterTimeout_FallsBack()
    {
        var handler = new RoutingHttpHandler()
            .On(IsAllRates, _ => throw new TaskCanceledException("timeout", new TimeoutException()))
            .On(IsFawazEur, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture("fawaz-eur-latest.json")));

        var snapshot = await Failover(handler, new ManualTimeProvider(Now)).GetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(RateSourceNames.Fawaz, snapshot!.Source);
    }

    [Fact]
    public async Task FrankfurterNoData_DoesNotFallBack()
    {
        // 422 sur un code connu de l'app mais refusé par Frankfurter : « pas de données », pas une panne.
        var handler = new RoutingHttpHandler()
            .On("quotes=VES", HttpStatusCode.UnprocessableEntity, """{"status":422,"message":"invalid currency: VES"}""")
            .On(IsFawazEur, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture("fawaz-eur-latest.json")));
        var provider = Failover(handler, new ManualTimeProvider(Now));

        var result = await provider.TryGetLatestAsync(Code("EUR"), [Code("VES")], Ct);

        Assert.Equal(ProviderStatus.NoData, result.Status);
        Assert.False(provider.IsPrimaryDown);
        Assert.Equal(0, handler.Count(FawazEur));
    }

    [Fact]
    public async Task FrankfurterEmptyRange_DoesNotFallBack()
    {
        var handler = new RoutingHttpHandler().On("rates?from=", HttpStatusCode.OK, Fixture("frankfurter-rates-empty.json"));
        var provider = Failover(handler, new ManualTimeProvider(Now));

        var result = await provider.TryGetSeriesAsync(Code("EUR"), Code("USD"), new DateOnly(2030, 1, 1), new DateOnly(2030, 2, 1), SeriesGrouping.Day, Ct);

        Assert.Equal(ProviderStatus.NoData, result.Status);
        Assert.False(provider.IsPrimaryDown);
    }

    [Fact]
    public async Task Offline_DoesNotFallBack()
    {
        var handler = FrankfurterDown();
        var provider = Failover(handler, new ManualTimeProvider(Now), online: () => false);

        var result = await provider.TryGetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(ProviderStatus.Unavailable, result.Status);
        Assert.False(provider.IsPrimaryDown);
        Assert.Equal(RateSourceNames.Frankfurter, provider.Name);
        Assert.Equal(0, handler.Count(FawazEur));
    }

    [Fact]
    public async Task AfterOutage_UsesFallbackDirectlyThenRetriesPrimaryAfterDelay()
    {
        var handler = FrankfurterDown();
        var clock = new ManualTimeProvider(Now);
        var provider = Failover(handler, clock);

        await provider.GetLatestAsync(Code("EUR"), null, Ct);
        Assert.Equal(1, handler.Count("frankfurter.invalid"));

        clock.Advance(TimeSpan.FromMinutes(10));
        var during = await provider.GetLatestAsync(Code("EUR"), null, Ct);
        Assert.Equal(RateSourceNames.Fawaz, during!.Source);
        Assert.Equal(1, handler.Count("frankfurter.invalid")); // Frankfurter pas réessayé pendant 15 min

        // Frankfurter rétabli, délai écoulé : il redevient la source.
        handler.On(IsAllRates, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture("frankfurter-rates-latest.json")));
        clock.Advance(FailoverRateProvider.PrimaryRetryDelay);
        Assert.False(provider.IsPrimaryDown);

        var after = await provider.GetLatestAsync(Code("EUR"), null, Ct);
        Assert.Equal(RateSourceNames.Frankfurter, after!.Source);
        Assert.Equal(RateSourceNames.Frankfurter, provider.Name);
        Assert.Equal(2, handler.Count(FawazEur));
    }

    [Fact]
    public async Task FallbackDownWhilePrimaryDown_RetriesPrimaryEarly()
    {
        var handler = FrankfurterDown();
        var clock = new ManualTimeProvider(Now);
        var provider = Failover(handler, clock);
        await provider.GetLatestAsync(Code("EUR"), null, Ct);
        Assert.True(provider.IsPrimaryDown);

        handler.On(IsFawazEur, _ => RoutingHttpHandler.Response(HttpStatusCode.ServiceUnavailable));
        handler.On(IsAllRates, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture("frankfurter-rates-latest.json")));

        var snapshot = await provider.GetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(RateSourceNames.Frankfurter, snapshot!.Source);
        Assert.False(provider.IsPrimaryDown);
    }

    [Fact]
    public async Task BothDown_IsUnavailable()
    {
        var handler = new RoutingHttpHandler().On(_ => true, _ => RoutingHttpHandler.Response(HttpStatusCode.BadGateway));
        var provider = Failover(handler, new ManualTimeProvider(Now));

        Assert.Equal(ProviderStatus.Unavailable, (await provider.TryGetLatestAsync(Code("EUR"), null, Ct)).Status);
        Assert.Equal(ProviderStatus.Unavailable, (await provider.TryGetLatestAsync(Code("EUR"), null, Ct)).Status);
        Assert.Null(await provider.GetLatestAsync(Code("EUR"), null, Ct));
    }

    [Fact]
    public async Task SeriesOutage_ReturnsPrimaryResultWithoutMarkingItDown()
    {
        var handler = new RoutingHttpHandler()
            .On("rates?from=", HttpStatusCode.ServiceUnavailable)
            .On(IsAllRates, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture("frankfurter-rates-latest.json")));
        var provider = Failover(handler, new ManualTimeProvider(Now));

        var result = await provider.TryGetSeriesAsync(Code("EUR"), Code("USD"), new DateOnly(2026, 1, 1), new DateOnly(2026, 11, 30), SeriesGrouping.Week, Ct);

        Assert.Equal(ProviderStatus.Unavailable, result.Status); // résultat du primaire, sans repli (fawaz n'a pas de séries)
        Assert.False(provider.IsPrimaryDown);
        Assert.Equal(RateSourceNames.Frankfurter, provider.Name);

        // Les derniers taux viennent toujours de Frankfurter.
        var latest = await provider.GetLatestAsync(Code("EUR"), null, Ct);
        Assert.Equal(RateSourceNames.Frankfurter, latest!.Source);
        Assert.Equal(0, handler.Count(FawazEur));
    }

    [Fact]
    public async Task CurrenciesOutage_DoesNotMarkPrimaryDown()
    {
        var handler = new RoutingHttpHandler().On(FrankfurterRoot + "currencies", HttpStatusCode.ServiceUnavailable);
        var provider = Failover(handler, new ManualTimeProvider(Now));

        var result = await provider.TryGetCurrenciesAsync(Ct);

        Assert.Equal(ProviderStatus.Unavailable, result.Status);
        Assert.False(provider.IsPrimaryDown);
    }

    [Fact]
    public async Task Latest404_FallsBack()
    {
        var handler = new RoutingHttpHandler()
            .On(IsAllRates, _ => RoutingHttpHandler.Response(HttpStatusCode.NotFound))
            .On(IsFawazEur, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, Fixture("fawaz-eur-latest.json")));
        var provider = Failover(handler, new ManualTimeProvider(Now));

        var snapshot = await provider.GetLatestAsync(Code("EUR"), null, Ct);

        Assert.Equal(RateSourceNames.Fawaz, snapshot!.Source);
        Assert.True(provider.IsPrimaryDown);
    }

    [Fact]
    public async Task Currencies_ComeFromFrankfurter()
    {
        var handler = new RoutingHttpHandler().On(FrankfurterRoot + "currencies", HttpStatusCode.OK, Fixture("frankfurter-currencies.json"));

        var currencies = await Failover(handler, new ManualTimeProvider(Now)).GetCurrenciesAsync(Ct);

        Assert.NotNull(currencies);
        Assert.NotEmpty(currencies);
    }
}
