using xRate.Core.Alerts;
using xRate.Core.Tests.TestUtilities;
using static xRate.Core.Tests.Alerts.AlertTestData;

namespace xRate.Core.Tests.Alerts;

/// <summary><see cref="AlertChecker.CheckWithRatesAsync"/> (<see cref="IAlertChecker"/>): same check, rate returned with each hit.</summary>
public class AlertCheckerWithRatesTests
{
    private static readonly ManualTimeProvider Clock = new(new DateTimeOffset(Now));

    private static Func<string, IReadOnlyCollection<string>, CancellationToken, Task<IReadOnlyDictionary<string, double>?>> Fetch(
        Dictionary<string, double> rates) =>
        (@base, quotes, _) => Task.FromResult<IReadOnlyDictionary<string, double>?>(quotes
            .Where(q => rates.ContainsKey($"{@base}/{q}"))
            .ToDictionary(q => q, q => rates[$"{@base}/{q}"]));

    [Fact]
    public async Task Crossing_ReturnsAlertWithTriggeringRate()
    {
        var alert = Alert(threshold: 1.10, lastSide: AlertDirection.Below);
        var store = new FakeAlertStore([alert]);
        var checker = new AlertChecker(store, Fetch(new() { ["EUR/USD"] = 1.1234 }), Clock);

        var hits = await checker.CheckWithRatesAsync(TestContext.Current.CancellationToken);

        var hit = Assert.Single(hits);
        Assert.Equal(alert.Id, hit.Alert.Id);
        Assert.Equal(1.1234, hit.Rate);
        Assert.Equal(Now, hit.Alert.LastTriggeredUtc);
        Assert.Equal(hit.Alert, store.Alerts[0]);
    }

    [Fact]
    public async Task SeveralHits_EachKeepsItsOwnRate()
    {
        var eurUsd = Alert(threshold: 1.10, lastSide: AlertDirection.Below);
        var gbpJpy = Alert(@base: "GBP", quote: "JPY", direction: AlertDirection.Below, threshold: 190, lastSide: AlertDirection.Above);
        var store = new FakeAlertStore([eurUsd, gbpJpy]);
        var checker = new AlertChecker(store, Fetch(new() { ["EUR/USD"] = 1.12, ["GBP/JPY"] = 185.5 }), Clock);

        var hits = await checker.CheckWithRatesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, hits.Count);
        Assert.Equal(1.12, hits.Single(h => h.Alert.Id == eurUsd.Id).Rate);
        Assert.Equal(185.5, hits.Single(h => h.Alert.Id == gbpJpy.Id).Rate);
    }

    [Fact]
    public async Task NoCrossing_ReturnsEmpty()
    {
        var store = new FakeAlertStore([Alert(threshold: 1.10, lastSide: AlertDirection.Below)]);
        var checker = new AlertChecker(store, Fetch(new() { ["EUR/USD"] = 1.05 }), Clock);

        Assert.Empty(await checker.CheckWithRatesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task FetchThrows_ReturnsEmpty()
    {
        var store = new FakeAlertStore([Alert(threshold: 1.10, lastSide: AlertDirection.Below)]);
        var checker = new AlertChecker(store, (_, _, _) => throw new InvalidOperationException("offline"), Clock);

        Assert.Empty(await checker.CheckWithRatesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CheckAsync_ReturnsSameAlertsAsCheckWithRates()
    {
        var alert = Alert(threshold: 1.10, lastSide: AlertDirection.Below);
        var withRates = await new AlertChecker(new FakeAlertStore([alert]), Fetch(new() { ["EUR/USD"] = 1.12 }), Clock)
            .CheckWithRatesAsync(TestContext.Current.CancellationToken);
        var plain = await new AlertChecker(new FakeAlertStore([alert]), Fetch(new() { ["EUR/USD"] = 1.12 }), Clock)
            .CheckAsync(TestContext.Current.CancellationToken);

        Assert.Equal(withRates.Select(h => h.Alert), plain);
    }
}
