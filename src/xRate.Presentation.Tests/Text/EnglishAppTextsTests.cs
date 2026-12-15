using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Core.Text;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Text;

public class EnglishAppTextsTests
{
    private readonly EnglishAppTexts _texts = EnglishAppTexts.Instance;

    [Fact]
    public void Texts_MatchSpecification()
    {
        Assert.Equal("Copied", _texts.Copied);
        Assert.Equal("Amount in USD", _texts.AmountIn("USD"));
        Assert.Equal("Result: 190.00 EUR", _texts.ComputedAmount("190.00", "EUR"));
        Assert.Equal("100 USD equals 91.17 EUR", _texts.AmountEquals("100", "USD", "91.17", "EUR"));
        Assert.Equal("Edit amount", _texts.EditAmount);
        Assert.Equal("Copy amount", _texts.CopyAmount);
        Assert.Equal("Copy amount and code", _texts.CopyAmountWithCode);
        Assert.Equal("Copy rate", _texts.CopyRate);
        Assert.Equal("Invalid amount", _texts.InvalidAmount);
        Assert.Equal("Can't divide by zero", _texts.DivisionByZero);
        Assert.Equal("Invalid expression", _texts.InvalidExpression);
        Assert.Equal("Amount too high", _texts.AmountTooHigh);
    }

    [Fact]
    public void Sync_IsCoreEnglishTexts() => Assert.Same(EnglishSyncTexts.Instance, _texts.Sync);

    [Fact]
    public void MainScreenTexts_MatchSpecification()
    {
        Assert.Equal("Favorites", _texts.FavoritesHeader);
        Assert.Equal("5", _texts.FavoritesCount(5));
        Assert.Equal("1 currency", _texts.FavoritesCountAccessible(1));
        Assert.Equal("12 currencies", _texts.FavoritesCountAccessible(12));
        Assert.Equal("0 currencies", _texts.FavoritesCountAccessible(0));
        Assert.Equal("No favorites yet", _texts.NoFavoritesTitle);
        Assert.False(string.IsNullOrWhiteSpace(_texts.NoFavoritesHelp));
        Assert.Equal("You can have up to 12 favorites", _texts.FavoritesLimitReached(AppPreferences.MaxFavorites));
        Assert.Equal("You can show up to 5 temporary currencies. Remove one or add it to favorites.", _texts.TemporaryLimitReached(5));
        Assert.Equal("Add USD to favorites", _texts.AddToFavoritesNamed("USD"));
        Assert.Equal("Remove USD from the list", _texts.RemoveTemporaryNamed("USD"));
        Assert.Equal("not in favorites", _texts.NotInFavorites);
        Assert.Equal("USD added to favorites", _texts.FavoriteAdded("USD"));
        Assert.Equal("from USD", _texts.FromCode("USD"));
        Assert.Equal("Copy amount in USD", _texts.CopyAmountIn("USD"));
        Assert.Equal("Click to edit amount", _texts.ClickToEditAmount);
        Assert.Equal("EUR to USD history chart", _texts.HistoryChartName("EUR", "USD"));
        Assert.Equal("Move up", _texts.MoveUp);
        Assert.Equal("Move down", _texts.MoveDown);
        Assert.Equal("Remove", _texts.Remove);
    }

    [Fact]
    public void ChartCardTexts_MatchSpecification()
    {
        Assert.Equal("Show chart", _texts.ShowChart);
        Assert.Equal("Hide chart", _texts.HideChart);
        Assert.Equal("History unavailable", _texts.HistoryUnavailable);
    }

    [Fact]
    public void FavoriteRowAccessibleName_IncludesChangeWhenPresent()
    {
        var change = _texts.ChangeAccessible(TrendDirection.Up, "0.4 %");

        Assert.Equal("USD, US dollar, 1 371.13, up 0.4 %", _texts.FavoriteRowAccessibleName("USD", "US dollar", "1 371.13", change));
        Assert.Equal("USD, US dollar, 1 371.13", _texts.FavoriteRowAccessibleName("USD", "US dollar", "1 371.13", null));
        Assert.Equal("USD, US dollar, 1 371.13", _texts.FavoriteRowAccessibleName("USD", "US dollar", "1 371.13", ""));
    }

    [Theory]
    [InlineData(TrendDirection.Up, "up 0.4 %")]
    [InlineData(TrendDirection.Down, "down 0.4 %")]
    [InlineData(TrendDirection.Flat, "unchanged")]
    public void ChangeAccessible_SpeaksDirection(TrendDirection direction, string expected) =>
        Assert.Equal(expected, _texts.ChangeAccessible(direction, "0.4 %"));

    [Theory]
    [InlineData(HistoryRange.Week, "1W", "1 week")]
    [InlineData(HistoryRange.Month, "1M", "1 month")]
    [InlineData(HistoryRange.Year, "1Y", "1 year")]
    [InlineData(HistoryRange.FiveYears, "5Y", "5 years")]
    public void Ranges_HaveShortAndAccessibleLabels(HistoryRange range, string shortLabel, string accessibleName)
    {
        Assert.Equal(shortLabel, _texts.RangeShortLabel(range));
        Assert.Equal(accessibleName, _texts.RangeAccessibleName(range));
    }

    [Fact]
    public void DefaultPairTexts_MatchSpecification()
    {
        Assert.Equal("Set as default pair", _texts.SetDefaultPair);
        Assert.Equal("Reset to default pair", _texts.ResetDefaultPair);
        Assert.Equal("EUR to USD saved as default pair", _texts.DefaultPairSaved("EUR", "USD"));
        Assert.Equal("Back to default pair, EUR to USD", _texts.DefaultPairRestored("EUR", "USD"));
        Assert.Equal("Can't restore the default pair: favorites are full", _texts.DefaultPairFavoritesFull);
    }
}
