using xRate.Core.History;
using xRate.Presentation.Palette.History;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>
/// Load order of the extension History page (Year then the short ranges from the
/// cache; Max then FiveYears in parallel), instead of six simultaneous requests.
/// </summary>
public class HistoryLoadPlanTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    [Fact]
    public void PageRanges_YearThenShort_AndMaxThenFiveYears()
    {
        HistoryLoadPlan plan = HistoryLoadPlan.Of(HistoryRowComposer.Ranges(Today));

        Assert.Equal([HistoryRange.Year, HistoryRange.Week, HistoryRange.Month, HistoryRange.ThreeMonths], plan.YearChain);
        Assert.Equal([HistoryRange.Max, HistoryRange.FiveYears], plan.LongChain);
        Assert.Equal(HistoryRowComposer.Ranges(Today).Count, plan.Count);
    }

    [Fact]
    public void EveryRange_IsLoadedOnce()
    {
        HistoryLoadPlan plan = HistoryLoadPlan.Of([HistoryRange.Week, HistoryRange.Year, HistoryRange.Week, HistoryRange.Max]);

        Assert.Equal([HistoryRange.Year, HistoryRange.Week], plan.YearChain);
        Assert.Equal([HistoryRange.Max], plan.LongChain);
    }

    [Fact]
    public void WithoutYear_OneChainInTheGivenOrder()
    {
        HistoryLoadPlan plan = HistoryLoadPlan.Of([HistoryRange.Week, HistoryRange.Month]);

        Assert.Equal([HistoryRange.Week, HistoryRange.Month], plan.YearChain);
        Assert.Empty(plan.LongChain);
    }

    [Fact]
    public void NoRange_NothingToLoad()
    {
        Assert.Equal(0, HistoryLoadPlan.Of([]).Count);
    }
}
