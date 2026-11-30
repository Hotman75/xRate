using System.Globalization;
using xRate.Core.Currencies;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Tests.Formatting;

public class CopyTextBuilderTests
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private static readonly CurrencyCode Irr = CurrencyCode.Parse("IRR");

    [Fact]
    public void Amount_CultureFormat_NoUselessDecimals()
    {
        Assert.Equal("2142851,37", CopyTextBuilder.Amount(2142851.37, Fr));
        Assert.Equal("1371,13", CopyTextBuilder.Amount(1371.13, Fr));
        Assert.Equal("1371.13", CopyTextBuilder.Amount(1371.13, En));
    }

    [Fact]
    public void AmountWithCode_AppendsCode()
    {
        Assert.Equal("2142851,37 IRR", CopyTextBuilder.AmountWithCode(2142851.37, Irr, Fr));
        Assert.Null(CopyTextBuilder.AmountWithCode(null, Irr, Fr));
    }

    [Fact]
    public void Rate_FourDecimals() => Assert.Equal("42851,0274", CopyTextBuilder.Rate(42851.02741, Fr));

    [Theory]
    [InlineData(CopyKind.Amount, "1371,13")]
    [InlineData(CopyKind.AmountWithCode, "1371,13 IRR")]
    [InlineData(CopyKind.Rate, "1,0969")]
    public void Build_DispatchesOnKind(CopyKind kind, string expected) =>
        Assert.Equal(expected, CopyTextBuilder.Build(kind, 1371.13, 1.0969, Irr, Fr));

    [Fact]
    public void Build_UnknownValues_ReturnsNull()
    {
        Assert.Null(CopyTextBuilder.Build(CopyKind.Amount, null, 1, Irr, Fr));
        Assert.Null(CopyTextBuilder.Build(CopyKind.Rate, 1, null, Irr, Fr));
    }
}
