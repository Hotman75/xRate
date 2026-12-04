using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Phase 7b §2.1 : taux personnalisé d'une paire.</summary>
public class CustomRateViewModelTests
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode Usd = CurrencyCode.Parse("USD");

    private readonly StubPreferences _preferences = new();

    private CustomRateViewModel Create(double? market = 1.0842) =>
        new(_preferences, _preferences.UpdateAsync, EnglishAppTexts.Instance, Eur, Usd, market, CultureInfo.InvariantCulture);

    [Fact]
    public void NoCustomRate_ShowsTheMarketRateAsPlaceholder()
    {
        var vm = Create();

        Assert.Equal("1 EUR =", vm.PrefixText);
        Assert.Equal("USD", vm.SuffixText);
        Assert.Equal("1.0842", vm.MarketRateText);
        Assert.False(vm.HasCustomRate);
        Assert.True(double.IsNaN(vm.Rate));
        Assert.False(vm.CanSave);
        Assert.False(vm.UseMarketRateCommand.CanExecute(null));
        Assert.Equal("Use market rate", vm.UseMarketRateText);
    }

    [Fact]
    public async Task Save_StoresThePair()
    {
        var vm = Create();
        vm.Rate = 1.1;

        await vm.SaveCommand.ExecuteAsync(null);

        var stored = Assert.Single(_preferences.Current.CustomRates);
        Assert.Equal(("EUR", "USD", 1.1), (stored.Base, stored.Quote, stored.Rate));
        Assert.True(vm.HasCustomRate);
    }

    [Fact]
    public async Task InversePair_IsShownAsOneOverRate_AndReplaced()
    {
        _preferences.Current.CustomRates = [new CustomRatePreference { Base = "USD", Quote = "EUR", Rate = 0.5 }];
        var vm = Create();

        Assert.True(vm.HasCustomRate);
        Assert.Equal(2, vm.Rate);

        vm.Rate = 1.25;
        await vm.SaveCommand.ExecuteAsync(null);

        var stored = Assert.Single(_preferences.Current.CustomRates);
        Assert.Equal(("EUR", "USD", 1.25), (stored.Base, stored.Quote, stored.Rate));
    }

    [Fact]
    public async Task UseMarketRate_RemovesThePair()
    {
        _preferences.Current.CustomRates = [new CustomRatePreference { Base = "EUR", Quote = "USD", Rate = 1.1 }];
        var vm = Create();

        await vm.UseMarketRateCommand.ExecuteAsync(null);

        Assert.Empty(_preferences.Current.CustomRates);
        Assert.False(vm.HasCustomRate);
        Assert.True(double.IsNaN(vm.Rate));
    }

    [Fact]
    public void Limit_ForbidsA25thPair()
    {
        _preferences.Current.CustomRates = Enumerable.Range(0, AppPreferences.MaxCustomRates)
            .Select(i => new CustomRatePreference { Base = "EUR", Quote = $"X{(char)('A' + i)}A", Rate = 1 })
            .ToList();
        var vm = Create();

        vm.Rate = 1.1;

        Assert.True(vm.IsLimitReached);
        Assert.False(vm.CanSave);
        Assert.False(vm.SaveCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidRate_CannotBeSaved(double rate)
    {
        var vm = Create();

        vm.Rate = rate;

        Assert.False(vm.CanSave);
    }

    [Fact]
    public void SamePair_IsRejected()
    {
        Assert.Throws<ArgumentException>(() =>
            new CustomRateViewModel(_preferences, _preferences.UpdateAsync, EnglishAppTexts.Instance, Eur, Eur, null));
    }
}
