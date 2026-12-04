using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

/// <summary>
/// Favorites page and dated queries (phase 7b): the page only knows today's cache, so a query with a past date is
/// refused with a clear message, never shown silently at today's rates.
/// </summary>
public class FavoritesRowComposerDatedTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static IReadOnlyList<PaletteRow> Build(string query)
    {
        PaletteContext context = Context();
        return FavoritesRowComposer.Build(PaletteInterpreter.Interpret(query, context, Today), Favorites("USD", "GBP"), context, Rates);
    }

    [Theory]
    [InlineData("250 on 2024-03-01")]
    [InlineData("250 gbp on 2024-03-01")]
    public void Build_DatedQuery_ShowsPastDatesNotSupported(string query)
    {
        IReadOnlyList<PaletteRow> rows = Build(query);

        PaletteRow row = Assert.Single(rows);
        Assert.Equal(PaletteRowKind.Error, row.Kind);
        Assert.Equal("Past dates aren't supported here", row.Title);
        Assert.DoesNotContain(rows, r => r.Kind is PaletteRowKind.Source or PaletteRowKind.Favorite);
    }

    [Fact]
    public void Build_DatedQuery_IsADateClause()
    {
        PaletteIntent intent = PaletteInterpreter.Interpret("250 on 2024-03-01", Context(), Today);
        Assert.Equal(new DateOnly(2024, 3, 1), intent.Query?.AsOf);
        Assert.Equal(PaletteRowKind.Error, Assert.Single(Build("250 on 2024-03-01")).Kind);
    }

    [Fact]
    public void Build_UndatedQuery_StillShowsFavorites()
    {
        IReadOnlyList<PaletteRow> rows = Build("250");
        Assert.Equal([PaletteRowKind.Source, PaletteRowKind.Favorite, PaletteRowKind.Favorite], rows.Select(r => r.Kind));
    }
}
