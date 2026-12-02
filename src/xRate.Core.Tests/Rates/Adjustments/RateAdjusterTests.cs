using xRate.Core.Currencies;
using xRate.Core.Rates.Adjustments;
using xRate.Core.Settings;

namespace xRate.Core.Tests.Rates.Adjustments;

/// <summary>Phase 7b, T4 : frais en pourcentage et taux personnalisés.</summary>
public class RateAdjusterTests
{
    private static readonly Dictionary<string, double> Market = new(StringComparer.OrdinalIgnoreCase)
    {
        ["EUR|USD"] = 1.10,
        ["USD|EUR"] = 1 / 1.10,
        ["EUR|GBP"] = 0.85,
    };

    private static double? Lookup(string from, string to) =>
        string.Equals(from, to, StringComparison.OrdinalIgnoreCase) ? 1
        : Market.TryGetValue($"{from}|{to}", out var rate) ? rate : null;

    private static CustomRate Custom(string @base, string quote, double rate) =>
        new(CurrencyCode.Parse(@base), CurrencyCode.Parse(quote), rate);

    [Fact]
    public void None_ReturnsTheLookupItself()
    {
        Func<string, string, double?> lookup = Lookup;
        Assert.Same(lookup, RateAdjuster.Wrap(lookup, RateAdjustment.None));
        Assert.True(RateAdjustment.None.IsNone);
    }

    [Fact]
    public void Fee_ReducesTheMarketRate()
    {
        var adjusted = RateAdjuster.Wrap(Lookup, new RateAdjustment(2.5, []));

        Assert.Equal(1.10 * 0.975, adjusted("EUR", "USD")!.Value, precision: 12);
        Assert.Equal(0.85 * 0.975, adjusted("eur", "gbp")!.Value, precision: 12);
        Assert.Null(adjusted("EUR", "JPY"));
        Assert.Equal(1, adjusted("EUR", "eur"));
    }

    [Fact]
    public void NegativeFee_IncreasesTheRate()
    {
        var adjusted = RateAdjuster.Wrap(Lookup, new RateAdjustment(-1, []));
        Assert.Equal(1.10 * 1.01, adjusted("EUR", "USD")!.Value, precision: 12);
    }

    [Fact]
    public void CustomRate_AppliesInBothDirections_WithoutFee()
    {
        var adjusted = RateAdjuster.Wrap(Lookup, new RateAdjustment(2.5, [Custom("EUR", "USD", 1.25)]));

        Assert.Equal(1.25, adjusted("EUR", "USD"));
        Assert.Equal(1 / 1.25, adjusted("usd", "eur")!.Value, precision: 12);
        Assert.Equal(0.85 * 0.975, adjusted("EUR", "GBP")!.Value, precision: 12);
    }

    [Fact]
    public void CustomRate_ServesAPairUnknownToTheMarket()
    {
        var adjusted = RateAdjuster.Wrap(Lookup, new RateAdjustment(0, [Custom("EUR", "XAU", 0.0004)]));
        Assert.Equal(0.0004, adjusted("EUR", "XAU"));
        Assert.Equal(1 / 0.0004, adjusted("XAU", "EUR")!.Value, precision: 9);
    }

    [Fact]
    public void CustomRate_FirstEntryWins_InvalidSkipped()
    {
        var adjusted = RateAdjuster.Wrap(Lookup, new RateAdjustment(0,
        [
            Custom("EUR", "USD", double.NaN),
            Custom("EUR", "USD", -2),
            Custom("EUR", "USD", 1.2),
            Custom("USD", "EUR", 0.5),
        ]));

        Assert.Equal(1.2, adjusted("EUR", "USD"));
        Assert.Equal(1 / 1.2, adjusted("USD", "EUR")!.Value, precision: 12);
    }

    [Fact]
    public void KindOf_TellsWhichAdjustmentApplies()
    {
        var adjustment = new RateAdjustment(0.4, [Custom("EUR", "USD", 1.2)]);

        Assert.Equal(RateAdjustmentKind.Custom, RateAdjuster.KindOf("EUR", "USD", adjustment));
        Assert.Equal(RateAdjustmentKind.Custom, RateAdjuster.KindOf("usd", "eur", adjustment));
        Assert.Equal(RateAdjustmentKind.Fee, RateAdjuster.KindOf("EUR", "GBP", adjustment));
        Assert.Equal(RateAdjustmentKind.None, RateAdjuster.KindOf("EUR", "EUR", adjustment));
        Assert.Equal(RateAdjustmentKind.None, RateAdjuster.KindOf("EUR", "GBP", RateAdjustment.None));
        Assert.Equal(RateAdjustmentKind.None, RateAdjuster.KindOf("EUR", "GBP", new RateAdjustment(0, [Custom("EUR", "USD", 1.2)])));
    }

    [Theory]
    [InlineData(FeePreset.Visa, 0.4)]
    [InlineData(FeePreset.Mastercard, 0.3)]
    [InlineData(FeePreset.Bank, 2.5)]
    public void Presets_HaveTheirPercent(FeePreset preset, double percent)
    {
        Assert.Equal(percent, FeePresets.PercentOf(preset));
        Assert.Equal(preset, FeePresets.PresetOf(percent));
    }

    [Fact]
    public void PresetMapping_NoneAndCustom()
    {
        Assert.Null(FeePresets.PercentOf(FeePreset.None));
        Assert.Null(FeePresets.PercentOf(FeePreset.Custom));
        Assert.Null(FeePresets.PercentOf((FeePreset)42));
        Assert.Equal(FeePreset.None, FeePresets.PresetOf(0));
        Assert.Equal(FeePreset.Custom, FeePresets.PresetOf(1.75));
    }

    [Fact]
    public void EffectivePercent_FollowsThePreferences()
    {
        Assert.Equal(0, FeePresets.EffectivePercent(null));
        Assert.Equal(0, FeePresets.EffectivePercent(new FeePreferences { Enabled = false, Percent = 3 }));
        Assert.Equal(2.5, FeePresets.EffectivePercent(new FeePreferences { Enabled = true, Percent = 9, Preset = FeePreset.Bank }));
        Assert.Equal(3, FeePresets.EffectivePercent(new FeePreferences { Enabled = true, Percent = 3, Preset = FeePreset.Custom }));
        Assert.Equal(25, FeePresets.EffectivePercent(new FeePreferences { Enabled = true, Percent = 80, Preset = FeePreset.Custom }));
        Assert.Equal(0, FeePresets.EffectivePercent(new FeePreferences { Enabled = true, Percent = double.NaN, Preset = FeePreset.Custom }));
    }

    [Fact]
    public void Factory_BuildsTheAdjustmentOfThePreferences()
    {
        Assert.Same(RateAdjustment.None, RateAdjustmentFactory.FromPreferences(null));
        Assert.Same(RateAdjustment.None, RateAdjustmentFactory.FromPreferences(new AppPreferences()));

        var p = new AppPreferences
        {
            Fees = new FeePreferences { Enabled = true, Preset = FeePreset.Visa },
            CustomRates =
            [
                new CustomRatePreference { Base = "EUR", Quote = "USD", Rate = 1.2 },
                new CustomRatePreference { Base = "EUR", Quote = "EUR", Rate = 1 },
                new CustomRatePreference { Base = "?", Quote = "USD", Rate = 1 },
                new CustomRatePreference { Base = "GBP", Quote = "USD", Rate = 0 },
            ],
        };

        var adjustment = RateAdjustmentFactory.FromPreferences(p);

        Assert.Equal(0.4, adjustment.FeePercent);
        var rate = Assert.Single(adjustment.CustomRates);
        Assert.Equal(Custom("EUR", "USD", 1.2), rate);
    }

    [Fact]
    public void ForDate_Dated_DropsCustomRates_KeepsFee()
    {
        var adjustment = new RateAdjustment(2.5, [Custom("EUR", "USD", 1.2)]);

        Assert.Same(adjustment, adjustment.ForDate(null));
        var dated = adjustment.ForDate(new DateOnly(2024, 3, 1));
        Assert.Equal(2.5, dated.FeePercent);
        Assert.Empty(dated.CustomRates);
        Assert.Equal(1.10 * 0.975, RateAdjuster.Wrap(Lookup, dated)("EUR", "USD")!.Value, precision: 12);
        Assert.Same(RateAdjustment.None, RateAdjustment.None.ForDate(new DateOnly(2024, 3, 1)));
    }
}
