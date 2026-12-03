using xRate.Core.History;

namespace xRate.Core.Tests.History;

/// <summary>Phase 11 : ordre des paliers (segments, Ctrl+molette), voisins sans rebouclage, palier le plus proche.</summary>
public sealed class HistoryRangeLadderTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    [Fact]
    public void Steps_FromShortestToLongest()
    {
        Assert.Equal(
            [HistoryRange.Week, HistoryRange.Month, HistoryRange.ThreeMonths, HistoryRange.Year, HistoryRange.FiveYears, HistoryRange.Max],
            HistoryRangeLadder.Steps);
    }

    [Fact]
    public void Steps_ContainEveryValueOnce()
    {
        Assert.Equal(Enum.GetValues<HistoryRange>().Order(), HistoryRangeLadder.Steps.Order());
    }

    [Theory]
    [InlineData(HistoryRange.Week, HistoryRange.Month)]
    [InlineData(HistoryRange.Month, HistoryRange.ThreeMonths)]
    [InlineData(HistoryRange.ThreeMonths, HistoryRange.Year)]
    [InlineData(HistoryRange.Year, HistoryRange.FiveYears)]
    [InlineData(HistoryRange.FiveYears, HistoryRange.Max)]
    public void Next_And_Previous_AreInverse(HistoryRange shorter, HistoryRange longer)
    {
        Assert.Equal(longer, HistoryRangeLadder.Next(shorter));
        Assert.Equal(shorter, HistoryRangeLadder.Previous(longer));
    }

    [Fact]
    public void Ends_DoNotWrapAround()
    {
        Assert.Null(HistoryRangeLadder.Next(HistoryRange.Max));
        Assert.Null(HistoryRangeLadder.Previous(HistoryRange.Week));
    }

    [Fact]
    public void UnknownValue_HasNoNeighbor()
    {
        Assert.Equal(-1, HistoryRangeLadder.IndexOf((HistoryRange)42));
        Assert.Null(HistoryRangeLadder.Next((HistoryRange)42));
        Assert.Null(HistoryRangeLadder.Previous((HistoryRange)42));
    }

    [Theory]
    [InlineData(-3, HistoryRange.Week)]
    [InlineData(0, HistoryRange.Week)]
    [InlineData(1, HistoryRange.Week)]
    [InlineData(7, HistoryRange.Week)]
    [InlineData(10, HistoryRange.Week)]
    [InlineData(20, HistoryRange.Month)]
    [InlineData(31, HistoryRange.Month)]
    [InlineData(80, HistoryRange.ThreeMonths)]
    [InlineData(92, HistoryRange.ThreeMonths)]
    [InlineData(300, HistoryRange.Year)]
    [InlineData(365, HistoryRange.Year)]
    [InlineData(1500, HistoryRange.FiveYears)]
    [InlineData(1826, HistoryRange.FiveYears)]
    [InlineData(9000, HistoryRange.Max)]
    [InlineData(100000, HistoryRange.Max)]
    public void Nearest_PicksTheClosestLength(int days, HistoryRange expected)
    {
        Assert.Equal(expected, HistoryRangeLadder.Nearest(days, Today));
    }

    [Fact]
    public void Nearest_BetweenWeekAndMonth_IsLogarithmic()
    {
        // Geometric mean of 7 and 31 days ≈ 14.73: 14 is closer to 1W on a log scale, 15 closer to 1M.
        Assert.Equal(HistoryRange.Week, HistoryRangeLadder.Nearest(14, Today));
        Assert.Equal(HistoryRange.Month, HistoryRangeLadder.Nearest(15, Today));
    }

    [Fact]
    public void Nearest_FromDates_UsesTheWindowLength_InAnyOrder()
    {
        var from = new DateOnly(2026, 9, 1);
        var to = new DateOnly(2026, 11, 30);

        Assert.Equal(HistoryRange.ThreeMonths, HistoryRangeLadder.Nearest(from, to, Today));
        Assert.Equal(HistoryRange.ThreeMonths, HistoryRangeLadder.Nearest(to, from, Today));
    }
}
