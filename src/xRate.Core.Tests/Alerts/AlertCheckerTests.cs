using xRate.Core.Alerts;
using xRate.Core.Tests.TestUtilities;
using static xRate.Core.Tests.Alerts.AlertTestData;

namespace xRate.Core.Tests.Alerts;

public class AlertCheckerTests
{
    private static readonly ManualTimeProvider Clock = new(new DateTimeOffset(Now));

    /// <summary>Provider returning fixed rates per "BASE/QUOTE" and recording its calls.</summary>
    private sealed class FakeRates(Dictionary<string, double> rates)
    {
        public List<(string Base, string[] Quotes)> Calls { get; } = [];

        public Task<IReadOnlyDictionary<string, double>?> FetchAsync(
            string @base, IReadOnlyCollection<string> quotes, CancellationToken ct)
        {
            Calls.Add((@base, quotes.ToArray()));
            var result = quotes
                .Where(q => rates.ContainsKey($"{@base}/{q}"))
                .ToDictionary(q => q, q => rates[$"{@base}/{q}"]);
            return Task.FromResult<IReadOnlyDictionary<string, double>?>(result);
        }
    }

    [Fact]
    public async Task Crossing_ReturnsTriggeredAlertAndSavesIt()
    {
        using var temp = new TempDirectory();
        var store = new AlertStore(temp.File("alerts.json"), UniqueLockName());
        var ct = TestContext.Current.CancellationToken;
        var alert = Alert(threshold: 1.10, lastSide: AlertDirection.Below);
        await store.SaveAsync([alert], ct);
        var rates = new FakeRates(new() { ["EUR/USD"] = 1.12 });

        var triggered = await new AlertChecker(store, rates.FetchAsync, Clock).CheckAsync(ct);

        var hit = Assert.Single(triggered);
        Assert.Equal(alert.Id, hit.Id);
        Assert.Equal(Now, hit.LastTriggeredUtc);
        var saved = Assert.Single(await store.LoadAsync(ct));
        Assert.Equal(hit, saved);
    }

    [Fact]
    public async Task SecondCheck_SameSide_DoesNotTriggerAgain()
    {
        using var temp = new TempDirectory();
        var store = new AlertStore(temp.File("alerts.json"), UniqueLockName());
        var ct = TestContext.Current.CancellationToken;
        await store.SaveAsync([Alert(threshold: 1.10, lastSide: AlertDirection.Below)], ct);
        var clock = new ManualTimeProvider(new DateTimeOffset(Now));
        var checker = new AlertChecker(store, new FakeRates(new() { ["EUR/USD"] = 1.12 }).FetchAsync, clock);

        var first = await checker.CheckAsync(ct);
        clock.Advance(TimeSpan.FromHours(5));
        var second = await checker.CheckAsync(ct);

        Assert.Single(first);
        Assert.Empty(second);
    }

    [Fact]
    public async Task FirstCheck_InitializesSideAndSaves_WithoutTrigger()
    {
        var store = new FakeAlertStore([Alert(threshold: 1.10)]);
        var checker = new AlertChecker(store, new FakeRates(new() { ["EUR/USD"] = 1.20 }).FetchAsync, Clock);

        var triggered = await checker.CheckAsync(TestContext.Current.CancellationToken);

        Assert.Empty(triggered);
        Assert.Equal(1, store.SaveCount);
        Assert.Equal(AlertDirection.Above, store.Alerts[0].LastSide);
    }

    [Fact]
    public async Task OneCallPerBase_WithDistinctQuotes()
    {
        var store = new FakeAlertStore([
            Alert("EUR", "USD"), Alert("EUR", "USD", AlertDirection.Below), Alert("EUR", "JPY"), Alert("GBP", "USD")]);
        var rates = new FakeRates(new() { ["EUR/USD"] = 1.1, ["EUR/JPY"] = 160, ["GBP/USD"] = 1.3 });

        await new AlertChecker(store, rates.FetchAsync, Clock).CheckAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, rates.Calls.Count);
        Assert.Equal(["USD", "JPY"], rates.Calls.Single(c => c.Base == "EUR").Quotes);
        Assert.Equal(["USD"], rates.Calls.Single(c => c.Base == "GBP").Quotes);
    }

    [Fact]
    public async Task NoActiveAlert_DoesNotFetchNorSave()
    {
        var store = new FakeAlertStore([Alert(isEnabled: false)]);
        var rates = new FakeRates([]);

        var triggered = await new AlertChecker(store, rates.FetchAsync, Clock).CheckAsync(TestContext.Current.CancellationToken);

        Assert.Empty(triggered);
        Assert.Empty(rates.Calls);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public async Task NothingChanged_DoesNotSave()
    {
        var store = new FakeAlertStore([Alert(threshold: 1.10, lastSide: AlertDirection.Above)]);

        await new AlertChecker(store, new FakeRates(new() { ["EUR/USD"] = 1.2 }).FetchAsync, Clock)
            .CheckAsync(TestContext.Current.CancellationToken);

        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public async Task MissingOrInvalidRate_LeavesAlertUntouched()
    {
        var withoutRate = Alert("EUR", "CHF", lastSide: AlertDirection.Below, threshold: 0.9);
        var invalidRate = Alert("EUR", "USD", lastSide: AlertDirection.Below, threshold: 1.1);
        var store = new FakeAlertStore([withoutRate, invalidRate]);

        var triggered = await new AlertChecker(store, new FakeRates(new() { ["EUR/USD"] = double.NaN }).FetchAsync, Clock)
            .CheckAsync(TestContext.Current.CancellationToken);

        Assert.Empty(triggered);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public async Task ProviderThrowsForOneBase_OtherBasesStillChecked()
    {
        var store = new FakeAlertStore([
            Alert("EUR", "USD", threshold: 1.1, lastSide: AlertDirection.Below),
            Alert("GBP", "USD", threshold: 1.2, lastSide: AlertDirection.Below)]);

        Task<IReadOnlyDictionary<string, double>?> Fetch(string @base, IReadOnlyCollection<string> quotes, CancellationToken ct) =>
            @base == "EUR"
                ? throw new HttpRequestException("offline")
                : Task.FromResult<IReadOnlyDictionary<string, double>?>(new Dictionary<string, double> { ["usd"] = 1.3 });

        var triggered = await new AlertChecker(store, Fetch, Clock).CheckAsync(TestContext.Current.CancellationToken);

        Assert.Equal("GBP", Assert.Single(triggered).Base);
    }

    [Fact]
    public async Task ProviderReturnsNull_ReturnsEmpty()
    {
        var store = new FakeAlertStore([Alert(lastSide: AlertDirection.Below)]);

        var triggered = await new AlertChecker(store,
                (_, _, _) => Task.FromResult<IReadOnlyDictionary<string, double>?>(null), Clock)
            .CheckAsync(TestContext.Current.CancellationToken);

        Assert.Empty(triggered);
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public async Task EditByOtherProcessBeforeLock_IsKept()
    {
        var original = Alert(threshold: 1.10, lastSide: AlertDirection.Below);
        var added = Alert("EUR", "GBP", threshold: 0.8);
        var store = new FakeAlertStore([original]);
        store.OnLockAcquired = () => store.Alerts = [original, added];

        var triggered = await new AlertChecker(store, new FakeRates(new() { ["EUR/USD"] = 1.2 }).FetchAsync, Clock)
            .CheckAsync(TestContext.Current.CancellationToken);

        Assert.Single(triggered);
        Assert.Equal(2, store.Alerts.Count);
        Assert.Equal(added, store.Alerts[1]);
    }

    [Fact]
    public async Task AlertDeletedBeforeLock_IsNotTriggered()
    {
        var store = new FakeAlertStore([Alert(threshold: 1.10, lastSide: AlertDirection.Below)]);
        store.OnLockAcquired = () => store.Alerts = [];

        var triggered = await new AlertChecker(store, new FakeRates(new() { ["EUR/USD"] = 1.2 }).FetchAsync, Clock)
            .CheckAsync(TestContext.Current.CancellationToken);

        Assert.Empty(triggered);
    }

    [Fact]
    public async Task Failures_NeverThrow()
    {
        var rates = new FakeRates(new() { ["EUR/USD"] = 1.2 });
        var alert = Alert(threshold: 1.10, lastSide: AlertDirection.Below);
        var ct = TestContext.Current.CancellationToken;

        var loadFails = new FakeAlertStore([alert]) { LoadError = new IOException() };
        var saveFails = new FakeAlertStore([alert]) { SaveError = new IOException() };
        var lockTimesOut = new FakeAlertStore([alert]) { LockError = new TimeoutException() };

        Assert.Empty(await new AlertChecker(loadFails, rates.FetchAsync, Clock).CheckAsync(ct));
        Assert.Empty(await new AlertChecker(saveFails, rates.FetchAsync, Clock).CheckAsync(ct));
        Assert.Empty(await new AlertChecker(lockTimesOut, rates.FetchAsync, Clock).CheckAsync(ct));
    }

    [Fact]
    public async Task Canceled_ReturnsEmptyWithoutThrowing()
    {
        var store = new FakeAlertStore([Alert(lastSide: AlertDirection.Below)]);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        Task<IReadOnlyDictionary<string, double>?> Fetch(string b, IReadOnlyCollection<string> q, CancellationToken ct) =>
            Task.FromCanceled<IReadOnlyDictionary<string, double>?>(ct);

        Assert.Empty(await new AlertChecker(store, Fetch, Clock).CheckAsync(cts.Token));
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public async Task CorruptedFile_ReturnsEmpty()
    {
        using var temp = new TempDirectory();
        await File.WriteAllTextAsync(temp.File("alerts.json"), "{oops", TestContext.Current.CancellationToken);
        var store = new AlertStore(temp.File("alerts.json"), UniqueLockName());
        var rates = new FakeRates([]);

        var triggered = await new AlertChecker(store, rates.FetchAsync, Clock).CheckAsync(TestContext.Current.CancellationToken);

        Assert.Empty(triggered);
        Assert.Empty(rates.Calls);
    }
}
