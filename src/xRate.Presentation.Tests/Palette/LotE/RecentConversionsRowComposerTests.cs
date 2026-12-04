using xRate.Core.Conversions;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>Lot E (E3) : conversions récentes, lecture seule, plus récentes d'abord, une section par jour.</summary>
public class RecentConversionsRowComposerTests
{
    private static readonly DateTimeOffset Morning = new(2026, 11, 30, 9, 15, 0, TimeSpan.Zero);

    private static ConversionRecord Record(DateTimeOffset at, string from = "USD", string to = "EUR", double? fee = null, DateOnly? asOf = null) =>
        new(at, "100 usd", from, to, 100, 91.17, 0.9117, asOf, fee, ConversionOrigin.Board);

    private static IReadOnlyList<PaletteRow> Build(params ConversionRecord[] records) =>
        RecentConversionsRowComposer.Build(records, Context(), at => at.UtcDateTime);

    [Fact]
    public void Build_Empty_ShowsNoConversionsYet()
    {
        PaletteRow row = Assert.Single(Build());
        Assert.Equal(PaletteRowKind.Info, row.Kind);
        Assert.Equal("No conversions yet", row.Title);
    }

    [Fact]
    public void Build_NewestFirst_SectionPerDay()
    {
        IReadOnlyList<PaletteRow> rows = Build(Record(Morning.AddDays(-1)), Record(Morning), Record(Morning.AddHours(2)));

        Assert.Equal(3, rows.Count);
        Assert.Equal("11:15 AM", rows[0].Subtitle.Split(" · ")[^1]);
        Assert.Equal(rows[0].Section, rows[1].Section);
        Assert.NotEqual(rows[1].Section, rows[2].Section);
    }

    [Fact]
    public void Build_Row_TitleSubtitleActions()
    {
        PaletteRow row = Assert.Single(Build(Record(Morning)));

        Assert.Equal(PaletteRowKind.Conversion, row.Kind);
        Assert.Equal("91.17 EUR", row.Title);
        Assert.StartsWith("100.00 USD", row.Subtitle, StringComparison.Ordinal);
        Assert.Equal("Copy Result", row.Primary.Name);
        Assert.Equal("91.17", row.Primary.Text);
        Assert.Equal(PaletteActionKind.OpenPair, row.More[^1].Kind);
        Assert.Empty(row.Tags);
    }

    [Fact]
    public void Build_FeeAndDate_Tagged()
    {
        PaletteRow row = Assert.Single(Build(Record(Morning, fee: 2.5, asOf: new DateOnly(2024, 3, 1))));
        Assert.Equal(["incl. 2.5% fee", "rate of Mar 1, 2024"], row.Tags);
    }

    [Fact]
    public void Build_InvalidCode_Skipped()
    {
        PaletteRow row = Assert.Single(Build(Record(Morning, from: "??")));
        Assert.Equal(PaletteRowKind.Info, row.Kind);
    }
}
