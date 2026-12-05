using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Details;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.Details;

public sealed class PaletteDetailsMarkdownTests
{
    private static readonly IPaletteTexts Texts = new EnglishPaletteTexts();

    private static readonly PaletteDetails Details = new PaletteDetails("270.85 USD", "250.00 EUR = 270.85 USD", [], null, Eur, Usd)
    {
        Subtitle = "250.00 EUR converted to US dollar",
        Trends =
        [
            new PaletteDetailsTrend("7d", "1.0791", "1.0852", new PaletteTag("▲ 0.42%", PaletteTagTone.Up)),
            new PaletteDetailsTrend("30d", "1.0702", "1.0911", null),
        ],
        Amounts =
        [
            new PaletteDetailsAmount("1", "1.08"),
            new PaletteDetailsAmount("10", "10.83"),
            new PaletteDetailsAmount("100", "108.34"),
            new PaletteDetailsAmount("1,000", "1,083.40"),
        ],
    };

    [Fact]
    public void Render_HeadingSubtitleTrendAndAmountTables()
    {
        string expected = string.Join('\n',
            "## 270.85 USD",
            "",
            "250.00 EUR converted to US dollar",
            "",
            "|  | Low | High | Change |",
            "|:--|--:|--:|--:|",
            "| 7d | 1.0791 | 1.0852 | ▲ 0.42% |",
            "| 30d | 1.0702 | 1.0911 |  |",
            "",
            "| EUR | USD | EUR | USD |",
            "|--:|--:|--:|--:|",
            "| 1 | **1.08** | 10 | **10.83** |",
            "| 100 | **108.34** | 1,000 | **1,083.40** |");

        Assert.Equal(expected, PaletteDetailsMarkdown.Render(Details, Texts));
    }

    [Fact]
    public void Render_NoTrends_NoTrendTable()
    {
        string md = PaletteDetailsMarkdown.Render(Details with { Trends = [] }, Texts);

        Assert.DoesNotContain("Low", md, StringComparison.Ordinal);
        Assert.Contains("250.00 EUR converted to US dollar\n\n| EUR | USD | EUR | USD |", md, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_OddAmountCount_LastRowPadded()
    {
        string md = PaletteDetailsMarkdown.Render(Details with { Trends = [], Amounts = [.. Details.Amounts.Take(3)] }, Texts);

        Assert.EndsWith("| 100 | **108.34** |  |  |", md, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_SingleAmount_TwoColumns()
    {
        string md = PaletteDetailsMarkdown.Render(Details with { Trends = [], Amounts = [Details.Amounts[0]] }, Texts);

        Assert.EndsWith("| EUR | USD |\n|--:|--:|\n| 1 | **1.08** |", md, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_DynamicText_IsEscaped()
    {
        var details = Details with { Subtitle = "1 *A* converted to [B]|C", Trends = [new PaletteDetailsTrend("7_d", "<1>", "2", null)], Amounts = [] };

        string md = PaletteDetailsMarkdown.Render(details, Texts);

        Assert.Contains(@"1 \*A\* converted to \[B\]\|C", md, StringComparison.Ordinal);
        Assert.Contains(@"| 7\_d | \<1\> | 2 |  |", md, StringComparison.Ordinal);
    }

    [Fact]
    public void Render_Empty_IsEmpty()
    {
        var empty = new PaletteDetails(string.Empty, string.Empty, [], null, Eur, Usd);

        Assert.Equal(string.Empty, PaletteDetailsMarkdown.Render(empty, Texts));
    }
}
