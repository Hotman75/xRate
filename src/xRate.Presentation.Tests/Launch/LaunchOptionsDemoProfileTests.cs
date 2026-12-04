using xRate.Core.History;
using xRate.Core.Hosting;
using xRate.Presentation.Launch;

namespace xRate.Presentation.Tests.Launch;

/// <summary>Phase 9, contrat gelé §12.1 : options du profil de démo lues par <see cref="LaunchOptionsParser"/>.</summary>
public class LaunchOptionsDemoProfileTests
{
    [Fact]
    public void Demo_WithoutProfileOptions_HasNoProfile()
    {
        var options = LaunchOptionsParser.Parse(["--demo", "--lang=fr", "--theme=dark", "--screen=compact"], null);

        Assert.True(options.Demo);
        Assert.Null(options.Profile);
    }

    [Fact]
    public void AllProfileOptions_AreParsed()
    {
        var options = LaunchOptionsParser.Parse(
            ["--demo", "--source=jpy", "--amount=100000", "--favorites=USD, eur,CNY", "--selected=eur", "--range=5Y", "--samples"],
            null);

        Assert.Equal(
            DemoProfile.Create("JPY", 100000, ["USD", "EUR", "CNY"], "EUR", HistoryRange.FiveYears, includeSamples: true),
            options.Profile);
    }

    [Theory]
    [InlineData("--source=USD")]
    [InlineData("--amount=12.5")]
    [InlineData("--favorites=EUR,GBP")]
    [InlineData("--selected=GBP")]
    [InlineData("--range=week")]
    [InlineData("--samples")]
    public void ProfileOptions_IgnoredOutsideDemo(string arg)
    {
        Assert.Equal(LaunchOptions.Default, LaunchOptionsParser.Parse([arg], null));
        Assert.Null(LaunchOptionsParser.Parse(["--lang=fr", arg], null).Profile);
    }

    [Theory]
    [InlineData("xrate://pair?base=EUR&quote=USD")]
    [InlineData("----ms-protocol:xrate://open")]
    public void ProtocolActivation_NeverReadsProfileOptions(string uri)
    {
        var options = LaunchOptionsParser.Parse([uri, "--demo", "--source=USD", "--samples"], null);

        Assert.Equal(LaunchOptions.Default, options);
        Assert.Null(options.Profile);
    }

    [Fact]
    public void ProtocolActivation_LocalVariableStillProvidesProfile()
    {
        var options = LaunchOptionsParser.Parse(["xrate://open", "--source=CAD"], "--source=USD");

        Assert.Equal("USD", options.Profile?.SourceCurrency);
    }

    [Fact]
    public void Variable_CarriesProfileOptions_CommandLineWins()
    {
        var options = LaunchOptionsParser.Parse(["--source=BRL"], "--source=USD --amount=5000 --samples");

        Assert.True(options.Demo);
        Assert.Equal("BRL", options.Profile?.SourceCurrency);
        Assert.Equal(5000, options.Profile?.Amount);
        Assert.True(options.Profile?.IncludeSamples);
    }

    [Fact]
    public void LastOccurrenceWins_InvalidOnesIgnored()
    {
        var options = LaunchOptionsParser.Parse(["--demo", "--range=week", "--range=year", "--range=1w", "-RANGE=5y"], null);

        Assert.Equal(HistoryRange.FiveYears, options.Profile?.ChartRange);
    }

    [Theory]
    [InlineData("--source=XXX")]
    [InlineData("--source=ARS")]
    [InlineData("--amount=1,250")]
    [InlineData("--amount=0")]
    [InlineData("--amount=-5")]
    [InlineData("--favorites=EUR,XXX")]
    [InlineData("--selected=CAD")]
    [InlineData("--range=custom")]
    [InlineData("--samples=yes")]
    [InlineData("--source=")]
    public void InvalidValues_FallBackToSeed(string arg)
    {
        var options = LaunchOptionsParser.Parse(["--demo", arg], null);

        Assert.True(options.Profile is null || options.Profile == DemoProfile.Default, arg);
    }

    [Fact]
    public void Dependencies_FavoritesFilteredBySource_SelectedByFavorites()
    {
        var options = LaunchOptionsParser.Parse(["--demo", "--source=gbp", "--favorites=GBP,JPY,CHF", "--selected=GBP"], null);

        Assert.Equal("GBP", options.Profile?.SourceCurrency);
        Assert.Equal(["JPY", "CHF"], options.Profile?.Favorites);
        Assert.Equal("JPY", options.Profile?.SelectedFavorite);
    }

    [Fact]
    public void ExistingOptions_Unchanged_WithProfile()
    {
        var options = LaunchOptionsParser.Parse(["--demo", "--lang=ja", "--size=440x744", "--source=JPY"], null);

        Assert.Equal(new LaunchOptions(true, "ja", null, 440, 744, DemoScreen.Main), options with { Profile = null });
    }
}
