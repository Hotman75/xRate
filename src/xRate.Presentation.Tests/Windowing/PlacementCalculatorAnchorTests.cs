using xRate.Core.Settings;
using xRate.Presentation.Windowing;

namespace xRate.Presentation.Tests.Windowing;

public class PlacementCalculatorAnchorTests
{
    private static readonly ScreenRect Primary = new(0, 0, 1920, 1040);
    private static readonly ScreenRect Secondary = new(1920, 0, 2560, 1400);
    private static readonly WindowSizeSpec Compact = WindowSizeSpec.Compact;

    private static WindowPlacement P(int x, int y, int w, int h) => new() { X = x, Y = y, Width = w, Height = h };

    [Fact]
    public void CompactSpec_IsFixed300x140()
    {
        Assert.Equal(new WindowSizeSpec(300, 140, 300, 140), Compact);
    }

    [Fact]
    public void AnchoredDefault_TopRight_PlacedWithMargin()
    {
        var r = PlacementCalculator.AnchoredDefault(Primary, 1.0, Compact, PlacementAnchor.TopRight, 16);

        Assert.Equal(new ScreenRect(1920 - 16 - 300, 16, 300, 140), r);
    }

    [Fact]
    public void AnchoredDefault_TopRight_ScalesSizeAndMargin()
    {
        var r = PlacementCalculator.AnchoredDefault(Primary, 1.5, Compact, PlacementAnchor.TopRight, 16);

        Assert.Equal(new ScreenRect(1920 - 24 - 450, 24, 450, 210), r);
    }

    [Fact]
    public void AnchoredDefault_TopRight_RespectsWorkAreaOffset()
    {
        var area = new ScreenRect(1920, 40, 2560, 1360);

        var r = PlacementCalculator.AnchoredDefault(area, 1.0, Compact, PlacementAnchor.TopRight, 16);

        Assert.Equal(new ScreenRect(1920 + 2560 - 16 - 300, 56, 300, 140), r);
    }

    [Fact]
    public void AnchoredDefault_TopRight_MarginShrinksOnTinyWorkArea()
    {
        var tiny = new ScreenRect(0, 0, 310, 145);

        var r = PlacementCalculator.AnchoredDefault(tiny, 1.0, Compact, PlacementAnchor.TopRight, 16);

        Assert.Equal(new ScreenRect(5, 2, 300, 140), r);
    }

    [Fact]
    public void AnchoredDefault_Center_SameAsCenteredDefault()
    {
        Assert.Equal(
            PlacementCalculator.CenteredDefault(Primary, 1.25, Compact),
            PlacementCalculator.AnchoredDefault(Primary, 1.25, Compact, PlacementAnchor.Center));
    }

    [Fact]
    public void AnchoredDefault_EmptyWorkArea_SizeAtOrigin()
    {
        var r = PlacementCalculator.AnchoredDefault(default, 1.0, Compact, PlacementAnchor.TopRight);

        Assert.Equal(new ScreenRect(0, 0, 300, 140), r);
    }

    [Fact]
    public void Compute_Anchored_NoSaved_UsesAnchorOnPrimary()
    {
        var r = PlacementCalculator.Compute(null, [Primary, Secondary], Primary, 1.0, Compact, PlacementAnchor.TopRight);

        Assert.Equal(
            new ScreenRect(1920 - PlacementCalculator.DefaultMarginLogical - 300, PlacementCalculator.DefaultMarginLogical, 300, 140),
            r);
    }

    [Fact]
    public void Compute_Anchored_SavedVisible_Restored()
    {
        var r = PlacementCalculator.Compute(P(2200, 300, 300, 140), [Primary, Secondary], Primary, 1.0, Compact, PlacementAnchor.TopRight);

        Assert.Equal(new ScreenRect(2200, 300, 300, 140), r);
    }

    [Fact]
    public void Compute_Anchored_SavedOffScreen_FallsBackToAnchor()
    {
        var r = PlacementCalculator.Compute(P(9000, 300, 300, 140), [Primary], Primary, 1.0, Compact, PlacementAnchor.TopRight, 8);

        Assert.Equal(new ScreenRect(1920 - 8 - 300, 8, 300, 140), r);
    }

    [Fact]
    public void Restore_PartlyOffScreen_PulledInside()
    {
        var r = PlacementCalculator.Restore(P(1800, 1000, 300, 140), [Primary], 1.0, Compact);

        Assert.Equal(new ScreenRect(1620, 900, 300, 140), r);
    }

    [Fact]
    public void Restore_SizeBelowMinimum_ClampedToMinimum()
    {
        var r = PlacementCalculator.Restore(P(100, 100, 120, 60), [Primary], 2.0, Compact);

        Assert.Equal(new ScreenRect(100, 100, 600, 280), r);
    }

    [Fact]
    public void Restore_DisconnectedScreen_ReturnsNull()
    {
        Assert.Null(PlacementCalculator.Restore(P(9000, 100, 300, 140), [Primary], 1.0, Compact));
    }
}
