using System.Globalization;
using xRate.Core.Currencies;
using xRate.Presentation.Conversions;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Conversions;

/// <summary>"1 / 10 / 100 / 1000" quick table of a pair.</summary>
public sealed class QuickTableTests
{
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");
    private static readonly CurrencyCode Jpy = CurrencyCode.Parse("JPY");

    private static QuickTable Build(CurrencyCode from, CurrencyCode to, double? rate, CultureInfo? culture = null) =>
        QuickTable.Build(from, to, rate, EnglishAppTexts.Instance, culture ?? En)
        ?? throw new InvalidOperationException("No table");

    [Fact]
    public void Steps_AreOneTenHundredThousand() => Assert.Equal([1, 10, 100, 1000], QuickTable.Steps);

    [Fact]
    public void Forward_ConvertsEachStepAtTheRate()
    {
        var table = Build(Eur, Usd, 1.0969);

        Assert.Equal("EUR → USD", table.ForwardHeader);
        Assert.Equal(
            [
                new QuickTableRow("1 EUR", "1.10 USD"),
                new QuickTableRow("10 EUR", "10.97 USD"),
                new QuickTableRow("100 EUR", "109.69 USD"),
                new QuickTableRow("1,000 EUR", "1,096.90 USD"),
            ],
            table.Forward);
    }

    [Fact]
    public void Reverse_ConvertsEachStepAtTheInverse()
    {
        var table = Build(Eur, Usd, 1.25);

        Assert.Equal("USD → EUR", table.ReverseHeader);
        Assert.Equal(
            [
                new QuickTableRow("1 USD", "0.80 EUR"),
                new QuickTableRow("10 USD", "8.00 EUR"),
                new QuickTableRow("100 USD", "80.00 EUR"),
                new QuickTableRow("1,000 USD", "800.00 EUR"),
            ],
            table.Reverse);
    }

    [Fact]
    public void SmallAmounts_KeepSignificantDigits()
    {
        var table = Build(Eur, Jpy, 160);

        Assert.Equal("1 JPY", table.Reverse[0].FromText);
        Assert.Equal(xRate.Presentation.Formatting.AmountFormatter.Format(1 / 160.0, En) + " EUR", table.Reverse[0].ToText);
        Assert.NotEqual("0.01 EUR", table.Reverse[0].ToText);
    }

    [Fact]
    public void AccessibleName_NamesThePair() =>
        Assert.Equal("Quick table, EUR to USD", Build(Eur, Usd, 1.1).AccessibleName);

    [Fact]
    public void UsesTheGivenCulture()
    {
        var table = Build(Eur, Usd, 1.0969, CultureInfo.GetCultureInfo("de-DE"));

        Assert.Equal("1.000 EUR", table.Forward[3].FromText);
        Assert.Equal("1.096,90 USD", table.Forward[3].ToText);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.Epsilon)]
    public void InvalidRate_Null(double? rate) =>
        Assert.Null(QuickTable.Build(Eur, Usd, rate, EnglishAppTexts.Instance, En));

    [Fact]
    public void SameCurrency_Null() =>
        Assert.Null(QuickTable.Build(Eur, Eur, 1, EnglishAppTexts.Instance, En));

    [Fact]
    public void NullArguments_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => QuickTable.Build(Eur, Usd, 1.1, null!, En));
        Assert.Throws<ArgumentNullException>(() => QuickTable.Build(Eur, Usd, 1.1, EnglishAppTexts.Instance, null!));
    }
}
