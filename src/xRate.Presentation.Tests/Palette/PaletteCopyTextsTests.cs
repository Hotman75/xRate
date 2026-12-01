using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

public class PaletteCopyTextsTests
{
    [Fact]
    public void Result_CultureDecimalSeparator_NoGrouping()
    {
        Assert.Equal("911743253099.93", PaletteCopyTexts.Result(911743253099.93, En));
        Assert.Equal("911743253099,93", PaletteCopyTexts.Result(911743253099.93, Fr));
        Assert.Equal("91.17", PaletteCopyTexts.Result(91.1743, En));
        Assert.Equal("100.00", PaletteCopyTexts.Result(100, En));
    }

    [Fact]
    public void Result_SmallValue_SignificantDigits() =>
        Assert.Equal("0,00001662", PaletteCopyTexts.Result(0.000016624, Fr));

    [Fact]
    public void ResultWithCode_AppendsCode()
    {
        Assert.Equal("91,17 EUR", PaletteCopyTexts.ResultWithCode(91.1743, Eur, Fr));
        Assert.Equal("1234.50 USD", PaletteCopyTexts.ResultWithCode(1234.5, Usd, En));
    }

    [Fact]
    public void Rate_FourDecimals_Culture()
    {
        Assert.Equal("0.9117", PaletteCopyTexts.Rate(0.911743, En));
        Assert.Equal("60151,3656", PaletteCopyTexts.Rate(60151.3656, Fr));
    }

    [Fact]
    public void Raw_IsTheV1Copy_InvariantWithoutGrouping()
    {
        // v1 baseline: "Copy Result [copie: 911743253099.93]", "Copy Rate [copie: 0.9117]".
        Assert.Equal("911743253099.93", PaletteCopyTexts.Raw(911743253099.9312, 2));
        Assert.Equal("0.9117", PaletteCopyTexts.Raw(0.911743, 4));
        Assert.Equal("100.00", PaletteCopyTexts.Raw(100, 2));
        Assert.Equal("-5.00", PaletteCopyTexts.Raw(-5, 2));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void NotFinite_Empty(double value)
    {
        Assert.Equal(string.Empty, PaletteCopyTexts.Result(value, En));
        Assert.Equal(string.Empty, PaletteCopyTexts.ResultWithCode(value, Usd, En));
        Assert.Equal(string.Empty, PaletteCopyTexts.Rate(value, En));
        Assert.Equal(string.Empty, PaletteCopyTexts.Raw(value, 2));
    }
}
