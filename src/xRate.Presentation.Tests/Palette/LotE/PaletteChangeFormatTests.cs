using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>Lot E : variation signée à deux décimales.</summary>
public class PaletteChangeFormatTests
{
    [Theory]
    [InlineData(1.2345, "+1.23")]
    [InlineData(-0.004, "0.00")]
    [InlineData(0, "0.00")]
    [InlineData(-2.5, "-2.50")]
    public void Percent_En(double change, string expected) => Assert.Equal(expected, PaletteChangeFormat.Percent(change, En));

    [Fact]
    public void Percent_Fr() => Assert.Equal("+1,24", PaletteChangeFormat.Percent(1.24, Fr));
}
