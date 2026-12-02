using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Parsing;
using xRate.Core.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.History;

/// <summary>Phase 7b, T5 : taux à une date passée (fenêtre de 10 jours, LRU, requêtes partagées).</summary>
public class HistoricalRateServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly FakeSeriesProvider _provider = new();
    private readonly HistoricalRateService _service;

    public HistoricalRateServiceTests()
    {
        _service = new HistoricalRateService(_provider, new ManualTimeProvider(Now));
        // Thursday 2024-02-29 and Friday 2024-03-01, nothing on the weekend.
        _provider.SetData("USD", SeriesGrouping.Day,
        [
            new RatePoint(new DateOnly(2024, 2, 28), 1.08),
            new RatePoint(new DateOnly(2024, 2, 29), 1.0838),
            new RatePoint(new DateOnly(2024, 3, 1), 1.0845),
            new RatePoint(new DateOnly(2024, 3, 4), 1.0850),
        ]);
    }

    [Fact]
    public void Constants()
    {
        Assert.Equal(10, HistoricalRateService.WindowDays);
        Assert.Equal(256, HistoricalRateService.CacheCapacity);
    }

    [Fact]
    public async Task PublishedDay_GivesItsRate()
    {
        var rate = await _service.GetRateAsync(Eur, Usd, new DateOnly(2024, 2, 29), Ct);

        Assert.Equal(new HistoricalRate(new DateOnly(2024, 2, 29), new DateOnly(2024, 2, 29), 1.0838), rate);
        Assert.False(rate!.IsEarlier);
        var call = Assert.Single(_provider.Calls);
        Assert.Equal(new DateOnly(2024, 2, 19), call.From);
        Assert.Equal(new DateOnly(2024, 2, 29), call.To);
        Assert.Equal(SeriesGrouping.Day, call.Grouping);
    }

    [Fact]
    public async Task Weekend_GivesTheFridayRate()
    {
        var rate = await _service.GetRateAsync(Eur, Usd, new DateOnly(2024, 3, 3), Ct);

        Assert.NotNull(rate);
        Assert.Equal(new DateOnly(2024, 3, 3), rate.Requested);
        Assert.Equal(new DateOnly(2024, 3, 1), rate.Effective);
        Assert.Equal(1.0845, rate.Rate);
        Assert.True(rate.IsEarlier);
    }

    [Fact]
    public async Task NoRateWithinTheWindow_GivesNull_NeverAnotherRate()
    {
        // Last point (2024-03-04) is 11 days before: out of the window; the carry point served by the provider is ignored.
        Assert.Null(await _service.GetRateAsync(Eur, Usd, new DateOnly(2024, 3, 15), Ct));
        Assert.NotNull(await _service.GetRateAsync(Eur, Usd, new DateOnly(2024, 3, 14), Ct));
    }

    [Fact]
    public async Task OutOfRangeDates_GiveNull_WithoutCall()
    {
        Assert.Null(await _service.GetRateAsync(Eur, Usd, QueryDateParser.MinDate.AddDays(-1), Ct));
        Assert.Null(await _service.GetRateAsync(Eur, Usd, new DateOnly(2026, 12, 2), Ct));
        Assert.Null(await _service.GetRateAsync(default, Usd, new DateOnly(2024, 3, 1), Ct));
        Assert.Empty(_provider.Calls);
    }

    [Fact]
    public async Task SameCurrency_IsOne_WithoutCall()
    {
        var rate = await _service.GetRateAsync(Eur, Eur, new DateOnly(2024, 3, 1), Ct);

        Assert.Equal(1, rate?.Rate);
        Assert.Empty(_provider.Calls);
    }

    [Fact]
    public async Task Cache_AvoidsASecondCall_AndServesTryGetCached()
    {
        var date = new DateOnly(2024, 3, 1);
        Assert.Null(_service.TryGetCached(Eur, Usd, date));

        var first = await _service.GetRateAsync(Eur, Usd, date, Ct);
        var second = await _service.GetRateAsync(Eur, Usd, date, Ct);

        Assert.Equal(first, second);
        Assert.Single(_provider.Calls);
        Assert.Equal(first, _service.TryGetCached(Eur, Usd, date));
        Assert.Equal(1, _service.CachedCount);
    }

    [Fact]
    public async Task OldMissingRate_IsCachedAsMissing()
    {
        var date = new DateOnly(2024, 3, 20);
        Assert.Null(await _service.GetRateAsync(Eur, Usd, date, Ct));
        Assert.Null(await _service.GetRateAsync(Eur, Usd, date, Ct));
        Assert.Single(_provider.Calls);
    }

    [Fact]
    public async Task ConcurrentRequests_ShareOneCall()
    {
        var gate = new TaskCompletionSource();
        _provider.Gate = gate.Task;
        var date = new DateOnly(2024, 3, 1);

        var a = _service.GetRateAsync(Eur, Usd, date, Ct);
        var b = _service.GetRateAsync(Eur, Usd, date, Ct);
        await WaitForCallsAsync(1);
        gate.SetResult();

        Assert.Equal(await a, await b);
        Assert.Single(_provider.Calls);
    }

    [Fact]
    public async Task Offline_GivesNull_AndIsRetried()
    {
        var date = new DateOnly(2024, 3, 1);
        _provider.Offline = true;
        Assert.Null(await _service.GetRateAsync(Eur, Usd, date, Ct));

        _provider.Offline = false;
        Assert.Equal(1.0845, (await _service.GetRateAsync(Eur, Usd, date, Ct))?.Rate);
        Assert.Equal(2, _provider.Calls.Count);
    }

    [Fact]
    public async Task ThrowingProvider_GivesNull()
    {
        _provider.Throws = true;
        Assert.Null(await _service.GetRateAsync(Eur, Usd, new DateOnly(2024, 3, 1), Ct));
    }

    [Fact]
    public async Task Cancellation_ThrowsOperationCanceled()
    {
        var gate = new TaskCompletionSource();
        _provider.Gate = gate.Task;
        using var cts = new CancellationTokenSource();

        var pending = _service.GetRateAsync(Eur, Usd, new DateOnly(2024, 3, 1), cts.Token);
        await WaitForCallsAsync(1);
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        gate.SetResult();
    }

    [Fact]
    public void LastOnOrBefore_SkipsInvalidAndLaterPoints()
    {
        var date = new DateOnly(2024, 3, 3);
        var rate = HistoricalRateService.LastOnOrBefore(
        [
            new RatePoint(new DateOnly(2024, 2, 29), 1.08),
            new RatePoint(new DateOnly(2024, 3, 1), double.NaN),
            new RatePoint(new DateOnly(2024, 3, 4), 1.09),
        ], date);

        Assert.Equal(new DateOnly(2024, 2, 29), rate?.Effective);
        Assert.Null(HistoricalRateService.LastOnOrBefore(null, date));
        Assert.Null(HistoricalRateService.LastOnOrBefore([], date));
    }

    private async Task WaitForCallsAsync(int count)
    {
        for (int i = 0; i < 200 && _provider.Calls.Count < count; i++) await Task.Delay(10, Ct);
        Assert.Equal(count, _provider.Calls.Count);
    }
}
