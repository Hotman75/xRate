using xRate.Core.History;

namespace xRate.Core.Tests.History;

public class HistoryMergerTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Earlier = Now.AddDays(-1);

    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static HistorySection Existing() => new()
    {
        CoveredFrom = D(11, 20),
        CoveredTo = D(11, 29),
        FetchedAtUtc = Earlier,
        Points =
        [
            new HistoryPointDto { Date = D(11, 20), Rate = 1.0 },
            new HistoryPointDto { Date = D(11, 28), Rate = 1.1 }
        ]
    };

    [Fact]
    public void ContiguousTail_UnitesAndOverwritesRevisedValues()
    {
        var merged = HistoryMerger.Merge(Existing(), new FetchRange(D(11, 28), Today),
            [new RatePoint(D(11, 28), 1.15), new RatePoint(D(11, 29), 1.2)], Today, Now);

        Assert.Equal(D(11, 20), merged.CoveredFrom);
        Assert.Equal(Today, merged.CoveredTo);
        Assert.Equal(Now, merged.FetchedAtUtc);
        Assert.Equal([1.0, 1.15, 1.2], merged.Points.Select(p => p.Rate));
    }

    [Fact]
    public void HeadOnly_KeepsTailStamp()
    {
        var merged = HistoryMerger.Merge(Existing(), new FetchRange(D(11, 10), D(11, 19)),
            [new RatePoint(D(11, 10), 0.9)], Today, Now);

        Assert.Equal(D(11, 10), merged.CoveredFrom);
        Assert.Equal(D(11, 29), merged.CoveredTo);
        Assert.Equal(Earlier, merged.FetchedAtUtc);
        Assert.Equal(3, merged.Points.Count);
    }

    [Fact]
    public void DisjointRange_ReplacesOldRange()
    {
        var merged = HistoryMerger.Merge(Existing(), new FetchRange(D(12, 5), D(12, 10)),
            [new RatePoint(D(12, 6), 1.3)], new DateOnly(2026, 12, 10), Now);

        Assert.Equal(D(12, 5), merged.CoveredFrom);
        Assert.Equal(D(12, 10), merged.CoveredTo);
        Assert.Single(merged.Points);
    }

    [Fact]
    public void InvalidRates_AreIgnored()
    {
        var merged = HistoryMerger.Merge(null, new FetchRange(D(11, 28), Today),
            [new RatePoint(D(11, 28), double.NaN), new RatePoint(D(11, 29), -2), new RatePoint(Today, 1.2)], Today, Now);

        Assert.Equal([Today], merged.Points.Select(p => p.Date));
    }

    [Fact]
    public void Trim_DropsOldPoints_AndMovesCoveredStart()
    {
        var section = Existing();
        HistoryMerger.Trim(section, D(11, 25));

        Assert.Equal(D(11, 25), section.CoveredFrom);
        Assert.Equal([D(11, 28)], section.Points.Select(p => p.Date));
    }
}
