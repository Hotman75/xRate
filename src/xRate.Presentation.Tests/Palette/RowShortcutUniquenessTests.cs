using xRate.Core.Currencies;
using xRate.Presentation.Conversions;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;
using static xRate.Presentation.Tests.Palette.Results.ResultFixtures;

namespace xRate.Presentation.Tests.Palette;

/// <summary>
/// Shortcuts of the rows of every page: the first menu entry (Ctrl+Enter) keeps its action and has no shortcut, a row
/// never holds the same shortcut twice, only catalog shortcuts are used, each on the action of the plan.
/// </summary>
public class RowShortcutUniquenessTests
{
    private static readonly ReceiptRatesInfo Info =
        new(new DateOnly(2026, 12, 4), "Frankfurter", new DateTimeOffset(2026, 12, 5, 14, 30, 0, TimeSpan.FromHours(1)));

    private static IReadOnlyList<PaletteRow> MainResult(string text, PaletteFavoritesState favorites)
    {
        PaletteIntent intent = Interpret(text);
        return PaletteResultComposer.Compose(intent, Context(), Live(intent), null, favorites, withPairActions: true, Info).Rows;
    }

    private static IReadOnlyList<PaletteRow> Home() =>
        HomeSectionsComposer.Apply(HomeLinksComposer.Apply(ConversionRowComposer.Home(Context(), 1.0968), Context()), Context());

    private static IReadOnlyList<PaletteRow> FavoritesPage(PaletteFavoritesState favorites)
    {
        PaletteContext context = Context();
        IReadOnlyList<PaletteRow> rows = FavoritesRowComposer.Build(PaletteInterpreter.Interpret("250", context, Today), favorites, context, Rates);
        return FavoritesRowActions.Apply(rows, favorites, context);
    }

    private static IReadOnlyList<PaletteRow> Catalog(PaletteFavoritesState favorites) =>
        CatalogRowComposer.Build(
            [
                new CurrencyInfo(Usd, "US Dollar", CurrencyKind.Fiat, "$"),
                new CurrencyInfo(Gbp, "British Pound", CurrencyKind.Fiat, "£"),
                new CurrencyInfo(Btc, "Bitcoin", CurrencyKind.Crypto, null),
            ],
            favorites,
            Context());

    public static TheoryData<string> Pages() => ["main single", "main several", "main terms", "main error", "home", "favorites", "catalog"];

    private static IReadOnlyList<PaletteRow> RowsOf(string page) => page switch
    {
        "main single" => MainResult("100 eur to usd", Favorites("USD", "GBP")),
        "main several" => MainResult("250 eur to usd, gbp, jpy", Favorites("USD")),
        "main terms" => MainResult("100 usd + 50 gbp in eur", Favorites("USD")),
        "main error" => MainResult("100 eur to xyz", Favorites("USD")),
        "home" => Home(),
        "favorites" => FavoritesPage(Favorites("USD", "GBP", "JPY")),
        "catalog" => Catalog(Favorites("USD")),
        _ => throw new ArgumentOutOfRangeException(nameof(page)),
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public void FirstMenuEntry_HasNoShortcut(string page)
    {
        Assert.All(RowsOf(page).Where(r => r.More.Count > 0), r => Assert.Null(r.More[0].Shortcut));
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void NoRow_HoldsTheSameShortcutTwice(string page)
    {
        foreach (PaletteRow row in RowsOf(page))
        {
            var shortcuts = row.More.Where(a => a.Shortcut is not null).Select(a => a.Shortcut!.Value).ToList();
            Assert.True(shortcuts.Count == shortcuts.Distinct().Count(), $"{page} / {row.Title}: {string.Join(", ", shortcuts)}");
        }
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void OnlyCatalogShortcuts_AreUsed(string page)
    {
        foreach (PaletteRow row in RowsOf(page))
        {
            Assert.All(row.More.Where(a => a.Shortcut is not null), a => Assert.Contains(a.Shortcut!.Value, PaletteShortcuts.All));
        }
    }

    [Fact]
    public void MainResult_FirstEntryStaysSupportedCurrencies()
    {
        IReadOnlyList<PaletteRow> rows = MainResult("100 eur to usd", Favorites("USD", "GBP"));
        Assert.All(rows, r => Assert.Equal(PaletteActionKind.OpenCatalog, r.More[0].Kind));
        Assert.All(Home().Where(r => r.More.Count > 0), r => Assert.Equal(PaletteActionKind.OpenCatalog, r.More[0].Kind));
    }

    [Fact]
    public void FavoriteRows_FirstEntryStaysCopyWithCode()
    {
        IReadOnlyList<PaletteRow> rows = FavoritesPage(Favorites("USD", "GBP", "JPY"));
        Assert.All(rows.Where(r => r.Kind is PaletteRowKind.Favorite or PaletteRowKind.Source), r => Assert.Equal("Copy with code", r.More[0].Name));
    }

    [Fact]
    public void MainResult_ShortcutsOnThePlannedActions()
    {
        PaletteRow result = MainResult("100 eur to usd", Favorites("GBP"))[0];

        Assert.Equal(PaletteShortcuts.CopyRate, Single(result, "Copy Rate").Shortcut);
        Assert.Equal(PaletteShortcuts.CopySentence, Single(result, "Copy sentence").Shortcut);
        Assert.Null(Single(result, "Copy receipt").Shortcut);
        Assert.Equal(PaletteShortcuts.CreateAlert, Single(result, "Create alert").Shortcut);
        Assert.Equal(PaletteShortcuts.SwapCurrencies, Single(result, "Swap currencies").Shortcut);
        Assert.Equal(PaletteShortcuts.History, Single(result, "History").Shortcut);
        Assert.Equal(PaletteShortcuts.ToggleFavorite, Single(result, "Add to favorites").Shortcut);
        Assert.Equal(PaletteShortcuts.RefreshRates, Single(result, "Refresh rates").Shortcut);
        Assert.Equal(PaletteShortcuts.DesktopApp, Single(result, "Desktop App").Shortcut);
        Assert.Null(Single(result, "Supported Currencies").Shortcut);
        Assert.Null(Single(result, "Settings").Shortcut);
    }

    [Fact]
    public void FavoriteRows_MoveShortcuts_AndCriticalRemoveWithoutShortcut()
    {
        PaletteRow middle = FavoritesPage(Favorites("USD", "GBP", "JPY")).Single(r => r.Kind == PaletteRowKind.Favorite && r.Icon == Gbp);

        Assert.Equal(PaletteShortcuts.MoveUp, Single(middle, "Move up").Shortcut);
        Assert.Equal(PaletteShortcuts.MoveDown, Single(middle, "Move down").Shortcut);
        PaletteAction remove = Single(middle, "Remove from favorites");
        // A repeated Ctrl+Shift+F would remove the next favorite, which takes the selection.
        Assert.Null(remove.Shortcut);
        Assert.True(remove.IsCritical);
        Assert.DoesNotContain(middle.More, a => a.IsCritical && a.Kind != PaletteActionKind.RemoveFavorite);
    }

    [Fact]
    public void AddToFavorites_IsNotCritical()
    {
        PaletteRow gbp = Catalog(Favorites("USD")).Single(r => r.Icon == Gbp);
        PaletteAction add = Single(gbp, "Add to favorites");
        Assert.False(add.IsCritical);
        Assert.Equal(PaletteShortcuts.ToggleFavorite, add.Shortcut);
    }

    [Fact]
    public void RemoveFromFavorites_KeepsItsShortcut_OutsideTheFavoritesPage()
    {
        PaletteRow gbp = Catalog(Favorites("USD", "GBP")).Single(r => r.Icon == Gbp);
        PaletteAction remove = Single(gbp, "Remove from favorites");
        Assert.True(remove.IsCritical);
        Assert.Equal(PaletteShortcuts.ToggleFavorite, remove.Shortcut);
    }

    private static PaletteAction Single(PaletteRow row, string name) => Assert.Single(row.More, a => a.Name == name);
}
