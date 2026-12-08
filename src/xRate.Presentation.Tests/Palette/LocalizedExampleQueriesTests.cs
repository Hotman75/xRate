using System.Globalization;
using xRate.Presentation.Palette;
using xRate.Presentation.Tests.Localization;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette;

/// <summary>The home example queries of every extension language are read by the parser as they are described.</summary>
[Trait("Localization", "true")]
public class LocalizedExampleQueriesTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    public static TheoryData<string> Languages() => DeliveredLanguages.Data();

    private static PaletteIntent Read(string tag, string key, string culture)
    {
        string? query = ReswSurfaces.Load(ReswSurfaces.Ext, tag).Find(key);
        Assert.False(string.IsNullOrWhiteSpace(query), $"ext/{tag} : {key} vide");
        PaletteIntent intent = PaletteInterpreter.Interpret(query, Context(CultureInfo.GetCultureInfo(culture)), Today);
        Assert.True(intent.Kind == PaletteIntentKind.Convert, $"ext/{tag} : « {query} » non compris ({intent.Error})");
        return intent;
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void SeveralTargets_ThreeTargets(string tag)
    {
        PaletteIntent intent = Read(tag, nameof(IPaletteTexts.ExampleQuerySeveralTargets), tag);
        Assert.Equal(3, intent.Query!.Targets.Count);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void AddAmounts_TwoTermsAndATarget(string tag)
    {
        PaletteIntent intent = Read(tag, nameof(IPaletteTexts.ExampleQueryAddAmounts), tag);
        Assert.Equal(2, intent.Query!.Terms.Count);
        Assert.Equal(Gbp, intent.Query.Target);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void PastDate_Dated(string tag)
    {
        PaletteIntent intent = Read(tag, nameof(IPaletteTexts.ExampleQueryPastDate), tag);
        Assert.Equal(new DateOnly(2024, 3, 1), intent.Query!.AsOf);
        Assert.Equal(Eur, intent.Query.Target);
    }

    [Fact]
    public void Home_ShowsTheQueriesOfTheTexts()
    {
        IReadOnlyList<PaletteRow> rows = HomeSectionsComposer.Apply([], Context());
        Assert.Equal(HomeSectionsComposer.ExampleQueries, rows.Select(r => r.Title).ToArray());
        Assert.All(rows, r => Assert.Equal(PaletteActionKind.ReplaceQuery, r.Primary.Kind));
    }
}
