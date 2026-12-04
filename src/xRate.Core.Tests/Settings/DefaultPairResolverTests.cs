using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Services;
using xRate.Core.Settings;

namespace xRate.Core.Tests.Settings;

/// <summary><see cref="DefaultPairResolver"/>: preferences.json, then settings.json v1, then the region, then EUR → USD.</summary>
public class DefaultPairResolverTests
{
    private static readonly RegionSuggestion France = RegionDefaults.For("FR");

    private static AppPreferences Preferences(string source, params string[] favorites) =>
        new() { SourceCurrency = source, Favorites = [.. favorites] };

    private static UserSettings Legacy(string from, string to) => new() { DefaultFrom = from, DefaultTo = to };

    private static void AssertPair(ResolvedDefaultPair pair, string source, string target, DefaultPairOrigin origin)
    {
        Assert.Equal(CurrencyCode.Parse(source), pair.Source);
        Assert.Equal(CurrencyCode.Parse(target), pair.Target);
        Assert.Equal(origin, pair.Origin);
    }

    [Fact]
    public void Preferences_SourceThenFirstFavorite_WinOverSettingsJson()
    {
        // The reported case: settings.json left at GBP → JPY by a v1 test, the app on EUR with USD first.
        var pair = DefaultPairResolver.Resolve(Preferences("EUR", "USD", "GBP", "JPY", "CHF"), Legacy("GBP", "JPY"), France);

        AssertPair(pair, "EUR", "USD", DefaultPairOrigin.Preferences);
    }

    [Fact]
    public void Preferences_FirstFavoriteEqualToSource_IsSkipped()
    {
        var pair = DefaultPairResolver.Resolve(Preferences("EUR", "eur", "GBP"), null, France);

        AssertPair(pair, "EUR", "GBP", DefaultPairOrigin.Preferences);
    }

    [Fact]
    public void Preferences_InvalidFavoritesSkipped()
    {
        var pair = DefaultPairResolver.Resolve(Preferences("EUR", "", "1A", "CHF"), null, France);

        AssertPair(pair, "EUR", "CHF", DefaultPairOrigin.Preferences);
    }

    [Fact]
    public void Preferences_NoFavorite_KeepsSource_TargetFromSettingsJson()
    {
        var pair = DefaultPairResolver.Resolve(Preferences("CHF"), Legacy("GBP", "JPY"), France);

        AssertPair(pair, "CHF", "JPY", DefaultPairOrigin.Preferences);
    }

    [Fact]
    public void Preferences_NoFavorite_SettingsTargetIsSource_TargetFromRegion()
    {
        var pair = DefaultPairResolver.Resolve(Preferences("JPY"), Legacy("GBP", "JPY"), France);

        AssertPair(pair, "JPY", "USD", DefaultPairOrigin.Preferences);
    }

    [Fact]
    public void Preferences_NoFavorite_NoOtherCandidate_UsDollarOrEuro()
    {
        var onlyUsd = new RegionSuggestion("USD", ["USD"]);

        AssertPair(DefaultPairResolver.Resolve(Preferences("USD"), null, onlyUsd), "USD", "EUR", DefaultPairOrigin.Preferences);
        AssertPair(DefaultPairResolver.Resolve(Preferences("CHF"), null, new RegionSuggestion("CHF", [])), "CHF", "USD", DefaultPairOrigin.Preferences);
    }

    [Fact]
    public void Preferences_InvalidSource_FallsBackToSettingsJson()
    {
        var pair = DefaultPairResolver.Resolve(Preferences("", "USD"), Legacy("GBP", "JPY"), France);

        AssertPair(pair, "GBP", "JPY", DefaultPairOrigin.LegacySettings);
    }

    [Fact]
    public void NoPreferences_SettingsJson()
    {
        var pair = DefaultPairResolver.Resolve(null, Legacy("GBP", "JPY"), France);

        AssertPair(pair, "GBP", "JPY", DefaultPairOrigin.LegacySettings);
    }

    [Fact]
    public void NoPreferences_SettingsJsonSameCodeTwice_KeepsSource_TargetFromRegion()
    {
        AssertPair(DefaultPairResolver.Resolve(null, Legacy("GBP", "GBP"), France), "GBP", "USD", DefaultPairOrigin.LegacySettings);
        AssertPair(DefaultPairResolver.Resolve(null, Legacy("USD", "USD"), France), "USD", "GBP", DefaultPairOrigin.LegacySettings);
    }

    [Theory]
    [InlineData("FR", "EUR", "USD")]
    [InlineData("DE", "EUR", "USD")]
    [InlineData("BE", "EUR", "USD")]
    [InlineData("IE", "EUR", "GBP")]
    [InlineData("FI", "EUR", "USD")]
    [InlineData("US", "USD", "EUR")]
    [InlineData("GB", "GBP", "EUR")]
    [InlineData("CH", "CHF", "EUR")]
    [InlineData("JP", "JPY", "USD")]
    [InlineData("CA", "CAD", "USD")]
    public void NoData_RegionalDefaults(string region, string source, string target)
    {
        var pair = DefaultPairResolver.Resolve(null, null, new RegionInfo(region));

        AssertPair(pair, source, target, DefaultPairOrigin.Region);
    }

    [Fact]
    public void NoData_RegionOutsideTable_RegionCurrencyThenUsDollar()
    {
        AssertPair(DefaultPairResolver.Resolve(null, null, RegionDefaults.For("EG", "EGP")), "EGP", "USD", DefaultPairOrigin.Region);
        AssertPair(DefaultPairResolver.Resolve(null, null, RegionDefaults.For("ZZ", null)), "USD", "EUR", DefaultPairOrigin.Region);
    }

    [Fact]
    public void NoUsableLayer_EuroToUsDollar()
    {
        var pair = DefaultPairResolver.Resolve(null, null, new RegionSuggestion("", []));

        AssertPair(pair, "EUR", "USD", DefaultPairOrigin.BuiltIn);
    }

    [Fact]
    public void TargetNeverEqualsSource()
    {
        var cases = new (AppPreferences? Prefs, UserSettings? Legacy, RegionSuggestion Region)[]
        {
            (Preferences("USD", "USD"), Legacy("USD", "USD"), new RegionSuggestion("USD", ["USD"])),
            (null, Legacy("EUR", "EUR"), new RegionSuggestion("EUR", ["EUR"])),
            (Preferences("EUR"), null, France),
        };

        foreach (var (prefs, legacy, region) in cases)
        {
            var pair = DefaultPairResolver.Resolve(prefs, legacy, region);
            Assert.NotEqual(pair.Source, pair.Target);
        }
    }
}
