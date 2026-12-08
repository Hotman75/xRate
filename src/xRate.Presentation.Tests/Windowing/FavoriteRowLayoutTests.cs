using xRate.Presentation.Windowing;
using Xunit;

namespace xRate.Presentation.Tests.Windowing;

public class FavoriteRowLayoutTests
{
    // Row of 300: name 80, code 30, curve 62.
    [Theory]
    [InlineData(30, 134, 62, 104)]   // short amount: reserved width
    [InlineData(104, 134, 62, 104)]
    [InlineData(150, 88, 62, 150)]   // blank space
    [InlineData(158, 80, 62, 158)]   // no blank space left
    [InlineData(159, 141, 0, 159)]   // place of the curve
    [InlineData(220, 80, 0, 220)]
    [InlineData(250, 50, 0, 250)]    // place of the name
    [InlineData(270, 30, 0, 270)]
    [InlineData(400, 30, 0, 270)]    // the code stays: the amount is cut
    public void Share_AmountTakesTheRoomLeft(double amount, double name, double sparkline, double expected) =>
        Assert.Equal(new FavoriteRowWidths(name, sparkline, expected), FavoriteRowLayout.Share(300, 80, 30, 62, amount));

    [Fact]
    public void Share_LongNameAndShortAmount_KeepsTheCurve() =>
        Assert.Equal(new FavoriteRowWidths(134, 62, 104), FavoriteRowLayout.Share(300, 200, 30, 62, 40));

    [Fact]
    public void Share_LongNameAndLongAmount_DropsTheCurveFirst() =>
        Assert.Equal(new FavoriteRowWidths(195, 0, 105), FavoriteRowLayout.Share(300, 200, 30, 62, 105));

    [Fact]
    public void Share_CurveHiddenInSettings() =>
        Assert.Equal(new FavoriteRowWidths(80, 0, 220), FavoriteRowLayout.Share(300, 80, 30, 0, 220));

    [Fact]
    public void Share_VeryNarrow_NeverNegative() =>
        Assert.Equal(new FavoriteRowWidths(0, 0, 104), FavoriteRowLayout.Share(90, 80, 30, 62, 200));
}
