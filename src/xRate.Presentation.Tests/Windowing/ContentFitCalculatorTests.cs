using xRate.Presentation.Windowing;

namespace xRate.Presentation.Tests.Windowing;

public class ContentFitCalculatorTests
{
    private static readonly ScreenRect WorkArea = new(0, 0, 1920, 1040);
    private static readonly ScreenRect Window = new(700, 100, 440, 744);
    private const int Frame = 8;
    private const int Minimum = 400;

    // Fixed 220 + list 198 (3 rows) = 418; compact chart 92; preferred 300; minimum 252; expanded chart needs 600.
    private static ContentFitInput Content(
        ChartFitState chart = ChartFitState.Expanded,
        double list = 198,
        double fixedHeight = 220,
        double expandedMinimum = 600) =>
        new(fixedHeight, list, chart, ChartCompactHeight: 92, ChartPreferredHeight: 300, ChartMinimumHeight: 252, expandedMinimum);

    private static ContentFitResult Fit(ContentFitInput content, ScreenRect? window = null, ScreenRect? workArea = null,
        double scale = 1.0, int minimum = Minimum) =>
        ContentFitCalculator.Compute(content, window ?? Window, workArea ?? WorkArea, scale, Frame, minimum);

    [Fact]
    public void Expanded_TakesPreferredHeight_KeepsWidthAndTop()
    {
        var r = Fit(Content());

        Assert.Equal(new ScreenRect(700, 100, 440, 220 + 198 + 300 + Frame), r.Window);
        Assert.Equal(ChartFitMode.Preferred, r.ChartMode);
        Assert.False(r.ListScrolls);
    }

    [Fact]
    public void Collapsed_TakesCompactHeight()
    {
        var r = Fit(Content(ChartFitState.Collapsed));

        Assert.Equal(220 + 198 + 92 + Frame, r.Window.Height);
        Assert.Equal(ChartFitMode.Collapsed, r.ChartMode);
    }

    [Fact]
    public void Hidden_ListOnly_NotUnderMinimum()
    {
        var r = Fit(Content(ChartFitState.Hidden, list: 102));

        Assert.Equal(Minimum, r.Window.Height);
        Assert.Equal(ChartFitMode.Hidden, r.ChartMode);
    }

    [Fact]
    public void Hidden_TallerList_GrowsWithIt()
    {
        var r = Fit(Content(ChartFitState.Hidden, list: 54 + 10 * 48));

        Assert.Equal(220 + 534 + Frame, r.Window.Height);
    }

    [Fact]
    public void Expanded_SmallContent_KeepsExpandedMinimumClientHeight()
    {
        var r = Fit(Content(list: 50, fixedHeight: 200));

        Assert.Equal(600 + Frame, r.Window.Height);
        Assert.Equal(ChartFitMode.Preferred, r.ChartMode);
    }

    [Fact]
    public void BottomOutsideWorkArea_MovesUp()
    {
        var r = Fit(Content(), window: new ScreenRect(700, 600, 440, 300));

        Assert.Equal(1040 - r.Window.Height, r.Window.Y);
        Assert.Equal(ChartFitMode.Preferred, r.ChartMode);
    }

    [Fact]
    public void TopAboveWorkArea_PulledInside()
    {
        var r = Fit(Content(), window: new ScreenRect(700, -50, 440, 300));

        Assert.Equal(0, r.Window.Y);
    }

    [Fact]
    public void NotEnoughRoomForPreferred_ChartAtMinimum()
    {
        // 418 + 300 + 8 = 726 does not fit 700; 418 + 252 + 8 = 678 does.
        var r = Fit(Content(), workArea: new ScreenRect(0, 0, 1920, 700));

        Assert.Equal(678, r.Window.Height);
        Assert.Equal(ChartFitMode.Minimum, r.ChartMode);
        Assert.False(r.ListScrolls);
    }

    [Fact]
    public void NotEnoughRoomForMinimum_ChartKeptAtMinimum_WorkAreaHeight_Scrolls()
    {
        // The chart is never reduced to its header: the window takes the work area and the view scrolls.
        var r = Fit(Content(), workArea: new ScreenRect(0, 0, 1920, 600));

        Assert.Equal(600, r.Window.Height);
        Assert.Equal(ChartFitMode.Minimum, r.ChartMode);
        Assert.True(r.ListScrolls);
    }

    [Fact]
    public void ExpandedMinimumClientHeightTooTall_WorkAreaHeight_Scrolls()
    {
        // The minimum chart fits (418 + 252 = 670) but an expanded chart needs a 700 px client.
        var r = Fit(Content(expandedMinimum: 700), workArea: new ScreenRect(0, 0, 1920, 690));

        Assert.Equal(ChartFitMode.Minimum, r.ChartMode);
        Assert.Equal(690, r.Window.Height);
        Assert.True(r.ListScrolls);
    }

    [Fact]
    public void NothingFits_ListScrolls_WorkAreaHeight()
    {
        var workArea = new ScreenRect(0, 40, 1920, 500);
        var r = Fit(Content(list: 54 + 17 * 48), workArea: workArea);

        Assert.True(r.ListScrolls);
        Assert.Equal(ChartFitMode.Minimum, r.ChartMode);
        Assert.Equal(500, r.Window.Height);
        Assert.Equal(40, r.Window.Y);
    }

    [Fact]
    public void Collapsed_TooTall_ListScrolls()
    {
        var r = Fit(Content(ChartFitState.Collapsed, list: 2000));

        Assert.True(r.ListScrolls);
        Assert.Equal(ChartFitMode.Collapsed, r.ChartMode);
        Assert.Equal(1040, r.Window.Height);
        Assert.Equal(0, r.Window.Y);
    }

    [Fact]
    public void MinimumTallerThanWorkArea_WorkAreaWins()
    {
        var r = Fit(Content(ChartFitState.Hidden, list: 10), workArea: new ScreenRect(0, 0, 800, 350));

        Assert.Equal(350, r.Window.Height);
    }

    [Fact]
    public void Scale_ConvertsLogicalToPhysical_RoundedUp()
    {
        var r = Fit(Content(ChartFitState.Collapsed, list: 198.3), scale: 1.25, minimum: 0);

        // (220 + 198.3 + 92) × 1.25 = 637.875 → 638, + frame.
        Assert.Equal(638 + Frame, r.Window.Height);
    }

    [Fact]
    public void EmptyWorkArea_NoBound()
    {
        var r = Fit(Content(list: 5000), workArea: new ScreenRect());

        Assert.Equal(220 + 5000 + 300 + Frame, r.Window.Height);
        Assert.Equal(Window.Y, r.Window.Y);
        Assert.False(r.ListScrolls);
    }

    [Fact]
    public void InvalidInputs_TreatedAsZero()
    {
        var content = new ContentFitInput(double.NaN, -5, ChartFitState.Collapsed, double.PositiveInfinity, 0, 0);
        var r = ContentFitCalculator.Compute(content, Window, WorkArea, double.NaN, -3, 0);

        Assert.Equal(0, r.Window.Height);
    }

    [Theory]
    [InlineData(744, 744, false)]
    [InlineData(744, 745, false)]
    [InlineData(744, 746, true)]
    [InlineData(744, 700, true)]
    public void IsSignificantChange_IgnoresOnePixel(int current, int target, bool expected)
    {
        var a = new ScreenRect(0, 100, 440, current);
        var b = new ScreenRect(0, 100, 440, target);

        Assert.Equal(expected, ContentFitCalculator.IsSignificantChange(a, b));
    }

    [Fact]
    public void IsSignificantChange_TopMoved()
    {
        Assert.True(ContentFitCalculator.IsSignificantChange(new ScreenRect(0, 100, 440, 744), new ScreenRect(0, 50, 440, 744)));
    }

    [Fact]
    public void NullContent_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ContentFitCalculator.Compute(null!, Window, WorkArea, 1, 0, 0));
    }

    [Theory]
    [InlineData(450, 380, 380)] // short content (one currency): the minimum follows it, no empty space
    [InlineData(450, 600, 450)] // taller content: the window minimum stays
    [InlineData(450, 0, 450)]   // not fitted: the window minimum
    [InlineData(-5, 300, 0)]
    public void ContentMinimum_LowersToShortContent(int minimum, int fitted, int expected)
    {
        Assert.Equal(expected, ContentFitCalculator.ContentMinimum(minimum, fitted));
    }
}
