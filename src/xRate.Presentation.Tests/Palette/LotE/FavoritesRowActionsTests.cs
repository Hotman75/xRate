using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>Lot E (E2, E6) : Historique et Monter / Descendre sur les favoris, après le menu existant.</summary>
public class FavoritesRowActionsTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static IReadOnlyList<PaletteRow> Build(PaletteFavoritesState favorites)
    {
        PaletteContext context = Context();
        IReadOnlyList<PaletteRow> rows = FavoritesRowComposer.Build(PaletteInterpreter.Interpret("250", context, Today), favorites, context, Rates);
        return FavoritesRowActions.Apply(rows, favorites, context);
    }

    [Fact]
    public void Apply_ExistingMenuKept_LotEActionsAppended()
    {
        PaletteContext context = Context();
        PaletteFavoritesState favorites = Favorites("USD", "GBP", "JPY");
        IReadOnlyList<PaletteRow> before = FavoritesRowComposer.Build(PaletteInterpreter.Interpret("250", context, Today), favorites, context, Rates);
        IReadOnlyList<PaletteRow> after = FavoritesRowActions.Apply(before, favorites, context);

        for (int i = 0; i < before.Count; i++)
        {
            Assert.Equal(before[i].Primary, after[i].Primary);
            Assert.Equal(before[i].More, after[i].More.Take(before[i].More.Count));
        }
    }

    [Fact]
    public void Apply_FirstMiddleLast_MoveActions()
    {
        IReadOnlyList<PaletteRow> rows = Build(Favorites("USD", "GBP", "JPY"));
        string[] Extra(Core.Currencies.CurrencyCode code) => rows.Single(r => r.Kind == PaletteRowKind.Favorite && r.Icon == code)
            .More.Where(a => a.Kind is PaletteActionKind.OpenHistory or PaletteActionKind.MoveFavoriteUp or PaletteActionKind.MoveFavoriteDown)
            .Select(a => a.Name).ToArray();

        Assert.Equal(["History", "Move down"], Extra(Usd));
        Assert.Equal(["History", "Move up", "Move down"], Extra(Gbp));
        Assert.Equal(["History", "Move up"], Extra(Jpy));
    }

    [Fact]
    public void Apply_HistoryAction_CarriesPair()
    {
        PaletteAction history = Build(Favorites("USD")).Single(r => r.Kind == PaletteRowKind.Favorite)
            .More.Single(a => a.Kind == PaletteActionKind.OpenHistory);
        Assert.Equal((Eur, Usd), (history.Base!.Value, history.Quote!.Value));
    }

    [Fact]
    public void Apply_Unavailable_NoMove()
    {
        IReadOnlyList<PaletteRow> rows = Build(Unavailable("USD", "GBP"));
        Assert.DoesNotContain(rows, r => r.More.Any(a => a.Kind is PaletteActionKind.MoveFavoriteUp or PaletteActionKind.MoveFavoriteDown));
    }
}
