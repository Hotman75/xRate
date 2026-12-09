using xRate.Presentation.Windowing;

namespace xRate.Presentation.Tests.Windowing;

/// <summary>Compact window heights (vertical list, at most 6 visible lines) and work-area clamp.</summary>
public class CompactLayoutTests
{
    [Fact]
    public void CompactSpec_Width300_Default3Rows_MinInputPlusOneRow()
    {
        Assert.Equal(new WindowSizeSpec(300, 186, 300, 118), WindowSizeSpec.Compact);
    }

    [Theory]
    [InlineData(-1, 118)]
    [InlineData(0, 118)]
    [InlineData(1, 118)]
    [InlineData(2, 152)]
    [InlineData(6, 288)]
    [InlineData(7, 288)]
    [InlineData(17, 288)]
    public void HeightFor_OneToSixLines(int rows, int expected)
    {
        Assert.Equal(expected, CompactLayout.HeightFor(rows));
    }

    [Theory]
    [InlineData(0, false, 1)]
    [InlineData(1, false, 1)]
    [InlineData(0, true, 2)]
    [InlineData(1, true, 2)]
    [InlineData(2, true, 2)]
    [InlineData(4, true, 4)]
    [InlineData(17, true, 6)]
    public void VisibleRows_WithError_AtLeastTwoLines(int rows, bool hasError, int expected)
    {
        Assert.Equal(expected, CompactLayout.VisibleRows(rows, hasError));
    }

    [Fact]
    public void KeepBottomInside_FitsAlready_TopKept()
    {
        Assert.Equal(100, CompactLayout.KeepBottomInside(100, 300, new ScreenRect(0, 0, 1920, 1040)));
    }

    [Fact]
    public void KeepBottomInside_Overflows_MovesUp()
    {
        Assert.Equal(1040 - 300, CompactLayout.KeepBottomInside(900, 300, new ScreenRect(0, 0, 1920, 1040)));
    }

    [Fact]
    public void KeepBottomInside_TallerThanArea_StaysAtAreaTop()
    {
        Assert.Equal(40, CompactLayout.KeepBottomInside(500, 2000, new ScreenRect(0, 40, 1920, 1000)));
    }

    [Fact]
    public void KeepBottomInside_EmptyArea_Unchanged()
    {
        Assert.Equal(900, CompactLayout.KeepBottomInside(900, 300, default));
    }

    [Fact]
    public void UserSizeMinimum_MatchesTheWindowMinimum()
    {
        // The saved size (Core) and the window (WindowSizeSpec.Compact) share the same minimum.
        Assert.Equal(WindowSizeSpec.Compact.MinWidth, xRate.Core.Settings.CompactPreferences.MinWidth);
        Assert.Equal(WindowSizeSpec.Compact.MinHeight, xRate.Core.Settings.CompactPreferences.MinHeight);
    }
}
