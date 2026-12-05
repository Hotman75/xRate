using xRate.Core.Currencies;
using xRate.Core.Rates.Adjustments;
using xRate.Core.Settings;

namespace xRate.Core.Tests.Rates.Adjustments;

/// <summary>Bank rate, markup over the market rate and cost of a real exchange.</summary>
public class BankMarkupCalculatorTests
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");

    [Fact]
    public void Compute_WorseThanMarket_GivesPositiveMarkupAndCost()
    {
        BankMarkup markup = BankMarkupCalculator.Compute(112, Eur, 120, Usd, 1.0834)!;

        Assert.Equal(120.0 / 112, markup.BankRate, 12);
        Assert.Equal(1.0834, markup.MarketRate);
        Assert.Equal((1.0834 - 120.0 / 112) / 1.0834 * 100, markup.MarkupPercent, 12);
        Assert.Equal(112 - 120 / 1.0834, markup.Cost, 12);
        Assert.Equal(1.1, markup.RoundedPercent);
        Assert.Equal(1.1, markup.SuggestedFeePercent);
        Assert.Equal(Eur, markup.PaidCurrency);
        Assert.Equal(Usd, markup.ReceivedCurrency);
        Assert.Equal(112, markup.Paid);
        Assert.Equal(120, markup.Received);
    }

    [Fact]
    public void Compute_BetterThanMarket_GivesNegativeMarkupAndNoSuggestedFee()
    {
        BankMarkup markup = BankMarkupCalculator.Compute(100, Eur, 112, Usd, 1.10)!;

        Assert.True(markup.MarkupPercent < 0);
        Assert.True(markup.Cost < 0);
        Assert.Equal(-1.8, markup.RoundedPercent);
        Assert.Null(markup.SuggestedFeePercent);
    }

    [Fact]
    public void Compute_AtMarket_GivesZero()
    {
        BankMarkup markup = BankMarkupCalculator.Compute(100, Eur, 110, Usd, 1.10)!;

        Assert.Equal(0, markup.MarkupPercent, 10);
        Assert.Equal(0, markup.Cost, 10);
        Assert.Equal(0, markup.RoundedPercent);
        Assert.Null(markup.SuggestedFeePercent);
    }

    [Fact]
    public void Compute_FeeOfTheMarkup_GivesBackTheBankRate()
    {
        // Same meaning as RateAdjustment.FeePercent: market × (1 − markup / 100) = bank rate.
        BankMarkup markup = BankMarkupCalculator.Compute(250, Eur, 263.5, Usd, 1.0968)!;

        Assert.Equal(markup.BankRate, markup.MarketRate * (1 - markup.MarkupPercent / 100), 12);
    }

    [Theory]
    [InlineData(0, 120, 1.1)]
    [InlineData(-5, 120, 1.1)]
    [InlineData(100, 0, 1.1)]
    [InlineData(100, -1, 1.1)]
    [InlineData(100, 120, 0)]
    [InlineData(100, 120, -1)]
    [InlineData(double.NaN, 120, 1.1)]
    [InlineData(100, double.PositiveInfinity, 1.1)]
    [InlineData(100, 120, double.NaN)]
    public void Compute_InvalidNumbers_ReturnsNull(double paid, double received, double market)
    {
        Assert.Null(BankMarkupCalculator.Compute(paid, Eur, received, Usd, market));
    }

    [Fact]
    public void Compute_SameOrEmptyCurrency_ReturnsNull()
    {
        Assert.Null(BankMarkupCalculator.Compute(100, Eur, 100, Eur, 1));
        Assert.Null(BankMarkupCalculator.Compute(100, default, 110, Usd, 1.1));
        Assert.Null(BankMarkupCalculator.Compute(100, Eur, 110, default, 1.1));
    }

    [Theory]
    [InlineData(1.149, 1.1)]
    [InlineData(1.15, 1.2)]
    [InlineData(0.05, 0.1)]
    [InlineData(0.04, null)]
    [InlineData(0, null)]
    [InlineData(-0.3, null)]
    [InlineData(40, FeePreferences.MaxPercent)]
    [InlineData(double.NaN, null)]
    public void SuggestedFee_RoundsToOneDecimalAndCaps(double markup, double? expected)
    {
        Assert.Equal(expected, BankMarkupCalculator.SuggestedFee(markup));
    }

    [Theory]
    [InlineData(-0.04, 0)]
    [InlineData(-0.05, -0.1)]
    [InlineData(2.449, 2.4)]
    [InlineData(double.PositiveInfinity, 0)]
    public void Round_ToOneDecimal_WithoutNegativeZero(double percent, double expected)
    {
        double rounded = BankMarkupCalculator.Round(percent);
        Assert.Equal(expected, rounded);
        Assert.False(double.IsNegative(rounded) && rounded == 0);
    }
}
