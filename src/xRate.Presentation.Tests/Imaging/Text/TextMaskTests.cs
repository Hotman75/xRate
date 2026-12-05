using xRate.Presentation.Imaging.Text;

namespace xRate.Presentation.Tests.Imaging.Text;

public sealed class TextMaskTests
{
    [Fact]
    public void InkBounds_RelativeToThePenOrigin()
    {
        var alpha = new byte[6 * 4];
        alpha[1 * 6 + 2] = 200; // (2, 1)
        alpha[3 * 6 + 4] = 10;  // (4, 3)
        var mask = new TextMask(6, 4, originX: 1, baseline: 3, advance: 4, alpha);

        Assert.Equal((1, -2, 4, 1), mask.InkBounds());
        Assert.Equal(200, mask.AlphaAt(2, 1));
    }

    [Fact]
    public void InkBounds_Blank_Null() => Assert.Null(new TextMask(2, 2, 0, 1, 2, new byte[4]).InkBounds());

    [Fact]
    public void Ctor_WrongAlphaLength_Throws() =>
        Assert.ThrowsAny<ArgumentException>(() => new TextMask(2, 2, 0, 1, 2, new byte[3]));
}
