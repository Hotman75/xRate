namespace xRate.Presentation.Tests.Store;

/// <summary>Splitting of a sample listing held in a string (listing format).</summary>
[Trait("Store", "true")]
public class StoreListingParserTests
{
    private const string Sample =
        "<!-- fiche d'essai, ignorée avant la 1re section -->\r\n" +
        "# xRate\r\n" +
        "\r\n" +
        "## Title\r\n" +
        "xRate - Quick Currency Converter\r\n" +
        "\r\n" +
        "## Short description\r\n" +
        "A fast currency converter for Windows.\r\n" +
        "\r\n" +
        "## Description\r\n" +
        "First paragraph.\r\n" +
        "\r\n" +
        "Second paragraph with - a dash inside.\r\n" +
        "### Not a section\r\n" +
        "\r\n" +
        "## Features\r\n" +
        "- Convert between currencies\r\n" +
        "  - Indented item  \r\n" +
        "\r\n" +
        "## Keywords\r\n" +
        "- currency converter\n" +
        "- exchange rates\n" +
        "## What's new\n" +
        "Version 2.0.\n" +
        "## Copyright\n" +
        "© 2026 Othman AMOR\n" +
        "## Screenshot captions\n" +
        "- 01-main: Every currency at a glance\n" +
        "- 02-chart:   Five years of history  \n";

    [Fact]
    public void Parse_Sample_SectionsInOrder()
    {
        var listing = StoreListingParser.Parse(Sample);

        Assert.Equal(StoreListingSections.Ordered, listing.Sections.Select(s => s.Name));
    }

    [Fact]
    public void Parse_Sample_TextIsTrimmedWithNormalizedLineEnds()
    {
        var listing = StoreListingParser.Parse(Sample);

        Assert.Equal("xRate - Quick Currency Converter", listing.Section("Title")!.Text);
        Assert.Equal("First paragraph.\n\nSecond paragraph with - a dash inside.\n### Not a section", listing.Section("Description")!.Text);
        Assert.Empty(listing.Section("Description")!.Items);
        Assert.DoesNotContain('\r', listing.Section("Description")!.Text);
    }

    [Fact]
    public void Parse_Sample_ListItems()
    {
        var listing = StoreListingParser.Parse(Sample);

        Assert.Equal(["Convert between currencies", "Indented item"], listing.Section("Features")!.Items);
        Assert.Equal(["currency converter", "exchange rates"], listing.Section("Keywords")!.Items);
        Assert.Empty(StoreListingParser.NonItemLines(listing.Section("Features")!));
        Assert.Single(StoreListingParser.NonItemLines(listing.Section("Title")!));
    }

    [Fact]
    public void Parse_Sample_Captions()
    {
        var items = StoreListingParser.Parse(Sample).Section("Screenshot captions")!.Items;

        Assert.True(StoreListingParser.TryParseCaption(items[0], out var first));
        Assert.Equal(new StoreCaption("01-main", "Every currency at a glance"), first);
        Assert.True(StoreListingParser.TryParseCaption(items[1], out var second));
        Assert.Equal(new StoreCaption("02-chart", "Five years of history"), second);
    }

    [Theory]
    [InlineData("01-main")]
    [InlineData(": text")]
    [InlineData("01-main:   ")]
    public void TryParseCaption_Malformed_False(string item)
    {
        Assert.False(StoreListingParser.TryParseCaption(item, out _));
    }

    [Fact]
    public void Parse_DuplicateAndEmptySections_Kept()
    {
        var listing = StoreListingParser.Parse("## Title\n## Title\nx\n");

        Assert.Equal(2, listing.Sections.Count);
        Assert.Equal(string.Empty, listing.Section("Title")!.Text);
    }

    [Fact]
    public void Parse_NoSection_Empty()
    {
        Assert.Empty(StoreListingParser.Parse("# Only a heading\ntext\n").Sections);
        Assert.Empty(StoreListingParser.Parse(string.Empty).Sections);
    }

    [Fact]
    public void Section_IsCaseSensitive()
    {
        Assert.Null(StoreListingParser.Parse(Sample).Section("title"));
    }
}
