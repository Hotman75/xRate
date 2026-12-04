using xRate.Presentation.Windowing;

namespace xRate.Presentation.Tests.Windowing;

public class DialogFitCalculatorTests
{
    private static readonly ScreenRect WorkArea = new(0, 0, 1920, 1040);
    private static readonly ScreenRect Window = new(700, 100, 440, 494);
    private const int Frame = 8;

    [Fact]
    public void RequiredClientHeight_AddsMarginAboveAndBelow()
    {
        Assert.Equal(560 + 2 * 40, DialogFitCalculator.RequiredClientHeight(560, 40));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void RequiredClientHeight_UnknownDialog_IsZero(double dialog)
    {
        Assert.Equal(0, DialogFitCalculator.RequiredClientHeight(dialog, 40));
    }

    [Fact]
    public void RequiredClientHeight_NegativeMargin_Ignored()
    {
        Assert.Equal(500, DialogFitCalculator.RequiredClientHeight(500, -10));
    }

    [Fact]
    public void ContentMaxHeight_LargeClient_KeepsDesignMaximum()
    {
        Assert.Equal(520, DialogFitCalculator.ContentMaxHeight(1000, 50, 12, 520));
    }

    [Fact]
    public void ContentMaxHeight_SmallClient_SubtractsChromeAndMargins()
    {
        Assert.Equal(486 - 50 - 24, DialogFitCalculator.ContentMaxHeight(486, 50, 12, 520));
    }

    [Fact]
    public void ContentMaxHeight_TinyClient_NeverUnderMinimum()
    {
        Assert.Equal(DialogFitCalculator.MinimumContentHeight, DialogFitCalculator.ContentMaxHeight(100, 50, 12, 520));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(double.NaN)]
    public void ContentMaxHeight_UnknownClient_IsDesignMaximum(double client)
    {
        Assert.Equal(520, DialogFitCalculator.ContentMaxHeight(client, 50, 12, 520));
    }

    [Fact]
    public void EnsureClientHeight_TallEnough_Unchanged()
    {
        Assert.Equal(Window, DialogFitCalculator.EnsureClientHeight(Window, WorkArea, 1.0, Frame, 400));
    }

    [Fact]
    public void EnsureClientHeight_Short_GrowsDownKeepingWidthAndTop()
    {
        var r = DialogFitCalculator.EnsureClientHeight(Window, WorkArea, 1.0, Frame, 640);

        Assert.Equal(new ScreenRect(700, 100, 440, 640 + Frame), r);
    }

    [Fact]
    public void EnsureClientHeight_AppliesScale_RoundsUp()
    {
        var r = DialogFitCalculator.EnsureClientHeight(Window, WorkArea, 1.5, Frame, 640.3);

        Assert.Equal((int)Math.Ceiling(640.3 * 1.5) + Frame, r.Height);
    }

    [Fact]
    public void EnsureClientHeight_BottomLeavesWorkArea_MovesUp()
    {
        var low = Window with { Y = 700 };

        var r = DialogFitCalculator.EnsureClientHeight(low, WorkArea, 1.0, Frame, 640);

        Assert.Equal(648, r.Height);
        Assert.Equal(1040 - 648, r.Y);
    }

    [Fact]
    public void EnsureClientHeight_TallerThanWorkArea_ClampedToIt()
    {
        var small = new ScreenRect(0, 0, 1366, 600);

        var r = DialogFitCalculator.EnsureClientHeight(Window with { Y = 50 }, small, 1.0, Frame, 900);

        Assert.Equal(new ScreenRect(700, 0, 440, 600), r);
    }

    [Fact]
    public void EnsureClientHeight_EmptyWorkArea_NoBound()
    {
        var r = DialogFitCalculator.EnsureClientHeight(Window, default, 1.0, Frame, 2000);

        Assert.Equal(new ScreenRect(700, 100, 440, 2008), r);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void EnsureClientHeight_NoRequirement_Unchanged(double client)
    {
        Assert.Equal(Window, DialogFitCalculator.EnsureClientHeight(Window, WorkArea, 1.0, Frame, client));
    }

    [Fact]
    public void EnsureClientHeight_WindowAlreadyTallerThanWorkArea_NeverShrunk()
    {
        var small = new ScreenRect(0, 0, 1366, 600);
        var tall = Window with { Y = 0, Height = 700 };

        // Requirement under the current height: unchanged.
        Assert.Equal(tall, DialogFitCalculator.EnsureClientHeight(tall, small, 1.0, Frame, 500));

        // Requirement above it: the window keeps its height (never shrunk to the work area), top kept in the work area.
        var r = DialogFitCalculator.EnsureClientHeight(tall with { Y = 50 }, small, 1.0, Frame, 900);
        Assert.Equal(700, r.Height);
        Assert.Equal(0, r.Y);
    }

    [Fact]
    public void EnsureClientHeight_NegativeFrameHeight_TreatedAsZero()
    {
        var r = DialogFitCalculator.EnsureClientHeight(Window, WorkArea, 1.0, -20, 640);

        Assert.Equal(new ScreenRect(700, 100, 440, 640), r);
    }

    [Fact]
    public void MinimumContentHeightFor_SumsHeaderFooterAndTwoSpacings()
    {
        Assert.Equal(90 + 62 + 2 * 14, DialogFitCalculator.MinimumContentHeightFor(90, 62, 14));
    }

    [Fact]
    public void MinimumContentHeightFor_NegativeSpacing_Ignored()
    {
        Assert.Equal(152, DialogFitCalculator.MinimumContentHeightFor(90, 62, -14));
    }

    [Theory]
    [InlineData(0, 62)]
    [InlineData(90, 0)]
    [InlineData(-1, 62)]
    [InlineData(double.NaN, 62)]
    [InlineData(90, double.PositiveInfinity)]
    public void MinimumContentHeightFor_NotMeasured_FallsBackToConstant(double header, double footer)
    {
        Assert.Equal(DialogFitCalculator.MinimumContentHeight, DialogFitCalculator.MinimumContentHeightFor(header, footer, 14));
    }

    [Fact]
    public void ContentMaxHeight_TinyClient_NeverUnderMeasuredFloor()
    {
        Assert.Equal(180, DialogFitCalculator.ContentMaxHeight(150, 50, 12, 600, 180));
    }

    [Fact]
    public void ContentMaxHeight_MeasuredFloor_DesignMaximumStillWins()
    {
        Assert.Equal(160, DialogFitCalculator.ContentMaxHeight(150, 50, 12, 160, 180));
    }

    [Fact]
    public void ContentMaxHeight_LargeClient_MeasuredFloorNotApplied()
    {
        Assert.Equal(486 - 50 - 24, DialogFitCalculator.ContentMaxHeight(486, 50, 12, 520, 180));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(double.NaN)]
    public void ContentMaxHeight_InvalidFloor_UsesConstant(double floor)
    {
        Assert.Equal(DialogFitCalculator.MinimumContentHeight, DialogFitCalculator.ContentMaxHeight(100, 50, 12, 520, floor));
    }

    [Fact]
    public void WasMoved_SamePosition_OtherHeight_False()
    {
        Assert.False(DialogFitCalculator.WasMoved(Window, Window with { Height = 900 }));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, -1)]
    public void WasMoved_OtherPosition_True(int dx, int dy)
    {
        Assert.True(DialogFitCalculator.WasMoved(Window, Window with { X = Window.X + dx, Y = Window.Y + dy }));
    }

    [Fact]
    public void RestoreAfterHold_NotMoved_BackToTopAndHeightBeforeHold()
    {
        var before = Window with { Y = 700 };
        var grown = DialogFitCalculator.EnsureClientHeight(before, WorkArea, 1.0, Frame, 640);

        var r = DialogFitCalculator.RestoreAfterHold(before, grown, grown);

        Assert.Equal(before, r);
    }

    [Fact]
    public void RestoreAfterHold_NotMoved_KeepsCurrentWidth()
    {
        var before = Window with { Y = 700 };
        var grown = Window with { Y = 392, Height = 648 };
        var widened = grown with { Width = 600 };

        var r = DialogFitCalculator.RestoreAfterHold(before, grown, widened);

        Assert.Equal(new ScreenRect(700, 700, 600, Window.Height), r);
    }

    [Fact]
    public void RestoreAfterHold_MovedByUser_KeepsUserPosition()
    {
        var before = Window with { Y = 700 };
        var grown = Window with { Y = 392, Height = 648 };
        var moved = grown with { X = 200, Y = 150 };

        Assert.Equal(moved, DialogFitCalculator.RestoreAfterHold(before, grown, moved));
    }

    [Fact]
    public void RestoreAfterHold_EmptyBeforeHold_Unchanged()
    {
        var grown = Window with { Y = 392, Height = 648 };

        Assert.Equal(grown, DialogFitCalculator.RestoreAfterHold(default, grown, grown));
    }
}
