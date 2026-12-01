using xRate.Core.Settings;
using xRate.Presentation.Palette;

namespace xRate.Presentation.Tests.Palette;

public class FavoritesChangeFilterTests
{
    private static AppPreferences Prefs(string source = "EUR", string? selected = null, params string[] favorites) =>
        new() { SourceCurrency = source, SelectedFavorite = selected, Favorites = [.. favorites] };

    [Fact]
    public void Update_WithoutPrime_ReportsFirstState()
    {
        var filter = new FavoritesChangeFilter();
        Assert.True(filter.Update(Prefs(), available: true));
        Assert.False(filter.Update(Prefs(), available: true));
    }

    [Fact]
    public void Update_UnrelatedFields_Ignored()
    {
        var filter = new FavoritesChangeFilter();
        filter.Prime(Prefs("EUR", "USD", "USD", "GBP"), available: true);

        var other = Prefs("EUR", "USD", "USD", "GBP");
        other.Theme = AppTheme.Dark;
        other.LastAmountText = "250";
        other.IsChartExpanded = false;

        Assert.False(filter.Update(other, available: true));
    }

    [Fact]
    public void Update_FavoritesOrderSourceSelectedOrAvailability_Reported()
    {
        var filter = new FavoritesChangeFilter();
        filter.Prime(Prefs("EUR", "USD", "USD", "GBP"), available: true);

        Assert.True(filter.Update(Prefs("EUR", "USD", "GBP", "USD"), available: true));
        Assert.True(filter.Update(Prefs("CHF", "USD", "GBP", "USD"), available: true));
        Assert.True(filter.Update(Prefs("CHF", "GBP", "GBP", "USD"), available: true));
        Assert.True(filter.Update(Prefs("CHF", "GBP", "GBP", "USD"), available: false));
        Assert.False(filter.Update(Prefs("chf", "gbp", "gbp", "usd"), available: false));
    }
}
