using xRate.Core.Settings;

namespace xRate.Core.Tests.Settings;

public class FavoritesManagerTests
{
    private static (AppPreferences Prefs, FavoritesManager Manager) Create(string source = "EUR", params string[] favorites)
    {
        var prefs = new AppPreferences { SourceCurrency = source, Favorites = [.. favorites] };
        return (prefs, new FavoritesManager(prefs));
    }

    [Fact]
    public void Add_ValidCode_IsNormalizedAndAppended()
    {
        var (prefs, manager) = Create("EUR", "USD");

        Assert.Equal(AddFavoriteResult.Added, manager.Add(" gbp "));
        Assert.Equal(["USD", "GBP"], prefs.Favorites);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ZZZ")]
    [InlineData("../x")]
    [InlineData("US")]
    public void Add_InvalidCode_IsRejected(string? code)
    {
        var (prefs, manager) = Create("EUR");

        Assert.Equal(AddFavoriteResult.InvalidCode, manager.Add(code));
        Assert.Empty(prefs.Favorites);
    }

    [Fact]
    public void Add_Duplicate_IsRejected()
    {
        var (prefs, manager) = Create("EUR", "USD");

        Assert.Equal(AddFavoriteResult.AlreadyPresent, manager.Add("usd"));
        Assert.Single(prefs.Favorites);
    }

    [Fact]
    public void Add_Source_IsRejected()
    {
        var (prefs, manager) = Create("EUR");

        Assert.Equal(AddFavoriteResult.IsSource, manager.Add("eur"));
        Assert.Empty(prefs.Favorites);
    }

    [Fact]
    public void Add_BeyondLimit_IsRejected()
    {
        string[] twelve = ["USD", "GBP", "CHF", "JPY", "CAD", "AUD", "SEK", "NOK", "DKK", "PLN", "CZK", "HUF"];
        var (prefs, manager) = Create("EUR", twelve);
        Assert.Equal(AppPreferences.MaxFavorites, prefs.Favorites.Count);
        Assert.False(manager.CanAdd);

        Assert.Equal(AddFavoriteResult.LimitReached, manager.Add("CNY"));
        Assert.Equal(AppPreferences.MaxFavorites, prefs.Favorites.Count);
    }

    [Fact]
    public void Remove_ExistingAndMissing()
    {
        var (prefs, manager) = Create("EUR", "USD", "GBP");

        Assert.True(manager.Remove("usd"));
        Assert.False(manager.Remove("JPY"));
        Assert.Equal(["GBP"], prefs.Favorites);
    }

    [Fact]
    public void Remove_SelectedFavorite_SelectsFirst()
    {
        var (prefs, manager) = Create("EUR", "USD", "GBP", "JPY");
        manager.Select("GBP");

        manager.Remove("GBP");

        Assert.Equal("USD", prefs.SelectedFavorite);
        Assert.Equal("USD", manager.EffectiveSelected);
    }

    [Fact]
    public void Remove_LastFavorite_ClearsSelection()
    {
        var (prefs, manager) = Create("EUR", "USD");
        manager.Select("USD");

        manager.Remove("USD");

        Assert.Null(prefs.SelectedFavorite);
        Assert.Null(manager.EffectiveSelected);
    }

    [Theory]
    [InlineData(0, 2, new[] { "GBP", "JPY", "USD" })]
    [InlineData(2, 0, new[] { "JPY", "USD", "GBP" })]
    [InlineData(1, 1, new[] { "USD", "GBP", "JPY" })]
    public void Move_Reorders(int from, int to, string[] expected)
    {
        var (prefs, manager) = Create("EUR", "USD", "GBP", "JPY");

        Assert.True(manager.Move(from, to));
        Assert.Equal(expected, prefs.Favorites);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 3)]
    [InlineData(3, 0)]
    public void Move_OutOfRange_IsRejected(int from, int to)
    {
        var (prefs, manager) = Create("EUR", "USD", "GBP", "JPY");

        Assert.False(manager.Move(from, to));
        Assert.Equal(["USD", "GBP", "JPY"], prefs.Favorites);
    }

    [Fact]
    public void Select_OnlyAcceptsFavorites()
    {
        var (prefs, manager) = Create("EUR", "USD", "GBP");
        Assert.Equal("USD", manager.EffectiveSelected);

        Assert.True(manager.Select("gbp"));
        Assert.False(manager.Select("JPY"));
        Assert.Equal("GBP", prefs.SelectedFavorite);
        Assert.Equal("GBP", manager.EffectiveSelected);
    }

    [Fact]
    public void SetSource_FavoriteBecomesSource_SwapsWithOldSource()
    {
        var (prefs, manager) = Create("EUR", "USD", "GBP", "JPY");
        manager.Select("GBP");

        Assert.True(manager.SetSource("GBP"));

        Assert.Equal("GBP", prefs.SourceCurrency);
        Assert.Equal(["USD", "EUR", "JPY"], prefs.Favorites);
        Assert.Equal("EUR", prefs.SelectedFavorite);
    }

    [Fact]
    public void SetSource_NonFavorite_KeepsFavorites()
    {
        var (prefs, manager) = Create("EUR", "USD", "GBP");

        Assert.True(manager.SetSource("chf"));

        Assert.Equal("CHF", prefs.SourceCurrency);
        Assert.Equal(["USD", "GBP"], prefs.Favorites);
    }

    [Fact]
    public void SetSource_FavoriteInCompareSelection_ReplacedByTheOldSource()
    {
        var (prefs, manager) = Create("EUR", "USD", "GBP", "JPY");
        prefs.CompareSelection = ["USD", "gbp"];

        Assert.True(manager.SetSource("GBP"));

        Assert.Equal(["USD", "EUR"], prefs.CompareSelection);
    }

    [Fact]
    public void SetSource_CompareSelectionNull_StaysNull()
    {
        var (prefs, manager) = Create("EUR", "USD", "GBP");

        Assert.True(manager.SetSource("GBP"));

        Assert.Null(prefs.CompareSelection);
    }

    [Fact]
    public void SetSource_NonFavorite_KeepsTheCompareSelection()
    {
        var (prefs, manager) = Create("EUR", "USD", "GBP");
        prefs.CompareSelection = ["GBP"];

        Assert.True(manager.SetSource("CHF"));

        Assert.Equal(["GBP"], prefs.CompareSelection);
    }

    [Fact]
    public void Remove_DropsTheCodeFromTheCompareSelection()
    {
        var (prefs, manager) = Create("EUR", "USD", "GBP", "JPY");
        prefs.CompareSelection = ["usd", "JPY"];

        Assert.True(manager.Remove("USD"));

        Assert.Equal(["JPY"], prefs.CompareSelection);
    }

    [Fact]
    public void Remove_CompareSelectionNull_StaysNull()
    {
        var (prefs, manager) = Create("EUR", "USD", "GBP");

        Assert.True(manager.Remove("USD"));

        Assert.Null(prefs.CompareSelection);
    }

    [Fact]
    public void SetSource_Invalid_IsRejected()
    {
        var (prefs, manager) = Create("EUR", "USD");

        Assert.False(manager.SetSource("ZZZ"));
        Assert.Equal("EUR", prefs.SourceCurrency);
    }

    [Fact]
    public void Normalize_RepairsList()
    {
        var prefs = new AppPreferences
        {
            SourceCurrency = "bad",
            Favorites = ["usd", "USD", "EUR", "ZZZ", null!, "gbp"],
            SelectedFavorite = "CHF"
        };

        new FavoritesManager(prefs).Normalize();

        Assert.Equal("EUR", prefs.SourceCurrency);
        Assert.Equal(["USD", "GBP"], prefs.Favorites);
        Assert.Equal("USD", prefs.SelectedFavorite);
    }

    [Fact]
    public void Normalize_AppliesLimit()
    {
        var prefs = new AppPreferences
        {
            SourceCurrency = "EUR",
            Favorites = ["USD", "GBP", "CHF", "JPY", "CAD", "AUD", "SEK", "NOK", "DKK", "PLN", "CZK", "HUF", "CNY", "INR"]
        };

        new FavoritesManager(prefs).Normalize();

        Assert.Equal(AppPreferences.MaxFavorites, prefs.Favorites.Count);
        Assert.DoesNotContain("CNY", prefs.Favorites);
    }
}
