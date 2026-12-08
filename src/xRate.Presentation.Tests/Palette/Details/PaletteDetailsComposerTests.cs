using xRate.Core.History;
using xRate.Core.Models;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Details;
using xRate.Presentation.Palette.Search;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;
using static xRate.Presentation.Tests.Palette.Results.ResultFixtures;

namespace xRate.Presentation.Tests.Palette.Details;

public class PaletteDetailsComposerTests
{
    private static readonly PaletteDetailsSeed Seed = new(Eur, Usd, 100, 1.10);

    private static ConversionResult Sync(int ageMinutes = 10, SyncStatus status = SyncStatus.Ok) =>
        Result(new PaletteRatePair(Eur, Usd), 1.10, ageMinutes, status);

    private static PaletteDetails Build(PaletteDetailsSeed seed, ConversionResult? sync = null, RateSeries? series = null) =>
        PaletteDetailsComposer.Build(seed, new PaletteDetailsData(sync, series, NowUtc, Today), Context());

    private static PaletteDetailsEntry Entry(PaletteDetails details, string key) => Assert.Single(details.Entries, e => e.Key == key);

    private static RateSeries Series(params double[] rates) =>
        new(Eur, Usd, rates.Select((r, i) => new RatePoint(Today.AddDays(i - rates.Length), r)).ToList(), false);

    [Fact]
    public void Build_TitleBodyRateInverseAndLink()
    {
        PaletteDetails details = Build(Seed, Sync());

        Assert.Equal("110.00 USD", details.Title);
        Assert.Contains("100", details.Body, StringComparison.Ordinal);
        Assert.Equal("1 EUR = 1.1000 USD", details.Rates.Single(e => e.Key == "Rate").Value);
        Assert.StartsWith("1 USD = ", details.Rates.Single(e => e.Key == "Inverse rate").Value, StringComparison.Ordinal);
        Assert.Equal("Open in xRate", details.Link!.Text);
        Assert.Equal("xrate", details.Link.Uri.Scheme);
        Assert.Contains("base=EUR", details.Link.Uri.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Build_SourceAndFreshness_WithoutWarningWhenFresh()
    {
        PaletteDetails details = Build(Seed, Sync());

        Assert.Equal("Frankfurter", Entry(details, "Source").Value);
        PaletteDetailsEntry updated = Entry(details, "Updated");
        Assert.Equal(PaletteDetailsEntryKind.Text, updated.Kind);
        Assert.Contains("10 min", updated.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_SourceAndFreshness_LastAfterAnUntitledSeparator()
    {
        PaletteDetails details = Build(Seed with { Rate = 1.078, MarketRate = 1.10, FeePercent = 2 }, Sync());
        var keys = details.Entries.Select(e => e.Key).ToList();

        int source = keys.IndexOf("Source");
        Assert.Equal(["Source", "Updated"], keys[source..]);
        Assert.True(source > keys.IndexOf("After fees"));
        PaletteDetailsEntry separator = details.Entries[source - 1];
        Assert.Equal((PaletteDetailsEntryKind.Separator, string.Empty), (separator.Kind, separator.Key));
    }

    [Fact]
    public void Build_NoSync_NoTrailingSeparator()
    {
        PaletteDetails details = Build(Seed);

        Assert.DoesNotContain(details.Entries, e => e.Kind == PaletteDetailsEntryKind.Separator);
    }

    [Theory]
    [InlineData(SyncStatus.Offline, 10, "Offline")]
    [InlineData(SyncStatus.Error, 10, "Update failed")]
    [InlineData(SyncStatus.Ok, 180, "Out of date")]
    public void Build_Warning_IsAWarningTag(SyncStatus status, int ageMinutes, string expected)
    {
        PaletteDetailsEntry updated = Entry(Build(Seed, Sync(ageMinutes, status)), "Updated");

        Assert.Equal(PaletteDetailsEntryKind.Tags, updated.Kind);
        PaletteTag warning = updated.Tags[^1];
        Assert.Equal((expected, PaletteTagTone.Warning), (warning.Text, warning.Tone));
    }

    [Fact]
    public void Build_Windows_LowHighAndColoredChange()
    {
        PaletteDetails details = Build(Seed, Sync(), Series(1.00, 1.05, 1.02, 1.10, 1.08, 1.12, 1.20, 1.15, 1.10));

        Assert.Equal(2, details.Trends.Count);
        PaletteDetailsTrend week = details.Trends[0];
        Assert.Equal("7d", week.Label);
        Assert.Equal("1.0200", week.Low);
        Assert.Equal("1.2000", week.High);
        Assert.NotNull(week.Change);
        PaletteDetailsTrend month = details.Trends[1];
        Assert.Equal("30d", month.Label);
        Assert.Equal("1.0000", month.Low);
        Assert.Equal(PaletteTagTone.Up, month.Change!.Tone);
        Assert.StartsWith("▲ ", month.Change.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_Windows_NotInTheMetadata()
    {
        PaletteDetails details = Build(Seed, Sync(), Series(1.00, 1.05, 1.10));

        Assert.NotEmpty(details.Trends);
        Assert.DoesNotContain(details.Entries, e => e.Key.StartsWith("Last ", StringComparison.Ordinal) || e.Key == "Amounts");
    }

    [Fact]
    public void Build_Metadata_FeesThenSourceAndUpdatedLast()
    {
        PaletteDetails details = Build(Seed with { MarketRate = 1.12, FeePercent = 2 }, Sync(), Series(1.00, 1.05, 1.10));

        Assert.Equal(
            ["Before fees", "After fees", "", "Source", "Updated"],
            details.Entries.Select(e => e.Key));
    }

    [Fact]
    public void Build_Subtitle_AmountConvertedToTheCurrencyName()
    {
        PaletteDetails details = Build(Seed, Sync());

        Assert.Equal("100.00 EUR converted to US Dollar", details.Subtitle);
    }

    [Fact]
    public void Build_Markdown_HeadingSubtitleAndTables()
    {
        PaletteDetails details = Build(Seed, Sync(), Series(1.00, 1.05, 1.10));

        Assert.Equal(PaletteDetailsMarkdown.Render(details, Context().Texts), details.Markdown);
        Assert.StartsWith("## 110.00 USD\n\n100.00 EUR converted to US Dollar\n\n**Rate**  1 EUR = 1.1000 USD  \n**Inverse rate**  1 USD = ", details.Markdown, StringComparison.Ordinal);
        Assert.Contains(" EUR\n\n|  | Low | High | Change |", details.Markdown, StringComparison.Ordinal);
        Assert.DoesNotContain(details.Entries, e => e.Key is "Rate" or "Inverse rate");
        Assert.Contains("| EUR | USD | EUR | USD |", details.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_Hero_CaptionOfThePair()
    {
        PaletteDetails details = Build(Seed, Sync(), Series(1.00, 1.05, 1.10));

        Assert.NotNull(details.Hero);
        Assert.Equal("EUR → USD · 30 days", details.Hero.Label);
        Assert.Equal("1.1000", details.Hero.Value);
    }

    [Fact]
    public void Build_SeriesOfAnotherPair_NoWindow()
    {
        var other = new RateSeries(Usd, Eur, [new RatePoint(Today.AddDays(-2), 0.9), new RatePoint(Today.AddDays(-1), 0.91)], false);

        PaletteDetails details = Build(Seed, Sync(), other);

        Assert.Empty(details.Trends);
        Assert.DoesNotContain(details.Entries, e => e.Key.StartsWith("Last ", StringComparison.Ordinal));
    }

    [Fact]
    public void Build_DatedRate_SourceIsTheDate_NoWindow()
    {
        PaletteDetails details = Build(Seed with { AsOf = new DateOnly(2024, 3, 1) }, Sync(), Series(1.0, 1.1));

        Assert.Contains("2024", Entry(details, "Source").Value, StringComparison.Ordinal);
        Assert.DoesNotContain(details.Entries, e => e.Key == "Updated" || e.Key.StartsWith("Last ", StringComparison.Ordinal));
        Assert.Empty(details.Trends);
        Assert.False(details.ShowsHero);
    }

    [Fact]
    public void Build_CurrentRate_ShowsHero() => Assert.True(Build(Seed).ShowsHero);

    [Fact]
    public void Build_AmountsTable_1_10_100_1000()
    {
        PaletteDetails details = Build(Seed);

        Assert.Equal(
            [new("1", "1.10"), new("10", "11.00"), new("100", "110.00"), new("1,000", "1,100.00")],
            details.Amounts);
        Assert.DoesNotContain(details.Entries, e => e.Key == "Amounts" || e.Key.EndsWith(" EUR", StringComparison.Ordinal));
    }

    [Fact]
    public void Build_Fee_BeforeAndAfterFees()
    {
        PaletteDetails details = Build(Seed with { Rate = 1.078, MarketRate = 1.10, FeePercent = 2 });

        Assert.Equal("110.00 USD", Entry(details, "Before fees").Value);
        Assert.Equal("107.80 USD (2% fee)", Entry(details, "After fees").Value);
    }

    [Fact]
    public void Build_NoFee_NoFeeLines()
    {
        PaletteDetails details = Build(Seed);

        Assert.DoesNotContain(details.Entries, e => e.Key is "Before fees" or "After fees");
    }

    [Fact]
    public void Build_SameCurrency_NoLinkNoSource()
    {
        PaletteDetails details = Build(new PaletteDetailsSeed(Eur, Eur, 5, 1), Sync());

        Assert.Null(details.Link);
        Assert.DoesNotContain(details.Entries, e => e.Key is "Source" or "Updated");
    }

    // ---------- Pane buttons (History, Swap currencies, Create alert), from the row menu ----------

    private static PaletteDetails BuildWithMenu(IReadOnlyList<PaletteAction> menu) =>
        PaletteDetailsComposer.Build(Seed, new PaletteDetailsData(Sync(), null, NowUtc, Today), Context(), menu);

    private static PaletteRow MainResultRow()
    {
        PaletteIntent intent = Interpret("100 eur to usd");
        var receipt = new xRate.Presentation.Conversions.ReceiptRatesInfo(new DateOnly(2026, 12, 4), "Frankfurter", new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero));
        return PaletteResultComposer.Compose(intent, Context(), Live(intent), null, Favorites("GBP"), withPairActions: true, receipt).Rows[0];
    }

    [Fact]
    public void Build_WithoutMenu_NoActions()
    {
        Assert.Empty(Build(Seed, Sync()).Actions);
    }

    [Fact]
    public void Build_MainResultMenu_HistorySwapCreateAlert_SameActionsAsTheMenu()
    {
        PaletteRow row = MainResultRow();

        PaletteDetails details = BuildWithMenu(row.More);

        Assert.Equal(["History", "Swap currencies", "Create alert"], Names(details.Actions));
        Assert.All(details.Actions, a => Assert.Contains(row.More, m => ReferenceEquals(m, a)));
        Assert.Equal("100 USD to EUR", details.Actions[1].Text);
    }

    [Fact]
    public void Build_WithMenu_RestOfThePaneUnchanged()
    {
        PaletteDetails plain = Build(Seed, Sync());
        PaletteDetails withMenu = BuildWithMenu(MainResultRow().More);

        Assert.Equal(plain.Title, withMenu.Title);
        Assert.Equal(plain.Body, withMenu.Body);
        Assert.Equal(plain.Entries, withMenu.Entries);
        Assert.Equal(plain.Link, withMenu.Link);
    }

    [Fact]
    public void Build_FavoriteMenu_HistoryOnly()
    {
        PaletteContext context = Context();
        PaletteFavoritesState favorites = Favorites("USD", "GBP");
        IReadOnlyList<PaletteRow> rows = FavoritesRowActions.Apply(
            FavoritesRowComposer.Build(PaletteInterpreter.Interpret("100", context, Today), favorites, context, Rates), favorites, context);
        PaletteRow usd = rows.Single(r => r.Kind == PaletteRowKind.Favorite && r.Icon == Usd);

        Assert.Equal(["History"], Names(BuildWithMenu(usd.More).Actions));
    }

    [Fact]
    public void Build_MenuWithoutThoseActions_NoActions()
    {
        Assert.Empty(BuildWithMenu([PaletteActions.Copy("Copy with code", "110.00 USD"), new PaletteAction(PaletteActionKind.OpenLink, "Other", "xrate://pair?from=EUR&to=USD")]).Actions);
    }

    [Fact]
    public void Build_ActionsInPaneOrder_WhateverTheMenuOrder()
    {
        IReadOnlyList<PaletteAction> menu = MainResultRow().More.Reverse().ToList();

        Assert.Equal(["History", "Swap currencies", "Create alert"], Names(BuildWithMenu(menu).Actions));
    }
}
