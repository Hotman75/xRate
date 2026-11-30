using xRate.Core.Settings;
using xRate.Presentation.Windowing;

namespace xRate.Presentation.Tests.Windowing;

public class PlacementCalculatorTests
{
    private static readonly ScreenRect Primary = new(0, 0, 1920, 1040);
    private static readonly ScreenRect Secondary = new(1920, 0, 2560, 1400);
    private static readonly WindowSizeSpec Spec = WindowSizeSpec.Main;

    private static WindowPlacement P(int x, int y, int w, int h) => new() { X = x, Y = y, Width = w, Height = h };

    [Fact]
    public void Compute_NoSavedPlacement_CentersDefaultOnPrimary()
    {
        var r = PlacementCalculator.Compute(null, [Primary, Secondary], Primary, 1.0, Spec);

        Assert.Equal(new ScreenRect((1920 - 440) / 2, (1040 - 744) / 2, 440, 744), r);
    }

    [Fact]
    public void Compute_NoSavedPlacement_ScalesDefaultSize()
    {
        var r = PlacementCalculator.Compute(null, [Primary], Primary, 1.5, Spec);

        Assert.Equal(660, r.Width);
        Assert.Equal(1040, r.Height); // 1116 borné à la hauteur de la zone de travail
        Assert.Equal(0, r.Y);
        Assert.Equal((1920 - 660) / 2, r.X);
    }

    [Fact]
    public void Compute_SavedFullyVisible_RestoredUnchanged()
    {
        var r = PlacementCalculator.Compute(P(100, 50, 500, 800), [Primary, Secondary], Primary, 1.0, Spec);

        Assert.Equal(new ScreenRect(100, 50, 500, 800), r);
    }

    [Fact]
    public void Compute_SavedOnSecondaryScreen_RestoredThere()
    {
        var r = PlacementCalculator.Compute(P(2500, 200, 600, 900), [Primary, Secondary], Primary, 1.0, Spec);

        Assert.Equal(new ScreenRect(2500, 200, 600, 900), r);
    }

    [Fact]
    public void Compute_SavedOnDisconnectedScreen_FallsBackToDefault()
    {
        var r = PlacementCalculator.Compute(P(5000, 200, 600, 900), [Primary], Primary, 1.0, Spec);

        Assert.Equal(PlacementCalculator.CenteredDefault(Primary, 1.0, Spec), r);
    }

    [Fact]
    public void Compute_SavedPartlyOffScreen_PulledInside()
    {
        var r = PlacementCalculator.Compute(P(1700, 900, 440, 744), [Primary], Primary, 1.0, Spec);

        Assert.Equal(new ScreenRect(1920 - 440, 1040 - 744, 440, 744), r);
    }

    [Fact]
    public void Compute_SavedNegativeOrigin_PulledInside()
    {
        var r = PlacementCalculator.Compute(P(-200, -30, 440, 744), [Primary], Primary, 1.0, Spec);

        Assert.Equal(new ScreenRect(0, 0, 440, 744), r);
    }

    [Fact]
    public void Compute_SavedSmallerThanMinimum_GrownToMinimum()
    {
        var r = PlacementCalculator.Compute(P(100, 100, 200, 300), [Primary], Primary, 1.0, Spec);

        Assert.Equal(380, r.Width);
        Assert.Equal(500, r.Height);
    }

    [Fact]
    public void Compute_SavedSmallerThanScaledMinimum_GrownToScaledMinimum()
    {
        var r = PlacementCalculator.Compute(P(100, 100, 400, 600), [Secondary, Primary], Primary, 2.0, Spec);

        Assert.Equal(760, r.Width);
        Assert.Equal(1000, r.Height);
    }

    [Fact]
    public void Compute_SavedLargerThanScreen_ShrunkToWorkArea()
    {
        var r = PlacementCalculator.Compute(P(10, 10, 3000, 2000), [Primary], Primary, 1.0, Spec);

        Assert.Equal(Primary, r);
    }

    [Fact]
    public void Compute_SavedSpanningScreens_UsesScreenWithLargestOverlap()
    {
        // 100 px sur le principal, 500 px sur le secondaire.
        var r = PlacementCalculator.Compute(P(1820, 100, 600, 800), [Primary, Secondary], Primary, 1.0, Spec);

        Assert.Equal(new ScreenRect(1920, 100, 600, 800), r);
    }

    [Theory]
    [InlineData(0, 800)]
    [InlineData(500, 0)]
    [InlineData(-10, 800)]
    public void Compute_SavedEmptySize_FallsBackToDefault(int width, int height)
    {
        var r = PlacementCalculator.Compute(P(100, 100, width, height), [Primary], Primary, 1.0, Spec);

        Assert.Equal(PlacementCalculator.CenteredDefault(Primary, 1.0, Spec), r);
    }

    [Fact]
    public void Compute_NoWorkAreas_FallsBackToDefault()
    {
        var r = PlacementCalculator.Compute(P(100, 100, 500, 800), [], Primary, 1.0, Spec);

        Assert.Equal(PlacementCalculator.CenteredDefault(Primary, 1.0, Spec), r);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    public void Compute_InvalidScale_TreatedAsOne(double scale)
    {
        var r = PlacementCalculator.Compute(null, [Primary], Primary, scale, Spec);

        Assert.Equal(440, r.Width);
        Assert.Equal(744, r.Height);
    }

    [Fact]
    public void CenteredDefault_EmptyWorkArea_ReturnsOriginWithScaledSize()
    {
        var r = PlacementCalculator.CenteredDefault(default, 1.25, Spec);

        Assert.Equal(new ScreenRect(0, 0, 550, 930), r);
    }

    [Fact]
    public void CenteredDefault_OffsetWorkArea_CentersWithinIt()
    {
        var area = new ScreenRect(-1600, 100, 1600, 900);

        var r = PlacementCalculator.CenteredDefault(area, 1.0, Spec);

        Assert.Equal(new ScreenRect(-1600 + (1600 - 440) / 2, 100 + (900 - 744) / 2, 440, 744), r);
    }

    [Fact]
    public void MinimumSize_Scales()
    {
        Assert.Equal((380, 500), PlacementCalculator.MinimumSize(1.0, Spec));
        Assert.Equal((475, 625), PlacementCalculator.MinimumSize(1.25, Spec));
    }

    [Fact]
    public void ScreenRect_PlacementRoundTrip()
    {
        var rect = new ScreenRect(-5, 7, 300, 400);

        var back = ScreenRect.FromPlacement(rect.ToPlacement());

        Assert.Equal(rect, back);
    }

    [Fact]
    public void ScreenRect_IntersectionArea()
    {
        var a = new ScreenRect(0, 0, 100, 100);

        Assert.Equal(2500, a.IntersectionArea(new ScreenRect(50, 50, 100, 100)));
        Assert.Equal(0, a.IntersectionArea(new ScreenRect(100, 0, 100, 100)));
    }
}
