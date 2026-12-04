using xRate.Core.History;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.History;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>Lot E (E2) : page Historique d'une paire, une ligne par plage, sans switch exhaustif.</summary>
public class HistoryRowComposerTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static RateSeries Series(params double[] rates) =>
        new(Eur, Usd, rates.Select((r, i) => new RatePoint(Today.AddDays(i - rates.Length + 1), r)).ToList(), IsStale: false);

    [Fact]
    public void Ranges_EveryEnumValue_ShortestFirst()
    {
        IReadOnlyList<HistoryRange> ranges = HistoryRowComposer.Ranges(Today);

        Assert.Equal(Enum.GetValues<HistoryRange>().Length, ranges.Count);
        Assert.Equal(
            [HistoryRange.Week, HistoryRange.Month, HistoryRange.ThreeMonths, HistoryRange.Year, HistoryRange.FiveYears, HistoryRange.Max],
            ranges);
    }

    [Fact]
    public void Ranges_UnknownValue_Skipped_AndLabelFallsBack()
    {
        var unknown = (HistoryRange)999;
        Assert.DoesNotContain(unknown, HistoryRowComposer.Ranges(Today));
        Assert.Equal("999", HistoryRowComposer.LabelOf(unknown, Today, Context()));
    }

    [Fact]
    public void Build_MissingKey_IsLoading_NullSeries_IsUnavailable()
    {
        var series = new Dictionary<HistoryRange, RateSeries?> { [HistoryRange.Week] = null };
        IReadOnlyList<PaletteRow> rows = HistoryRowComposer.Build(Eur, Usd, series, Context(), Today);

        Assert.Equal("1 week", rows[0].Title);
        Assert.Equal("History unavailable", rows[0].Subtitle);
        Assert.Equal("1 month", rows[1].Title);
        Assert.Equal("Loading history…", rows[1].Subtitle);
        Assert.All(rows, r => Assert.Equal(PaletteRowKind.History, r.Kind));
        Assert.All(rows, r => Assert.Equal(PaletteActionKind.None, r.Primary.Kind));
    }

    [Fact]
    public void Build_Series_StatsTagAndCsv()
    {
        var series = new Dictionary<HistoryRange, RateSeries?> { [HistoryRange.Week] = Series(1.0, 1.2, 1.1) };
        PaletteRow row = HistoryRowComposer.Build(Eur, Usd, series, Context(), Today)[0];

        Assert.StartsWith("Low ", row.Subtitle, StringComparison.Ordinal);
        Assert.Contains(" · High ", row.Subtitle, StringComparison.Ordinal);
        Assert.Equal(["+10.00%"], row.Tags);
        Assert.Equal(PaletteActionKind.CopyText, row.Primary.Kind);
        Assert.Equal("Copy as CSV", row.Primary.Name);
        Assert.Contains("1.2", row.Primary.Text, StringComparison.Ordinal);
        Assert.Equal(PaletteActionKind.OpenPair, Assert.Single(row.More).Kind);
    }

    [Fact]
    public void Build_EmptySeries_IsUnavailable()
    {
        var series = new Dictionary<HistoryRange, RateSeries?> { [HistoryRange.Week] = new RateSeries(Eur, Usd, [], false) };
        Assert.Equal("History unavailable", HistoryRowComposer.Build(Eur, Usd, series, Context(), Today)[0].Subtitle);
    }
}
