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
        CurrencyCode xof = CurrencyCode.Parse("XOF");
        Assert.Equal("100 xof", QueryCompletion.Suggest("100 xo", [xof], Catalog));
        // "ch" also starts "chinese yuan" and "chilean peso": the favorite CHF is not proposed.
        Assert.Null(QueryCompletion.Suggest("100 ch", [Chf], Catalog));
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

    /// <summary>Codes that start like a currency name, a month or a parser word.</summary>
    private static readonly IReadOnlyList<CurrencyInfo> WideCatalog =
    [
        .. Catalog, Info(CurrencyCode.Parse("BAM")), Info(CurrencyCode.Parse("DOP")), Info(CurrencyCode.Parse("KRW")),
        Info(CurrencyCode.Parse("MAD")), Info(CurrencyCode.Parse("NOK")), Info(CurrencyCode.Parse("PEN")),
        Info(CurrencyCode.Parse("RUB")), Info(CurrencyCode.Parse("VES")), Info(CurrencyCode.Parse("YER")),
    ];

    [Theory]
    [InlineData("100 eur to do")] // start of "dollar" (USD), not DOP
    [InlineData("ye")] // "yen" (JPY) or "yesterday", not YER
    [InlineData("kr")] // "krone" / "krona": ambiguous
    [InlineData("ru")] // "rupee" (INR), not only RUB
    [InlineData("pe")] // "peso": ambiguous
    [InlineData("ba")] // "baht" (THB), not BAM
    [InlineData("on 1 no")] // "nov": month of the date clause
    [InlineData("ma")] // "mar", "may", "mai": months
    [InlineData("100 eur ve")] // start of the connector "vers"
    public void Suggest_StartOfANameMonthOrParserWord_NotCompleted(string query)
    {
        Assert.Null(QueryCompletion.Suggest(query, [], WideCatalog));
    }

    [Theory]
    [InlineData("100 us", "100 usd")]
    [InlineData("100 eur to gb", "100 eur to gbp")]
    public void Suggest_WideCatalog_StillCompletesCodes(string query, string expected)
    {
        Assert.Equal(expected, QueryCompletion.Suggest(query, [], WideCatalog));
    }

    [Fact]
    public void Suggest_CurrencyName_NotCompleted()
    {
        CurrencyCode yenx = CurrencyCode.Parse("YENX");
        Assert.Null(QueryCompletion.Suggest("100 yen", [], [Info(yenx)]));
    }

    [Fact]
    public void Apply_ReplaceQueryRow_GetsNoSuggestion_OtherRowsTheCompletion()
    {
        var example = new PaletteRow(
            PaletteRowKind.Hint, "250 eur to usd", string.Empty, null,
            new PaletteAction(PaletteActionKind.ReplaceQuery, "250 eur to usd", "250 eur to usd"), [], []);
        var info = new PaletteRow(PaletteRowKind.Info, "100 USD to EUR", string.Empty, null, PaletteActions.None, [], []);

        IReadOnlyList<PaletteRow> rows = QueryCompletion.Apply([example, info], "100 us", [], Catalog);

        Assert.Null(rows[0].TextToSuggest);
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
    public void HomeExamples_SuggestNothing()
    {
        PaletteContext context = Context();
        IReadOnlyList<PaletteRow> home = HomeSectionsComposer.Apply(ConversionRowComposer.Home(context, 1.0968), context);

        List<PaletteRow> examples = home.Where(r => r.Primary.Kind == PaletteActionKind.ReplaceQuery).ToList();
        Assert.Equal(3, examples.Count);
        Assert.All(home, r => Assert.Null(r.TextToSuggest));
    }
}
