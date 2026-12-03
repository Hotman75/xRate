using xRate.Core.History;
using xRate.Core.Parsing;

namespace xRate.Core.Tests.History;

/// <summary>Phase 11 §3.3 : fenêtre de zoom (×2 / ÷2 autour d'un point, plancher 7 jours, bornes 1999 et aujourd'hui).</summary>
public class ZoomWindowTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);
    private static readonly ZoomWindow June = new(new DateOnly(2026, 6, 1), new DateOnly(2026, 7, 1));

    private static DateOnly D(int month, int day) => new(2026, month, day);

    [Fact]
    public void ForRange_EndsToday_MaxStartsAtMinDate()
    {
        Assert.Equal(new ZoomWindow(HistoryRange.Month.From(Today), Today), ZoomWindow.ForRange(HistoryRange.Month, Today));

        var max = ZoomWindow.ForRange(HistoryRange.Max, Today);
        Assert.Equal(new ZoomWindow(QueryDateParser.MinDate, Today), max);
        Assert.False(max.CanZoomOut(Today));
        Assert.True(max.CanZoomIn);
    }

    [Fact]
    public void ZoomIn_WithoutAnchor_HalvesAroundCenter()
    {
        var zoomed = June.ZoomIn(null, Today);

        Assert.Equal(15, zoomed.Days);
        Assert.Equal(new ZoomWindow(D(6, 8), D(6, 23)), zoomed);
    }

    [Fact]
    public void ZoomIn_AnchorKeepsItsRelativePosition()
    {
        Assert.Equal(new ZoomWindow(D(6, 1), D(6, 16)), June.ZoomIn(D(6, 1), Today));
        Assert.Equal(new ZoomWindow(D(6, 16), D(7, 1)), June.ZoomIn(D(7, 1), Today));
        Assert.Equal(new ZoomWindow(D(6, 16), D(7, 1)), June.ZoomIn(D(9, 1), Today)); // ancre hors fenêtre : ramenée au bord
    }

    [Fact]
    public void ZoomIn_StopsAtSevenDays()
    {
        var week = new ZoomWindow(D(6, 1), D(6, 8));

        Assert.False(week.CanZoomIn);
        Assert.Equal(week, week.ZoomIn(null, Today));
        Assert.Equal(ZoomWindow.MinDays, new ZoomWindow(D(6, 1), D(6, 12)).ZoomIn(null, Today).Days);
    }

    [Fact]
    public void ZoomOut_DoublesAndStaysBeforeToday()
    {
        var lastTwoWeeks = new ZoomWindow(D(11, 16), Today);

        var zoomed = lastTwoWeeks.ZoomOut(null, Today);

        Assert.Equal(new ZoomWindow(D(11, 2), Today), zoomed);
    }

    [Fact]
    public void ZoomOut_StaysAfterMinDate()
    {
        var first = new ZoomWindow(QueryDateParser.MinDate, QueryDateParser.MinDate.AddDays(30));

        var zoomed = first.ZoomOut(null, Today);

        Assert.Equal(QueryDateParser.MinDate, zoomed.From);
        Assert.Equal(60, zoomed.Days);
    }

    [Fact]
    public void ZoomOut_RepeatedlyReachesWholeRange()
    {
        var window = June;
        for (int i = 0; i < 20 && window.CanZoomOut(Today); i++) window = window.ZoomOut(D(6, 10), Today);

        Assert.Equal(new ZoomWindow(QueryDateParser.MinDate, Today), window);
    }

    [Fact]
    public void Contains_BoundsIncluded()
    {
        Assert.True(June.Contains(June));
        Assert.True(June.Contains(new ZoomWindow(D(6, 10), D(6, 20))));
        Assert.False(June.Contains(new ZoomWindow(D(5, 31), D(6, 20))));
        Assert.False(June.Contains(new ZoomWindow(D(6, 10), D(7, 2))));
    }

    [Fact]
    public void ZoomOut_ThenZoomIn_AroundCenter_IsSymmetric()
    {
        // « - » puis « + » autour du centre : retour à la même fenêtre (×2 puis ÷2, sans dérive).
        var window = new ZoomWindow(D(6, 10), D(6, 30));

        Assert.Equal(window, window.ZoomOut(null, Today).ZoomIn(null, Today));
    }

    [Fact]
    public void Create_AnyOrder_WidenedToFloorAroundCenter()
    {
        Assert.Equal(new ZoomWindow(D(6, 6), D(6, 13)), ZoomWindow.Create(D(6, 10), D(6, 8), Today));
        Assert.Equal(new ZoomWindow(D(3, 1), D(4, 1)), ZoomWindow.Create(D(4, 1), D(3, 1), Today));
    }

    [Fact]
    public void Create_OutsideBounds_MovedInside()
    {
        var future = ZoomWindow.Create(D(12, 10), D(12, 31), Today);
        Assert.Equal(Today, future.To);
        Assert.Equal(21, future.Days);

        var ancient = ZoomWindow.Create(new DateOnly(1990, 1, 1), new DateOnly(1990, 3, 1), Today);
        Assert.Equal(QueryDateParser.MinDate, ancient.From);
    }

    [Fact]
    public void BadClock_BeforeMinDate_GivesFloorWindow()
    {
        var window = ZoomWindow.ForRange(HistoryRange.Week, new DateOnly(1999, 1, 5));

        Assert.Equal(new ZoomWindow(QueryDateParser.MinDate, QueryDateParser.MinDate.AddDays(ZoomWindow.MinDays)), window);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Scale_InvalidFactor_Throws(double factor) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => June.Scale(factor, null, Today));
}
