using xRate.Core.History;
using xRate.Core.Rates;

namespace xRate.Core.Tests.History;

public class HistoryFetchPlannerTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    private static HistorySection Section(DateOnly from, DateOnly to, DateTimeOffset fetchedAt, params DateOnly[] pointDates) => new()
    {
        CoveredFrom = from,
        CoveredTo = to,
        FetchedAtUtc = fetchedAt,
        Points = [.. pointDates.Select(d => new HistoryPointDto { Date = d, Rate = 1 })]
    };

    private static DateOnly D(int month, int day) => new(2026, month, day);

    [Fact]
    public void NoCache_RequestsWholeRange()
    {
        var plan = HistoryFetchPlanner.Plan(null, D(11, 23), Today, Now, Interval, SeriesGrouping.Day);
        Assert.Equal(new FetchRange(D(11, 23), Today), plan);
    }

    [Fact]
    public void CoveredAndFresh_RequestsNothing()
    {
        var section = Section(D(11, 20), Today, Now.AddMinutes(-10), D(11, 29));
        Assert.Null(HistoryFetchPlanner.Plan(section, D(11, 23), Today, Now, Interval, SeriesGrouping.Day));
    }

    [Fact]
    public void NewDay_RequestsFromDayAfterLastPoint()
    {
        var section = Section(D(11, 20), D(11, 29), Now.AddDays(-1), D(11, 28));
        var plan = HistoryFetchPlanner.Plan(section, D(11, 23), Today, Now, Interval, SeriesGrouping.Day);
        Assert.Equal(new FetchRange(D(11, 29), Today), plan);
    }

    [Fact]
    public void LastPointLaggingBehind_RecheckIsCapped()
    {
        // Currency without data since 11/01: only the last covered days are asked again.
        var section = Section(D(10, 1), D(11, 29), Now.AddDays(-1), D(11, 1));
        var plan = HistoryFetchPlanner.Plan(section, D(10, 30), Today, Now, Interval, SeriesGrouping.Day);
        Assert.Equal(new FetchRange(D(11, 27), Today), plan);
    }

    [Fact]
    public void SameDayAfterInterval_RefreshesTodayOnly()
    {
        var section = Section(D(11, 20), Today, Now.AddHours(-2), D(11, 29));
        var plan = HistoryFetchPlanner.Plan(section, D(11, 23), Today, Now, Interval, SeriesGrouping.Day);
        Assert.Equal(new FetchRange(Today, Today), plan);
    }

    [Fact]
    public void HeadMissingOnly_RequestsHeadOnly()
    {
        var section = Section(D(11, 22), Today, Now.AddMinutes(-5), D(11, 29));
        var plan = HistoryFetchPlanner.Plan(section, D(10, 30), Today, Now, Interval, SeriesGrouping.Day);
        Assert.Equal(new FetchRange(D(10, 30), D(11, 21)), plan);
    }

    [Fact]
    public void HeadAndTailMissing_RequestsWholeRange()
    {
        var section = Section(D(11, 22), D(11, 29), Now.AddDays(-1), D(11, 29));
        var plan = HistoryFetchPlanner.Plan(section, D(10, 30), Today, Now, Interval, SeriesGrouping.Day);
        Assert.Equal(new FetchRange(D(10, 30), Today), plan);
    }

    [Fact]
    public void Monthly_TailRestartsAtLastBucket()
    {
        var section = Section(new DateOnly(2021, 11, 29), D(11, 29), Now.AddDays(-1), D(10, 1), D(11, 1));
        var plan = HistoryFetchPlanner.Plan(section, new DateOnly(2021, 11, 30), Today, Now, Interval, SeriesGrouping.Month);
        Assert.Equal(new FetchRange(D(11, 1), Today), plan);
    }

    [Fact]
    public void Covers_RequiresStartAndFreshness()
    {
        var section = Section(D(11, 22), Today, Now.AddMinutes(-5));
        Assert.True(HistoryFetchPlanner.Covers(section, D(11, 22), Today, Now, Interval));
        Assert.False(HistoryFetchPlanner.Covers(section, D(11, 21), Today, Now, Interval));
        Assert.False(HistoryFetchPlanner.Covers(section, D(11, 22), Today, Now.AddHours(2), Interval));
        Assert.False(HistoryFetchPlanner.Covers(null, D(11, 22), Today, Now, Interval));
    }

    [Fact]
    public void FetchedInTheFutureBeyondTolerance_IsStale()
    {
        var future = Section(D(11, 20), Today, Now.AddHours(3), D(11, 29));
        var skewed = Section(D(11, 20), Today, Now.AddMinutes(2), D(11, 29));

        Assert.Equal(new FetchRange(Today, Today), HistoryFetchPlanner.Plan(future, D(11, 23), Today, Now, Interval, SeriesGrouping.Day));
        Assert.False(HistoryFetchPlanner.Covers(future, D(11, 20), Today, Now, Interval));

        Assert.Null(HistoryFetchPlanner.Plan(skewed, D(11, 23), Today, Now, Interval, SeriesGrouping.Day));
        Assert.True(HistoryFetchPlanner.Covers(skewed, D(11, 20), Today, Now, Interval));
    }
}
