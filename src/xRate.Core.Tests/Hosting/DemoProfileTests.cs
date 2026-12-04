using xRate.Core.Hosting;
using xRate.Core.History;
using xRate.Core.Parsing;
using xRate.Core.Settings;

namespace xRate.Core.Tests.Hosting;

/// <summary>Phase 9, contrat gelé §12.1 : validation et retombées du profil de démo.</summary>
public sealed class DemoProfileTests
{
    [Fact]
    public void Default_IsExactlyTheSeed()
    {
        var p = DemoProfile.Default;

        Assert.Equal(DemoPreferencesSeed.SourceCurrency, p.SourceCurrency);
        Assert.Equal(DemoPreferencesSeed.AmountText, p.AmountText);
        Assert.Equal(1250, p.Amount);
        Assert.Equal(DemoPreferencesSeed.Favorites, p.Favorites);
        Assert.Equal(DemoPreferencesSeed.SelectedFavorite, p.SelectedFavorite);
        Assert.Equal(HistoryRange.Month, p.ChartRange);
        Assert.False(p.IncludeSamples);
        Assert.Equal(DemoProfile.Default, DemoProfile.Create());
    }

    [Theory]
    [InlineData("jpy", "JPY")]
    [InlineData(" Usd ", "USD")]
    [InlineData("XAU", "XAU")]
    [InlineData("btc", "BTC")]
    public void Source_ValidAndPriced_IsUpperCased(string text, string expected)
    {
        Assert.True(DemoProfile.TryParseSource(text, out var code));
        Assert.Equal(expected, code);
        Assert.Equal(expected, DemoProfile.Create(source: text).SourceCurrency);
    }

    [Theory]
    [InlineData("")]
    [InlineData("XXX")]   // valide mais non coté
    [InlineData("ARS")]   // dans le catalogue, pas dans les 28 devises de démo
    [InlineData("E1R")]
    [InlineData("US")]
    [InlineData(null)]
    public void Source_Invalid_FallsBackToEur(string? text)
    {
        Assert.False(DemoProfile.TryParseSource(text, out _));
        Assert.Equal("EUR", DemoProfile.Create(source: text).SourceCurrency);
    }

    [Theory]
    [InlineData("1250", 1250, "1250")]
    [InlineData("100000", 100000, "100000")]
    [InlineData("12.5", 12.5, "12.5")]
    [InlineData("1000000000000", 1e12, "1000000000000")]
    public void Amount_Valid(string text, double expected, string expectedText)
    {
        Assert.True(DemoProfile.TryParseAmount(text, out double amount));
        Assert.Equal(expected, amount);

        var p = DemoProfile.Create(amount: amount);
        Assert.Equal(expected, p.Amount);
        Assert.Equal(expectedText, p.AmountText);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("+5")]
    [InlineData("1,250")]
    [InlineData("1 250")]
    [InlineData("12,5")]
    [InlineData("1e3")]
    [InlineData("10+5")]
    [InlineData(".5")]
    [InlineData("5.")]
    [InlineData("1.2.3")]
    [InlineData("1000000000001")]
    [InlineData("abc")]
    [InlineData("")]
    public void Amount_Invalid_IsRejected(string text)
    {
        Assert.False(DemoProfile.TryParseAmount(text, out _));
    }

    [Theory]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(2e12)]
    public void Create_InvalidAmount_FallsBackToSeed(double amount)
    {
        var p = DemoProfile.Create(amount: amount);

        Assert.Equal(1250, p.Amount);
        Assert.Equal("1250", p.AmountText);
    }

    [Theory]
    [InlineData("0.001")]
    [InlineData("0.009")]
    [InlineData("0.0099999")]
    public void Amount_BelowOneCent_IsIgnoredLikeAnInvalidValue(string text)
    {
        Assert.False(DemoProfile.TryParseAmount(text, out _));

        double value = double.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        var p = DemoProfile.Create(amount: value);
        Assert.Equal(1250, p.Amount);
        Assert.Equal("1250", p.AmountText);
    }

    [Fact]
    public void Amount_OneCent_IsAccepted()
    {
        Assert.True(DemoProfile.TryParseAmount("0.01", out double amount));
        Assert.Equal(0.01, amount);
        Assert.Equal("0.01", DemoProfile.Create(amount: amount).AmountText);
    }

    [Fact]
    public void Favorites_ParsedTrimmedAndDeduplicated()
    {
        Assert.True(DemoProfile.TryParseFavorites(" eur , GBP,jpy,EUR ", out var codes));
        Assert.Equal(["EUR", "GBP", "JPY"], codes);
    }

    [Theory]
    [InlineData("EUR,XXX")]
    [InlineData("EUR,,GBP")]
    [InlineData("EUR,ARS")]
    [InlineData("")]
    [InlineData(",")]
    public void Favorites_OneInvalidCode_RejectsTheWholeList(string text)
    {
        Assert.False(DemoProfile.TryParseFavorites(text, out _));
    }

    [Fact]
    public void Create_FavoritesLoseTheSource()
    {
        var p = DemoProfile.Create(source: "USD", favorites: ["EUR", "USD", "GBP"]);

        Assert.Equal(["EUR", "GBP"], p.Favorites);
    }

    [Fact]
    public void Create_FavoritesEmptyAfterFiltering_FallBackToSeedWithoutSource()
    {
        var p = DemoProfile.Create(source: "USD", favorites: ["USD"]);

        Assert.Equal(["GBP", "JPY", "CHF", "XAU"], p.Favorites);
        Assert.Equal("GBP", p.SelectedFavorite); // USD absente : 1re favorite
    }

    [Fact]
    public void Create_TooManyFavorites_FallBackToSeed()
    {
        string[] thirteen = ["USD", "GBP", "JPY", "CHF", "CAD", "AUD", "NZD", "CNY", "HKD", "SGD", "KRW", "INR", "BRL"];

        Assert.Equal(DemoPreferencesSeed.Favorites, DemoProfile.Create(favorites: thirteen).Favorites);
        Assert.Equal(12, DemoProfile.Create(favorites: thirteen[..12]).Favorites.Count);
        // 13 codes dont la source : 12 après filtrage, acceptés.
        Assert.Equal(12, DemoProfile.Create(source: "USD", favorites: thirteen).Favorites.Count);
    }

    [Fact]
    public void Create_SeedFavorites_LoseTheSource()
    {
        var p = DemoProfile.Create(source: "JPY");

        Assert.Equal(["USD", "GBP", "CHF", "XAU"], p.Favorites);
        Assert.Equal("USD", p.SelectedFavorite);
    }

    [Theory]
    [InlineData("gbp", "GBP")]
    [InlineData("CAD", "USD")]    // absente des favorites finales : USD
    [InlineData("XXX", "USD")]
    [InlineData(null, "USD")]
    public void Create_Selected_MustBeAFinalFavorite(string? selected, string expected)
    {
        Assert.Equal(expected, DemoProfile.Create(selected: selected).SelectedFavorite);
    }

    [Fact]
    public void Create_Selected_WithoutUsd_IsFirstFavorite()
    {
        var p = DemoProfile.Create(favorites: ["EUR", "GBP"], source: "JPY", selected: "CHF");

        Assert.Equal("EUR", p.SelectedFavorite);
    }

    [Theory]
    [InlineData("week", HistoryRange.Week)]
    [InlineData("MONTH", HistoryRange.Month)]
    [InlineData("Year", HistoryRange.Year)]
    [InlineData("5y", HistoryRange.FiveYears)]
    [InlineData("5Y", HistoryRange.FiveYears)]
    public void Range_Valid(string text, HistoryRange expected)
    {
        Assert.True(DemoProfile.TryParseRange(text, out var range));
        Assert.Equal(expected, range);
    }

    [Theory]
    [InlineData("1w")]
    [InlineData("custom")]
    [InlineData("1y")]
    [InlineData("")]
    [InlineData(null)]
    public void Range_Invalid_IsRejected(string? text)
    {
        Assert.False(DemoProfile.TryParseRange(text, out _));
    }

    [Fact]
    public void Create_UndefinedRange_FallsBackToMonth()
    {
        Assert.Equal(HistoryRange.Month, DemoProfile.Create(range: (HistoryRange)42).ChartRange);
    }

    [Fact]
    public void Create_EachOptionIsIndependent()
    {
        var p = DemoProfile.Create(source: "XXX", amount: 100000, favorites: ["NOPE"], selected: "GBP", range: HistoryRange.Year);

        Assert.Equal("EUR", p.SourceCurrency);
        Assert.Equal(100000, p.Amount);
        Assert.Equal(DemoPreferencesSeed.Favorites, p.Favorites);
        Assert.Equal("GBP", p.SelectedFavorite);
        Assert.Equal(HistoryRange.Year, p.ChartRange);
    }

    [Fact]
    public void Equality_ComparesFavoritesContent()
    {
        var a = DemoProfile.Create(source: "JPY", favorites: ["USD", "EUR"], includeSamples: true);
        var b = DemoProfile.Create(source: "jpy", favorites: ["usd", "eur"], includeSamples: true);

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, DemoProfile.Create(source: "JPY", favorites: ["USD", "EUR"], includeSamples: false));
    }

    [Fact]
    public void WithAmountText_ReplacesOnlyTheText()
    {
        var p = DemoProfile.Create(amount: 12.5);
        var q = p.WithAmountText("12,5");

        Assert.Equal("12,5", q.AmountText);
        Assert.Equal(12.5, q.Amount);
        Assert.Equal(p.Favorites, q.Favorites);
        Assert.Equal("12.5", p.AmountText); // l'original n'est pas modifié
        Assert.Throws<ArgumentException>(() => p.WithAmountText(" "));
    }

    [Theory]
    [MemberData(nameof(LanguageProfiles))]
    public void StoreLanguageProfiles_AreAcceptedAsIs(string source, double amount, string[] favorites)
    {
        var p = DemoProfile.Create(source, amount, favorites, favorites[0]);

        Assert.Equal(source, p.SourceCurrency);
        Assert.Equal(amount, p.Amount);
        Assert.Equal(favorites, p.Favorites);
        Assert.Equal(favorites[0], p.SelectedFavorite);
        Assert.True(p.Amount <= AmountLimits.MaxAbsoluteAmount);
        Assert.InRange(p.Favorites.Count, 1, AppPreferences.MaxFavorites);
    }

    /// <summary>Profils par langue de PHASE9.md §2.2.</summary>
    public static TheoryData<string, double, string[]> LanguageProfiles => new()
    {
        { "USD", 1250, ["EUR", "GBP", "JPY", "CAD", "XAU"] },
        { "EUR", 1250, ["USD", "GBP", "CHF", "JPY", "XAU"] },
        { "EUR", 1250, ["USD", "CHF", "GBP", "PLN", "XAU"] },
        { "EUR", 1250, ["USD", "MXN", "GBP", "JPY", "XAU"] },
        { "BRL", 5000, ["USD", "EUR", "GBP", "JPY", "BTC"] },
        { "JPY", 100000, ["USD", "EUR", "CNY", "KRW", "XAU"] },
        { "CNY", 10000, ["USD", "EUR", "JPY", "HKD", "XAU"] },
    };
}
