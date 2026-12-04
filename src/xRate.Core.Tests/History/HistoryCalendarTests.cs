using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.History;

/// <summary>A single "today" date (local) for the history, a bound tolerant of the UTC date.</summary>
public sealed class HistoryCalendarTests : IDisposable
{
    // 30 Nov 2026 22:00 UTC: already 1 Dec at UTC+10, still 30 Nov at UTC-5.
    private static readonly DateTimeOffset LateUtc = new(2026, 11, 30, 22, 0, 0, TimeSpan.Zero);
    // 1 Dec 2026 02:00 UTC: still 30 Nov at UTC-5.
    private static readonly DateTimeOffset EarlyUtc = new(2026, 12, 1, 2, 0, 0, TimeSpan.Zero);
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Today_IsTheLocalDate()
    {
        Assert.Equal(new DateOnly(2026, 12, 1), HistoryCalendar.Today(new ZonedTimeProvider(LateUtc, TimeSpan.FromHours(10))));
        Assert.Equal(new DateOnly(2026, 11, 30), HistoryCalendar.Today(new ZonedTimeProvider(EarlyUtc, TimeSpan.FromHours(-5))));
    }

    [Fact]
    public void LatestDate_IsTheLaterOfLocalAndUtc()
    {
        Assert.Equal(new DateOnly(2026, 12, 1), HistoryCalendar.LatestDate(new ZonedTimeProvider(LateUtc, TimeSpan.FromHours(10))));
        Assert.Equal(new DateOnly(2026, 12, 1), HistoryCalendar.LatestDate(new ZonedTimeProvider(EarlyUtc, TimeSpan.FromHours(-5))));
    }

    [Fact]
    public async Task RangeService_AcceptsTheUtcDate_WhileTheLocalDayIsBehind()
    {
        var provider = new FakeSeriesProvider();
        provider.SetData("USD", SeriesGrouping.Day, Enumerable.Range(0, 20).Select(i => new RatePoint(new DateOnly(2026, 11, 12).AddDays(i), 1 + i * 0.01)));
        var service = new HistoryRangeService(provider, new ZonedTimeProvider(EarlyUtc, TimeSpan.FromHours(-5)));

        var series = await service.GetRangeAsync(Eur, Usd, new DateOnly(2026, 11, 20), new DateOnly(2026, 12, 1), HistoryDetail.Chart, Ct);

        Assert.NotNull(series);
        Assert.Single(provider.Calls);
    }

    [Fact]
    public async Task RangeService_RejectsTheDayAfterBoth()
    {
        var provider = new FakeSeriesProvider();
        var service = new HistoryRangeService(provider, new ZonedTimeProvider(EarlyUtc, TimeSpan.FromHours(-5)));

        Assert.Null(await service.GetRangeAsync(Eur, Usd, new DateOnly(2026, 11, 20), new DateOnly(2026, 12, 2), HistoryDetail.Chart, Ct));
        Assert.Empty(provider.Calls);
    }

    [Fact]
    public async Task HistoryService_FixedRangeEndsOnTheLocalDate()
    {
        var provider = new FakeSeriesProvider();
        var service = new HistoryService(provider, new HistoryStore(_temp.File("history")), new ZonedTimeProvider(LateUtc, TimeSpan.FromHours(10)));

        await service.GetSeriesAsync(Eur, Usd, HistoryRange.Week, Ct);

        var call = Assert.Single(provider.Calls);
        Assert.Equal(new DateOnly(2026, 12, 1), call.To);
        Assert.Equal(HistoryRange.Week.From(new DateOnly(2026, 12, 1)), call.From);
    }
}
