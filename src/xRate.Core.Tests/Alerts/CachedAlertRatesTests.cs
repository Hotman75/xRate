using xRate.Core.Alerts;
using xRate.Core.Tests.TestUtilities;
using static xRate.Core.Tests.Alerts.AlertTestData;

namespace xRate.Core.Tests.Alerts;

public class CachedAlertRatesTests
{
    [Fact]
    public async Task From_ReturnsCachedRates_MissingQuoteAbsent()
    {
        var rates = new FakeRatesService();
        rates.Rates["EUR/USD"] = 1.0969;

        var fetched = await CachedAlertRates.From(rates)("EUR", ["USD", "ZZZ"], TestContext.Current.CancellationToken);

        Assert.NotNull(fetched);
        Assert.Equal(1.0969, fetched["USD"]);
        Assert.False(fetched.ContainsKey("ZZZ"));
    }

    [Fact]
    public async Task From_NothingCached_ReturnsNull()
    {
        var fetched = await CachedAlertRates.From(new FakeRatesService())("EUR", ["USD"], TestContext.Current.CancellationToken);

        Assert.Null(fetched);
    }

    [Fact]
    public async Task From_NeverRefreshes()
    {
        var rates = new FakeRatesService();

        await CachedAlertRates.From(rates)("EUR", ["USD"], TestContext.Current.CancellationToken);

        Assert.Equal(0, rates.ForceRefreshCount);
        Assert.Equal(1, rates.CachedRatesCalls);
    }

    [Fact]
    public async Task From_CanceledToken_Canceled()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CachedAlertRates.From(new FakeRatesService())("EUR", ["USD"], cts.Token));
    }

    [Fact]
    public void From_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => CachedAlertRates.From(null!));
    }

    [Fact]
    public async Task Checker_AlertOnCurrencyAbsentFromCache_IsLeftUntouched()
    {
        var rates = new FakeRatesService();
        rates.Rates["EUR/USD"] = 1.12;
        var present = Alert(threshold: 1.10, lastSide: AlertDirection.Below);
        var absent = Alert(quote: "XAU", threshold: 0.0004, lastSide: AlertDirection.Below);
        var store = new FakeAlertStore([present, absent]);
        var checker = new AlertChecker(store, CachedAlertRates.From(rates), new ManualTimeProvider(new DateTimeOffset(Now)));

        var hits = await checker.CheckWithRatesAsync(TestContext.Current.CancellationToken);

        var hit = Assert.Single(hits);
        Assert.Equal(present.Id, hit.Alert.Id);
        Assert.Equal(1.12, hit.Rate);
        Assert.Equal(absent, store.Alerts.Single(a => a.Id == absent.Id));
    }
}
