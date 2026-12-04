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
}
