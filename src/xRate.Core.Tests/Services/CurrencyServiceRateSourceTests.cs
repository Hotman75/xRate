using System.Net;
using System.Text.Json;
using xRate.Core.Models;
using xRate.Core.Rates;
using xRate.Core.Services;
using xRate.Core.Tests.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Services;

/// <summary>
/// CurrencyService wired to a rate provider: source reported and written to rates_all.json,
/// v1 format compatibility (without Source), cross rates from the cache. No real network access.
/// </summary>
public class CurrencyServiceRateSourceTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 29, 17, 0, 0, TimeSpan.Zero);

    private const string V1Cache = """{ "LastUpdate": "2026-11-29T18:00:00+01:00", "Rates": { "EUR": 1, "USD": 1.1, "GBP": 0.85, "JPY": 165 } }""";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static CurrencyService Create(string path, IRateProvider provider) =>
        new(path, provider, () => true, new ManualTimeProvider(Start));

    private static FakeRateProvider EurRates(string source) => new(source)
    {
        Latest = (b, _) => FakeRateProvider.Snapshot(b.Value, source, new DateOnly(2026, 11, 29), ("USD", 1.0948), ("GBP", 0.8356))
    };

    private static string? SourceOnDisk(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.TryGetProperty("Source", out var source) ? source.GetString() : null;
    }

    [Fact]
    public void V1CacheWithoutSource_IsReadAndReportedAsFrankfurter()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        File.WriteAllText(path, V1Cache);

        var service = Create(path, new FakeRateProvider());

        Assert.Equal(RateSourceNames.Frankfurter, service.RatesSource);
        Assert.Equal(1.1, service.GetCachedConversion("EUR", "USD")!.Rates![0].Rate, precision: 10);
    }

    [Fact]
    public void EmptyCache_ReportsFrankfurter()
    {
        using var temp = new TempDirectory();

        Assert.Equal(RateSourceNames.Frankfurter, Create(temp.File("missing.json"), new FakeRateProvider()).RatesSource);
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    [InlineData("null")]
    public void CacheWithBlankSource_ReportsFrankfurter(string sourceJson)
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        File.WriteAllText(path, $$"""{ "LastUpdate": "2026-11-29T17:00:00Z", "Rates": { "EUR": 1, "USD": 1.1 }, "Source": {{sourceJson}} }""");

        Assert.Equal(RateSourceNames.Frankfurter, Create(path, new FakeRateProvider()).RatesSource);
    }

    [Fact]
    public void CacheWithOverlongSource_ReportsFrankfurter()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        File.WriteAllText(path, $$"""{ "LastUpdate": "2026-11-29T17:00:00Z", "Rates": { "EUR": 1, "USD": 1.1 }, "Source": "{{new string('x', 65)}}" }""");

        Assert.Equal(RateSourceNames.Frankfurter, Create(path, new FakeRateProvider()).RatesSource);
    }

    [Fact]
    public void CacheWithFawazSource_IsReported()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        File.WriteAllText(path, """{ "LastUpdate": "2026-11-29T17:00:00Z", "Rates": { "EUR": 1, "USD": 1.1 }, "Source": "fawazahmed0" }""");

        Assert.Equal(RateSourceNames.Fawaz, Create(path, new FakeRateProvider()).RatesSource);
    }

    [Fact]
    public async Task Refresh_WithFallbackSource_WritesSourceAndKeepsV1Fields()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        var provider = EurRates(RateSourceNames.Fawaz);
        var service = Create(path, provider);

        Assert.Equal(SyncStatus.Ok, await service.ForceRefreshAsync(Ct));

        Assert.Equal(RateSourceNames.Fawaz, service.RatesSource);
        Assert.Equal(RateSourceNames.Fawaz, SourceOnDisk(path));
        var (b, quotes) = Assert.Single(provider.Calls);
        Assert.Equal("EUR", b.Value);
        Assert.Null(quotes);

        // v1 format fields still present (the old extension re-reads and rewrites this file).
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        Assert.True(doc.RootElement.TryGetProperty("LastUpdate", out _));
        var rates = doc.RootElement.GetProperty("Rates");
        Assert.Equal(1.0, rates.GetProperty("EUR").GetDouble());
        Assert.Equal(1.0948, rates.GetProperty("USD").GetDouble());

        // A new instance re-reads the source.
        Assert.Equal(RateSourceNames.Fawaz, new CurrencyService(path).RatesSource);
    }

    [Fact]
    public async Task Refresh_WithFrankfurterHttpClient_WritesFrankfurterSource()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        var handler = new RoutingHttpHandler().On(RateTestHelpers.IsAllRates,
            _ => RoutingHttpHandler.Response(HttpStatusCode.OK, RateTestHelpers.Fixture("frankfurter-rates-latest.json")));
        // The fixture is dated 30/11: the clock is on that day (a rates date is never later than today).
        var service = new CurrencyService(path, handler.CreateClient(), () => true, new ManualTimeProvider(Start.AddDays(1)));

        Assert.Equal(SyncStatus.Ok, await service.ForceRefreshAsync(Ct));

        Assert.Equal(RateSourceNames.Frankfurter, SourceOnDisk(path));
        Assert.Equal(new DateOnly(2026, 11, 30), service.RatesDate);
        Assert.Equal(1.6499, service.GetCachedConversion("EUR", "AUD")!.Rates![0].Rate, precision: 10);
    }

    [Fact]
    public async Task OldVersionRewritesFileWithoutSource_ReportsFrankfurterAgain()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        var service = Create(path, EurRates(RateSourceNames.Fawaz));
        await service.ForceRefreshAsync(Ct);
        Assert.Equal(RateSourceNames.Fawaz, service.RatesSource);

        // The old extension rewrites the cache (newer) without the Source field.
        File.WriteAllText(path, """{ "LastUpdate": "2026-11-29T19:00:00+01:00", "Rates": { "EUR": 1, "USD": 1.2 } }""");
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(5));

        Assert.Equal(RateSourceNames.Frankfurter, service.RatesSource);
        Assert.Equal(1.2, service.GetCachedConversion("EUR", "USD")!.Rates![0].Rate, precision: 10);
    }

    [Fact]
    public async Task Refresh_ProviderFails_IsErrorAndKeepsCache()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        File.WriteAllText(path, V1Cache);
        var service = Create(path, new FakeRateProvider());

        Assert.Equal(SyncStatus.Error, await service.ForceRefreshAsync(Ct));
        Assert.Equal(1.1, service.GetCachedConversion("EUR", "USD")!.Rates![0].Rate, precision: 10);
        Assert.Equal(V1Cache, File.ReadAllText(path));
    }

    [Fact]
    public async Task Refresh_SnapshotForAnotherBase_IsError()
    {
        using var temp = new TempDirectory();
        var provider = new FakeRateProvider
        {
            Latest = (_, _) => FakeRateProvider.Snapshot("USD", RateSourceNames.Frankfurter, null, ("EUR", 0.91))
        };

        Assert.Equal(SyncStatus.Error, await Create(temp.File("rates_all.json"), provider).ForceRefreshAsync(Ct));
    }

    [Fact]
    public async Task Refresh_OnlyInvalidRates_IsError()
    {
        using var temp = new TempDirectory();
        var provider = new FakeRateProvider
        {
            Latest = (b, _) => FakeRateProvider.Snapshot(b.Value, RateSourceNames.Frankfurter, null, ("USD", double.NaN), ("GBP", -1))
        };

        Assert.Equal(SyncStatus.Error, await Create(temp.File("rates_all.json"), provider).ForceRefreshAsync(Ct));
    }

    [Fact]
    public async Task GetConversion_UsesProviderWithSingleQuote()
    {
        using var temp = new TempDirectory();
        var provider = new FakeRateProvider
        {
            Latest = (b, q) => q is null
                ? FakeRateProvider.Snapshot("EUR", RateSourceNames.Frankfurter, null, ("USD", 1.1))
                : FakeRateProvider.Snapshot(b.Value, RateSourceNames.Fawaz, new DateOnly(2026, 11, 28), ("JPY", 159.45))
        };
        var service = Create(temp.File("rates_all.json"), provider);

        var result = await service.GetConversionAsync("usd", "jpy");

        Assert.NotNull(result);
        Assert.Equal(RateSource.Live, result.Source);
        Assert.Equal(SyncStatus.Ok, result.Status);
        Assert.Equal(new DateOnly(2026, 11, 28), result.RatesDate);
        var rate = Assert.Single(result.Rates!);
        Assert.Equal(159.45, rate.Rate);
        Assert.Equal("USD", rate.Base);
        Assert.Equal("JPY", rate.Quote);
        Assert.Equal("2026-11-28", rate.Date);
        var first = provider.Calls[0];
        Assert.Equal("USD", first.Base.Value);
        Assert.Equal("JPY", Assert.Single(first.Quotes!).Value);
    }

    [Fact]
    public async Task GetConversion_ProviderFails_FallsBackToCache()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        File.WriteAllText(path, V1Cache);
        var service = Create(path, new FakeRateProvider());

        var result = await service.GetConversionAsync("EUR", "USD");

        Assert.NotNull(result);
        Assert.Equal(RateSource.Cache, result.Source);
        Assert.Equal(1.1, result.Rates![0].Rate, precision: 10);
    }

    [Fact]
    public async Task GetConversion_ExposesLiveSourceName()
    {
        using var temp = new TempDirectory();
        var provider = new FakeRateProvider
        {
            Latest = (b, _) => FakeRateProvider.Snapshot(b.Value, RateSourceNames.Fawaz, null, ("JPY", 159.45))
        };

        var result = await Create(temp.File("rates_all.json"), provider).GetConversionAsync("USD", "JPY");

        Assert.Equal(RateSourceNames.Fawaz, result!.SourceName);
    }

    [Fact]
    public async Task CachedConversion_ExposesCacheSourceName_IdentityHasNone()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        File.WriteAllText(path, """{ "LastUpdate": "2026-11-29T17:00:00Z", "Rates": { "EUR": 1, "USD": 1.1 }, "Source": "fawazahmed0" }""");
        var service = Create(path, new FakeRateProvider());

        Assert.Equal(RateSourceNames.Fawaz, service.GetCachedConversion("EUR", "USD")!.SourceName);
        Assert.Equal(RateSourceNames.Fawaz, (await service.GetConversionAsync("EUR", "USD"))!.SourceName); // failure → cache
        Assert.Null(service.GetCachedConversion("EUR", "EUR")!.SourceName);

        File.WriteAllText(path, V1Cache);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(5));
        Assert.Equal(RateSourceNames.Frankfurter, Create(path, new FakeRateProvider()).GetCachedConversion("EUR", "USD")!.SourceName);
    }

    [Fact]
    public async Task GetConversion_ProviderHangs_StopsAtBudgetAndUsesCache()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        File.WriteAllText(path, V1Cache);
        var service = Create(path, new FakeRateProvider { HangUntilCancelled = true });
        service.NetworkBudget = TimeSpan.FromMilliseconds(100);

        var result = await service.GetConversionAsync("EUR", "USD").WaitAsync(TimeSpan.FromSeconds(10), Ct);

        Assert.Equal(RateSource.Cache, result!.Source);
        Assert.Equal(SyncStatus.Error, result.Status);
        Assert.Equal(1.1, result.Rates![0].Rate, precision: 10);
    }

    [Fact]
    public async Task Refresh_ProviderHangs_StopsAtBudgetAndKeepsCache()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        File.WriteAllText(path, V1Cache);
        var service = Create(path, new FakeRateProvider { HangUntilCancelled = true });
        service.NetworkBudget = TimeSpan.FromMilliseconds(100);

        var status = await service.ForceRefreshAsync(Ct).WaitAsync(TimeSpan.FromSeconds(10), Ct);

        Assert.Equal(SyncStatus.Error, status);
        Assert.Equal(V1Cache, File.ReadAllText(path));
    }

    [Fact]
    public void DefaultNetworkBudget_IsTenSeconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(10), CurrencyService.DefaultNetworkBudget);
    }

    [Fact]
    public async Task DemoMode_NeverWritesCacheFile()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        File.WriteAllText(path, V1Cache);
        var service = new CurrencyService(path, new DemoRateProvider(), () => true, DemoRateProvider.Clock);

        Assert.Equal(SyncStatus.Ok, await service.ForceRefreshAsync(Ct));

        Assert.Equal(V1Cache, File.ReadAllText(path)); // real cache untouched
        Assert.Equal(1.0969, service.GetCachedConversion("EUR", "USD")!.Rates![0].Rate, precision: 10); // in-memory demo
        Assert.Equal(RateSourceNames.Frankfurter, new DemoRateProvider().Name);
    }

    [Fact]
    public void GetCachedRates_ComputesCrossRatesFromCache()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        File.WriteAllText(path, V1Cache);
        var provider = new FakeRateProvider();
        var service = Create(path, provider);

        var rates = service.GetCachedRates("usd", ["EUR", "gbp", "USD", "JPY", "ZZZ", "1INCH", ""]);

        Assert.Equal(1 / 1.1, rates["EUR"], precision: 10);
        Assert.Equal(0.85 / 1.1, rates["GBP"], precision: 10);
        Assert.Equal(165 / 1.1, rates["jpy"], precision: 10);
        Assert.Equal(1.0, rates["USD"]);
        Assert.Equal(4, rates.Count);
        Assert.Empty(provider.Calls); // no network call
    }

    [Fact]
    public void GetCachedRates_BaseMissingFromCache_ReturnsOnlyIdentity()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        File.WriteAllText(path, V1Cache);
        var service = Create(path, new FakeRateProvider());

        var rates = service.GetCachedRates("CHF", ["CHF", "USD"]);

        Assert.Equal(1.0, Assert.Single(rates).Value);
    }

    [Fact]
    public void GetCachedRates_InvalidBase_ReturnsEmpty()
    {
        using var temp = new TempDirectory();
        string path = temp.File("rates_all.json");
        File.WriteAllText(path, V1Cache);

        Assert.Empty(Create(path, new FakeRateProvider()).GetCachedRates("1NCH", ["USD"]));
    }
}
