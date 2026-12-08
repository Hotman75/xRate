using System.Globalization;
using System.Net;
using xRate.Core.Helpers;
using xRate.Core.Rates;
using xRate.Core.Services;
using xRate.Core.Tests.TestUtilities;
using static xRate.Core.Tests.Rates.RateTestHelpers;

namespace xRate.Core.Tests.Rates;

/// <summary>
/// A rates date never reads later than the local date: on 2026-12-05 at 20:30 in Paris, Frankfurter v2 returns
/// rows dated 2026-12-06 (rates published in advance for the next day) and the footer showed "Rates from 12/6".
/// </summary>
public class RatesDateGuardTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>2026-12-05 20:30 in Paris (UTC+1).</summary>
    private static ZonedTimeProvider ParisEvening() =>
        new(new DateTimeOffset(2026, 12, 5, 19, 30, 0, TimeSpan.Zero), TimeSpan.FromHours(1));

    private static readonly DateOnly Dec5 = new(2026, 12, 5);
    private static readonly DateOnly Dec6 = new(2026, 12, 6);

    [Fact]
    public void Clamp_LaterDate_ReturnsToday()
    {
        Assert.Equal(Dec5, RatesDateGuard.Clamp(Dec6, Dec5));
        Assert.Equal(Dec5, RatesDateGuard.Clamp((DateOnly?)Dec6, Dec5));
    }

    [Fact]
    public void Clamp_EarlierOrNullDate_Unchanged()
    {
        var dec4 = new DateOnly(2026, 12, 4);
        Assert.Equal(dec4, RatesDateGuard.Clamp(dec4, Dec5));
        Assert.Equal(Dec5, RatesDateGuard.Clamp(Dec5, Dec5));
        Assert.Null(RatesDateGuard.Clamp(null, Dec5));
    }

    [Fact]
    public void ClampToToday_UsesTheLocalDateNotTheUtcDate()
    {
        // 2026-12-05 23:30 UTC = 2026-12-05 18:30 in New York: a fawazahmed0 file dated by the UTC day (12-06) is clamped.
        var newYork = new ZonedTimeProvider(new DateTimeOffset(2026, 12, 5, 23, 30, 0, TimeSpan.Zero), TimeSpan.FromHours(-5));
        Assert.Equal(Dec5, RatesDateGuard.ClampToToday(Dec6, newYork));
    }

    [Fact]
    public async Task Frankfurter_RowsDatedTomorrow_SnapshotDatedToday()
    {
        const string body = """
            [{"date":"2026-12-04","base":"EUR","quote":"AAVE","rate":0.014085},
             {"date":"2026-12-05","base":"EUR","quote":"BTC","rate":0.000022},
             {"date":"2026-12-06","base":"EUR","quote":"USD","rate":1.0822}]
            """;
        var handler = new RoutingHttpHandler().On(IsAllRates, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, body));

        var snapshot = await Frankfurter(handler, ParisEvening()).GetLatestAsync(Code("EUR"), null, Ct);

        Assert.NotNull(snapshot);
        Assert.Equal(Dec5, snapshot.RatesDate);
        Assert.Equal(1.0822, snapshot.Rates["USD"]); // the rate itself is kept
    }

    [Fact]
    public async Task Fawaz_FileDatedTomorrow_SnapshotDatedToday()
    {
        const string body = """{ "date": "2026-12-06", "eur": { "usd": 1.0822, "gbp": 0.86 } }""";
        var handler = new RoutingHttpHandler().On(IsFawazEur, _ => RoutingHttpHandler.Response(HttpStatusCode.OK, body));

        var snapshot = await Fawaz(handler, ParisEvening()).GetLatestAsync(Code("EUR"), null, Ct);

        Assert.NotNull(snapshot);
        Assert.Equal(Dec5, snapshot.RatesDate);
    }

    [Fact]
    public void CurrencyService_CacheAlreadyDatedTomorrow_ReadAsToday()
    {
        // Cache written by an earlier version (as found on disk: "RatesDate":"2026-12-06" at 20:30 on 12-05).
        using var temp = new TempDirectory();
        string cachePath = temp.File("rates_all.json");
        File.WriteAllText(cachePath, """{ "LastUpdate": "2026-12-05T20:30:57+01:00", "RatesDate": "2026-12-06", "Rates": { "EUR": 1, "USD": 1.0822 } }""");

        var service = new CurrencyService(cachePath, new FakeHttpHandler().CreateClient(), () => false, ParisEvening());

        Assert.Equal(Dec5, service.RatesDate);
        Assert.Equal(Dec5, service.GetCachedConversion("EUR", "USD")!.RatesDate);
    }

    [Fact]
    public void FormatRatesDate_DateAfterToday_ShowsToday()
    {
        var american = CultureInfo.GetCultureInfo("en-US");
        Assert.Equal("12/5", SyncStatusFormatter.FormatRatesDate(Dec6, Dec5, american));
    }
}
