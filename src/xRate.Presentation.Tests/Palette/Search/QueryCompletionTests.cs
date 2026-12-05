using xRate.Core.Currencies;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Search;

/// <summary>Completion of the last currency word of the query (codes only, favorites first).</summary>
public class QueryCompletionTests
{
    private static readonly CurrencyCode Usdt = CurrencyCode.Parse("USDT");
    private static readonly CurrencyCode Aud = CurrencyCode.Parse("AUD");
    private static readonly CurrencyCode Top = CurrencyCode.Parse("TOP");
    private static readonly CurrencyCode Inr = CurrencyCode.Parse("INR");
    private static readonly CurrencyCode Uah = CurrencyCode.Parse("UAH");

    private static readonly IReadOnlyList<CurrencyInfo> Catalog =
    [
        Info(Aud), Info(Eur), Info(Gbp), Info(Inr), Info(Top), Info(Uah), Info(Usd), Info(Usdt),
    ];

    private static CurrencyInfo Info(CurrencyCode code) => new(code, code.Value, CurrencyKind.Fiat, null);

    private static string? Suggest(string? query, params CurrencyCode[] favorites) => QueryCompletion.Suggest(query, favorites, Catalog);

    [Theory]
    [InlineData("100 us", "100 usd")]
    [InlineData("100 US", "100 USD")]
    [InlineData("100 Us", "100 Usd")]
    [InlineData("100us", "100usd")]
    [InlineData("100 eur to gb", "100 eur to gbp")]
    [InlineData("100 usd + 50 eu", "100 usd + 50 eur")]
    public void Suggest_CompletesTheLastWordFromTheCatalog(string query, string expected)
    {
        Assert.Equal(expected, Suggest(query));
    }

    [Fact]
    public void Suggest_FavoritesFirst()
    {
        Assert.Equal("100 usd", Suggest("100 us"));
        Assert.Equal("100 usdt", Suggest("100 us", Usdt));
        Assert.Null(Suggest("100 usd", Usdt)); // "usd" is already a code
    }

    [Fact]
    public void Suggest_FavoriteOutsideTheCatalog_StillCompleted()
    {
        Assert.Equal("100 chf", QueryCompletion.Suggest("100 ch", [Chf], Catalog));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("100")]
    [InlineData("100 us ")] // word finished
    [InlineData("100 u")] // too short
    [InlineData("100 usd")] // already a code
    [InlineData("100 eur to usd")]
    [InlineData("100 usdt")]
    [InlineData("100 qq")] // no code starts with it
    [InlineData("100 usd to")] // connector, not the start of TOP
    [InlineData("100 usd in")] // connector, not the start of INR
    [InlineData("100 usd en")]
    [InlineData("100 usd to eur au")] // date clause, not the start of AUD
    [InlineData("100 usd to eur on 2024-03-01")]
    public void Suggest_NothingToComplete(string? query)
    {
        Assert.Null(Suggest(query));
    }

    [Fact]
    public void Suggest_CurrencyName_NotCompleted()
    {
        CurrencyCode yenx = CurrencyCode.Parse("YENX");
        Assert.Null(QueryCompletion.Suggest("100 yen", [], [Info(yenx)]));
    }

    [Fact]
    public void Apply_ReplaceQueryRow_SuggestsItsQuery_OtherRowsTheCompletion()
    {
        var example = new PaletteRow(
            PaletteRowKind.Hint, "250 eur to usd", string.Empty, null,
            new PaletteAction(PaletteActionKind.ReplaceQuery, "250 eur to usd", "250 eur to usd"), [], []);
        var info = new PaletteRow(PaletteRowKind.Info, "100 USD to EUR", string.Empty, null, PaletteActions.None, [], []);

        IReadOnlyList<PaletteRow> rows = QueryCompletion.Apply([example, info], "100 us", [], Catalog);

        Assert.Equal("250 eur to usd", rows[0].TextToSuggest);
        Assert.Equal("100 usd", rows[1].TextToSuggest);
    }

    [Fact]
    public void Apply_KeepsAnExistingSuggestion_AndRowsWithoutSuggestion()
    {
        var suggested = new PaletteRow(PaletteRowKind.Info, "a", string.Empty, null, PaletteActions.None, [], []) { TextToSuggest = "kept" };
        var plain = new PaletteRow(PaletteRowKind.Info, "b", string.Empty, null, PaletteActions.None, [], []);

        IReadOnlyList<PaletteRow> rows = QueryCompletion.Apply([suggested, plain], "100 usd", [], Catalog);

        Assert.Same(suggested, rows[0]);
        Assert.Same(plain, rows[1]);
        Assert.Null(rows[1].TextToSuggest);
    }

    [Fact]
    public void HomeExamples_SuggestTheirQuery()
    {
        PaletteContext context = Context();
        IReadOnlyList<PaletteRow> home = HomeSectionsComposer.Apply(ConversionRowComposer.Home(context, 1.0968), context);

        List<PaletteRow> examples = home.Where(r => r.Primary.Kind == PaletteActionKind.ReplaceQuery).ToList();
        Assert.Equal(3, examples.Count);
        Assert.All(examples, r => Assert.Equal(r.Primary.Text, r.TextToSuggest));
        Assert.All(home.Where(r => r.Primary.Kind != PaletteActionKind.ReplaceQuery), r => Assert.Null(r.TextToSuggest));
    }
}
