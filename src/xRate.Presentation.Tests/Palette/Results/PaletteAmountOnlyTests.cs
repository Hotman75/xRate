using xRate.Core.Currencies;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;
using static xRate.Presentation.Tests.Palette.Results.ResultFixtures;

namespace xRate.Presentation.Tests.Palette.Results;

public class PaletteAmountOnlyTests
{
    [Fact]
    public void AmountOnly_ConvertsFromTheFavoritesSourceToTheFavorites()
    {
        PaletteIntent intent = PaletteAmountOnly.ToFavorites(Interpret("100"), Favorites("EUR", "USD", "GBP", "JPY"), Context());

        Assert.Equal(PaletteIntentKind.Convert, intent.Kind);
        Assert.Equal(Eur, intent.Query!.Terms[0].Currency);
        Assert.Equal(Usd, intent.Query.Target);
        Assert.Equal(["GBP", "JPY"], intent.Query.ExtraTargets.Select(c => c.Value));
    }

    [Fact]
    public void AmountOnly_AtMostFiveTargets()
    {
        var favorites = Favorites("USD", "GBP", "JPY", "CHF", "BTC", "TRY", "XAU");

        PaletteIntent intent = PaletteAmountOnly.ToFavorites(Interpret("100"), favorites, Context());

        Assert.Equal(5, 1 + intent.Query!.ExtraTargets.Count);
    }

    [Fact]
    public void NamedCurrency_IsLeftAsIs()
    {
        PaletteIntent original = Interpret("100 usd");

        Assert.Same(original, PaletteAmountOnly.ToFavorites(original, Favorites("USD", "GBP"), Context()));
    }

    [Fact]
    public void NoFavoriteBesidesTheSource_IsLeftAsIs()
    {
        PaletteIntent original = Interpret("100");
        var favorites = new PaletteFavoritesState(true, Eur, [Eur], 12);

        Assert.Same(original, PaletteAmountOnly.ToFavorites(original, favorites, Context()));
    }

    [Fact]
    public void AmountOnly_ComposesOneRowPerFavorite()
    {
        PaletteIntent intent = PaletteAmountOnly.ToFavorites(Interpret("100"), Favorites("USD", "GBP"), Context());

        var result = PaletteResultComposer.Compose(intent, Context(), Live(intent), null, Favorites("USD", "GBP"), false);

        Assert.Equal([CurrencyCode.Parse("USD"), CurrencyCode.Parse("GBP")], result.TargetRows.Select(r => r.Icon!.Value));
    }
}
