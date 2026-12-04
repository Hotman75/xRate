using xRate.Core.Alerts;
using xRate.Core.Conversions;
using xRate.Core.Hosting;
using xRate.Core.Rates;

namespace xRate.Core.Tests.Hosting;

/// <summary>Phase 9 (<c>--samples</c>) : données d'exemple déterministes, cohérentes avec le profil et les taux figés.</summary>
public sealed class DemoSampleDataTests
{
    private static readonly DemoProfile Japanese =
        DemoProfile.Create("JPY", 100000, ["USD", "EUR", "CNY", "KRW", "XAU"], "USD", includeSamples: true);

    [Fact]
    public void Alerts_AreDeterministicAndValid()
    {
        var a = DemoSampleData.CreateAlerts(DemoProfile.Default);
        var b = DemoSampleData.CreateAlerts(DemoProfile.Default);

        Assert.Equal(a, b);
        Assert.Equal(4, a.Count);
        Assert.Equal(AlertValidationError.None, AlertValidator.ValidateList(a));
    }

    [Fact]
    public void Alerts_FollowSourceAndFavorites()
    {
        var alerts = DemoSampleData.CreateAlerts(Japanese);

        Assert.All(alerts, alert => Assert.Equal("JPY", alert.Base));
        Assert.Equal(["USD", "EUR", "CNY", "KRW"], alerts.Select(alert => alert.Quote));
        Assert.Contains(alerts, alert => !alert.IsEnabled);
        Assert.Contains(alerts, alert => alert.LastTriggeredUtc is not null);
    }

    [Fact]
    public void Alerts_ThresholdsAreNearTheFrozenRates()
    {
        foreach (var alert in DemoSampleData.CreateAlerts(Japanese))
        {
            double rate = DemoQuotes.Rate(alert.Base, alert.Quote);
            Assert.InRange(alert.Threshold / rate, 0.9, 1.1);
        }
    }

    [Fact]
    public void Alerts_FewFavorites_FewAlerts()
    {
        var profile = DemoProfile.Create(favorites: ["GBP"], includeSamples: true);

        var alert = Assert.Single(DemoSampleData.CreateAlerts(profile));
        Assert.Equal("GBP", alert.Quote);
    }

    [Fact]
    public void Conversions_AreDeterministic_NewestFirst_InThePast()
    {
        var list = DemoSampleData.CreateConversions(Japanese);

        Assert.Equal(list, DemoSampleData.CreateConversions(Japanese));
        Assert.Equal(6, list.Count);
        Assert.Equal(list.OrderByDescending(r => r.AtUtc), list);
        Assert.All(list, r => Assert.True(r.AtUtc < new DateTimeOffset(DemoRateProvider.NowUtc)));
        for (int i = 1; i < list.Count; i++) Assert.False(list[i].IsSameConversion(list[i - 1]));
    }

    [Fact]
    public void Conversions_UseOnlyProfileCurrencies_AndConsistentAmounts()
    {
        var allowed = new HashSet<string>(Japanese.Favorites) { Japanese.SourceCurrency };

        foreach (var r in DemoSampleData.CreateConversions(Japanese))
        {
            Assert.Contains(r.From, allowed);
            Assert.Contains(r.To, allowed);
            Assert.NotEqual(r.From, r.To);
            Assert.True(r.Amount > 0);
            Assert.Equal(r.Amount * r.Rate, r.Result, 6);
            Assert.True(DemoQuotes.IsQuoted(r.From) && DemoQuotes.IsQuoted(r.To));
        }
    }

    [Fact]
    public void Conversions_FirstIsTheBoardConversion()
    {
        var first = DemoSampleData.CreateConversions(Japanese)[0];

        Assert.Equal(ConversionOrigin.Board, first.Origin);
        Assert.Equal("JPY", first.From);
        Assert.Equal("USD", first.To);
        Assert.Equal(100000, first.Amount);
        Assert.Equal(Japanese.AmountText, first.Expression);
        Assert.Equal(DemoQuotes.Rate("JPY", "USD"), first.Rate);
    }

    [Theory]
    [InlineData(12.5)]
    [InlineData(0.5)]
    [InlineData(0.01)]
    [InlineData(1.75)]
    [InlineData(1250)]
    public void Conversions_AfterTheFirst_HaveWholeAmounts_WithoutSeparator(double amount)
    {
        var profile = DemoProfile.Create(amount: amount, includeSamples: true).WithAmountText("12,5");

        var list = DemoSampleData.CreateConversions(profile);

        Assert.Equal("12,5", list[0].Expression); // entrée 1 : texte du profil (culture de l'utilisateur)
        foreach (var r in list.Skip(1))
        {
            Assert.Equal(Math.Round(r.Amount), r.Amount);
            Assert.True(r.Amount >= 1);
            Assert.DoesNotContain('.', r.Expression);
            Assert.DoesNotContain(',', r.Expression);
        }
    }

    [Fact]
    public void Conversions_IncludeFeeDatedAndEveryOrigin()
    {
        var list = DemoSampleData.CreateConversions(DemoProfile.Default);

        var fee = Assert.Single(list, r => r.FeePercent is not null);
        Assert.Equal(DemoQuotes.Rate(fee.From, fee.To) * 0.98, fee.Rate, 10);
        var dated = Assert.Single(list, r => r.AsOf is not null);
        Assert.True(dated.AsOf < DemoRateProvider.RatesDate);
        Assert.Equal(
            [ConversionOrigin.Board, ConversionOrigin.Clipboard, ConversionOrigin.QuickConvert],
            list.Select(r => r.Origin).Distinct().Order());
    }

    [Fact]
    public void Conversions_SingleFavorite_StillValid()
    {
        var profile = DemoProfile.Create(source: "USD", favorites: ["EUR"], includeSamples: true);

        var list = DemoSampleData.CreateConversions(profile);

        Assert.Equal(6, list.Count);
        Assert.All(list, r => Assert.NotEqual(r.From, r.To));
    }

    [Fact]
    public void ConversionHistory_HoldsTheSamplesNewestFirst()
    {
        var history = DemoSampleData.CreateConversionHistory(Japanese);

        Assert.Equal(DemoSampleData.CreateConversions(Japanese), history.Items);
    }
}
