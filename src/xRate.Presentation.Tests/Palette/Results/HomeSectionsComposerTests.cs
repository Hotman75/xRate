using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;
using static xRate.Presentation.Tests.Palette.Results.ResultFixtures;

namespace xRate.Presentation.Tests.Palette.Results;

public class HomeSectionsComposerTests
{
    private static IReadOnlyList<PaletteRow> Home() =>
        HomeSectionsComposer.Apply(HomeLinksComposer.Apply(ConversionRowComposer.Home(Context(), Rate("EUR", "USD")), Context()), Context());

    [Fact]
    public void Home_HintOnTop_RateUnderFavorites_ThenExamples_ThenTools()
    {
        var rows = Home();

        Assert.Equal(PaletteRowKind.Hint, rows[0].Kind);
        Assert.Null(rows[0].Section);
        Assert.Equal(PaletteRowKind.Rate, rows[1].Kind);
        Assert.Equal("Favorites", rows[1].Section);
        Assert.Equal(["Examples", "Examples", "Examples"], rows.Skip(2).Take(3).Select(r => r.Section));
        Assert.All(rows.Skip(5), r => Assert.Equal("Tools", r.Section));
        Assert.True(rows.Count > 5);
    }

    [Fact]
    public void Home_RateRowCarriesItsDetailsPair()
    {
        PaletteRow rate = Home()[1];

        Assert.Equal((Eur, Usd, 1d), (rate.Details!.From, rate.Details.To, rate.Details.Amount));
    }

    [Fact]
    public void Examples_ReplaceTheQuery_AndConvert()
    {
        var examples = Home().Where(r => r.Section == "Examples").ToList();

        Assert.Equal(HomeSectionsComposer.ExampleQueries, examples.Select(r => r.Title));
        Assert.All(examples, r => Assert.Equal(PaletteActionKind.ReplaceQuery, r.Primary.Kind));
        Assert.All(examples, r => Assert.Equal(PaletteIntentKind.Convert, Interpret(r.Primary.Text).Kind));
    }

    [Fact]
    public void Examples_InterpretedInEveryCulture()
    {
        foreach (string culture in new[] { "en-US", "fr-FR", "de-DE", "es-ES", "pt-BR", "ja-JP", "zh-Hans" })
        {
            var context = Context(System.Globalization.CultureInfo.GetCultureInfo(culture));
            Assert.All(HomeSectionsComposer.ExampleQueries, q =>
                Assert.Equal(PaletteIntentKind.Convert, PaletteInterpreter.Interpret(q, context, Today).Kind));
        }
    }
}
