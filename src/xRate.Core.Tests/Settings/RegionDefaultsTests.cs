using System.Globalization;
using xRate.Core.Services;
using xRate.Core.Settings;

namespace xRate.Core.Tests.Settings;

public class RegionDefaultsTests
{
    [Theory]
    [InlineData("FR", "EUR", "USD", "GBP", "CHF")]
    [InlineData("US", "USD", "EUR", "GBP", "CAD")]
    [InlineData("JP", "JPY", "USD", "EUR", "CNY")]
    [InlineData("gb", "GBP", "EUR", "USD", "CHF")]
    public void KnownRegions_ReturnTableEntry(string region, string source, string f1, string f2, string f3)
    {
        var suggestion = RegionDefaults.For(region);

        Assert.Equal(source, suggestion.SourceCurrency);
        Assert.Equal([f1, f2, f3], suggestion.Favorites);
    }

    [Fact]
    public void Table_CoversAboutThirtyCountries()
    {
        Assert.True(RegionDefaults.KnownRegions.Count >= 30);
    }

    [Fact]
    public void Table_EntriesAreValidAndConsistent()
    {
        foreach (var region in RegionDefaults.KnownRegions)
        {
            var s = RegionDefaults.For(region);

            Assert.True(CurrencyService.IsValidCurrencyCode(s.SourceCurrency), $"{region}: {s.SourceCurrency}");
            Assert.Equal(RegionDefaults.SuggestionCount, s.Favorites.Count);
            Assert.Equal(s.Favorites.Count, s.Favorites.Distinct().Count());
            Assert.DoesNotContain(s.SourceCurrency, s.Favorites);
            Assert.All(s.Favorites, code => Assert.True(CurrencyService.IsValidCurrencyCode(code), $"{region}: {code}"));
        }
    }

    [Fact]
    public void Table_SourceMatchesWindowsRegionCurrency()
    {
        foreach (var region in RegionDefaults.KnownRegions)
        {
            Assert.Equal(new RegionInfo(region).ISOCurrencySymbol, RegionDefaults.For(region).SourceCurrency);
        }
    }

    [Fact]
    public void UnknownRegion_UsesRegionCurrencyAndFallbackFavorites()
    {
        var suggestion = RegionDefaults.For("KE", "KES");

        Assert.Equal("KES", suggestion.SourceCurrency);
        Assert.Equal(["USD", "EUR", "GBP"], suggestion.Favorites);
    }

    [Fact]
    public void UnknownRegion_WithFallbackSourceInList_SkipsIt()
    {
        var suggestion = RegionDefaults.For("ZZ", "EUR");

        Assert.Equal("EUR", suggestion.SourceCurrency);
        Assert.Equal(["USD", "GBP", "JPY"], suggestion.Favorites);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("ZZ", "???")]
    public void UnknownRegionAndCurrency_FallsBackToUsd(string? region, string? currency)
    {
        var suggestion = RegionDefaults.For(region, currency);

        Assert.Equal("USD", suggestion.SourceCurrency);
        Assert.Equal(["EUR", "GBP", "JPY"], suggestion.Favorites);
    }

    [Fact]
    public void RegionInfoOverload_UsesRegionCode()
    {
        var suggestion = RegionDefaults.For(new RegionInfo("CH"));

        Assert.Equal("CHF", suggestion.SourceCurrency);
    }
}
