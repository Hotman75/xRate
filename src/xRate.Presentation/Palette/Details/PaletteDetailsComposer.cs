using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Presentation.Conversions;
using xRate.Presentation.Formatting;
using xRate.Presentation.Launch;

namespace xRate.Presentation.Palette.Details;

/// <summary>
/// Details pane of a pair (result or favorite row), from memory only; pure, never throws for valid input.
/// Markdown body (<see cref="PaletteDetailsMarkdown"/>): converted amount, "converted to" line, rate and inverse rate,
/// low / high / change over 7 and 30 days when the series is loaded and the 1 / 10 / 100 / 1000 table; hero caption
/// (<see cref="PairHeroCaptionComposer"/>). Metadata: Before / After fees when a fee applies, then
/// source and freshness last (warning tag when offline, failed or out of date), and the "Open in xRate" link
/// (<c>xrate://pair?…</c>).
/// </summary>
public static class PaletteDetailsComposer
{
    /// <summary>Windows of the statistics, in days.</summary>
    public static IReadOnlyList<int> WindowDays { get; } = [7, 30];

    /// <summary>Amounts of the conversion table.</summary>
    public static IReadOnlyList<double> TableAmounts { get; } = [1, 10, 100, 1000];

    /// <summary>Details of <paramref name="seed"/> with what <paramref name="data"/> holds.</summary>
    public static PaletteDetails Build(PaletteDetailsSeed seed, PaletteDetailsData data, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(context);
        IPaletteTexts texts = context.Texts;
        var culture = context.Culture;
        CurrencyCode from = seed.From, to = seed.To;
        double converted = seed.Converted;

        // Rate and inverse rate: in the Markdown body, above the tables (not repeated in the metadata).
        var rates = new List<PaletteDetailsEntry>(2)
        {
            PaletteDetailsEntry.Text(texts.DetailsRate, PaletteFormat.RateLine(from, seed.Rate, to, culture)),
        };
        string inverse = PaletteFormat.InverseRateLine(from, seed.Rate, to, culture);
        if (inverse.Length > 0) rates.Add(PaletteDetailsEntry.Text(texts.DetailsInverse, inverse));

        var entries = new List<PaletteDetailsEntry>(16);
        if (seed.FeePercent is { } fee && seed.MarketRate is { } market && double.IsFinite(market) && market > 0)
        {
            entries.Add(PaletteDetailsEntry.Text(texts.DetailsBeforeFees, PaletteFormat.Money(seed.Amount * market, to, culture)));
            entries.Add(PaletteDetailsEntry.Text(
                texts.DetailsAfterFees,
                texts.DetailsAfterFeesValue(PaletteFormat.Money(converted, to, culture), PaletteAdjustments.FormatPercent(fee, culture))));
        }

        // Source and freshness last: the least important lines of the pane.
        int beforeSource = entries.Count;
        AddSource(entries, seed, data, context);
        if (entries.Count > beforeSource && beforeSource > 0) entries.Insert(beforeSource, PaletteDetailsEntry.Separator());

        PaletteDetailsLink? link = from != to
            ? new PaletteDetailsLink(texts.OpenInXRate, ActivationParser.ToProtocolUri(new ActivationRequest(from.Value, to.Value)))
            : null;

        var amounts = new List<PaletteDetailsAmount>(TableAmounts.Count);
        foreach (double amount in TableAmounts)
        {
            amounts.Add(new PaletteDetailsAmount(RateFormatter.Format(amount, 0, culture), AmountFormatter.Format(amount * seed.Rate, culture)));
        }

        string currency = PaletteCurrencyNames.NameOf(to, data.Catalog) ?? to.Value;
        var details = new PaletteDetails(
            PaletteFormat.Money(converted, to, culture),
            PaletteFormat.Equation(seed.Amount, from, converted, to, culture),
            entries,
            link,
            from,
            to)
        {
            Subtitle = texts.DetailsConvertedTo(PaletteFormat.Money(seed.Amount, from, culture), currency),
            Rates = rates,
            Trends = from != to ? TrendsOf(seed, data, context) : [],
            Amounts = amounts,
            Hero = PairHeroCaptionComposer.Compose(seed, data, context),
            ShowsHero = seed.AsOf is null,
        };
        return details with { Markdown = PaletteDetailsMarkdown.Render(details, texts) };
    }

    /// <summary>
    /// Same as <see cref="Build(PaletteDetailsSeed, PaletteDetailsData, PaletteContext)"/>, with the pane buttons
    /// (<see cref="PaletteDetails.Actions"/>) taken from <paramref name="rowMenu"/>, the menu of the row: History, Swap
    /// currencies, Create alert, in this order, each only when the row menu has it (same conditions as the menu).
    /// </summary>
    public static PaletteDetails Build(PaletteDetailsSeed seed, PaletteDetailsData data, PaletteContext context, IReadOnlyList<PaletteAction> rowMenu)
    {
        ArgumentNullException.ThrowIfNull(rowMenu);
        PaletteDetails details = Build(seed, data, context);
        var actions = new List<PaletteAction>(3);
        PaletteActions.AddIf(actions, rowMenu.FirstOrDefault(a => a.Kind == PaletteActionKind.OpenHistory));
        PaletteActions.AddIf(actions, rowMenu.FirstOrDefault(a => a.Kind == PaletteActionKind.ReplaceQuery));
        PaletteActions.AddIf(actions, rowMenu.FirstOrDefault(IsCreateAlert));
        return actions.Count == 0 ? details : details with { Actions = actions };
    }

    /// <summary>"Create alert": an <c>xrate://alert</c> link (<see cref="PaletteDeepLinks.Alert"/>).</summary>
    private static bool IsCreateAlert(PaletteAction action) =>
        action.Kind == PaletteActionKind.OpenLink
        && action.Text is { } link
        && link.StartsWith($"xrate://{PaletteDeepLinks.AlertTarget}?", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Change tag of a window: "▲ 0.42%" (Up), "▼ 1.20%" (Down), "0.00%" (Neutral); the arrow carries the direction,
    /// the color only repeats it.
    /// </summary>
    public static PaletteTag ChangeTag(Trend trend, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        string text = context.Texts.ChangePercent(PaletteChangeFormat.ArrowPercent(trend.ChangePercent, trend.Direction, context.Culture));
        return new PaletteTag(text, ToneOf(trend.Direction));
    }

    /// <summary>Tone of a change direction: Up, Down, otherwise Neutral.</summary>
    public static PaletteTagTone ToneOf(TrendDirection direction) => direction switch
    {
        TrendDirection.Up => PaletteTagTone.Up,
        TrendDirection.Down => PaletteTagTone.Down,
        _ => PaletteTagTone.Neutral,
    };

    /// <summary>Source line (provider, or the date of a dated rate) and freshness line with its warning tag.</summary>
    private static void AddSource(List<PaletteDetailsEntry> entries, PaletteDetailsSeed seed, PaletteDetailsData data, PaletteContext context)
    {
        IPaletteTexts texts = context.Texts;
        if (seed.AsOf is { } asOf)
        {
            entries.Add(PaletteDetailsEntry.Text(texts.DetailsSource, texts.TagRateOf(ConversionDateFormatter.LongDate(asOf, context.Culture))));
            return;
        }

        if (data.Sync is not { } sync || seed.From == seed.To) return;
        if (!string.IsNullOrWhiteSpace(sync.SourceName)) entries.Add(PaletteDetailsEntry.Text(texts.DetailsSource, sync.SourceName));

        string freshness = PaletteFreshness.Describe(sync, data.NowUtc, data.Today, context.Culture, texts.Sync);
        string? warning = PaletteFreshness.WarningOf(sync, data.NowUtc, texts.Sync, texts.DetailsOutOfDate);
        if (warning is not null)
        {
            var tags = new List<PaletteTag>(2);
            if (freshness.Length > 0) tags.Add(freshness);
            tags.Add(new PaletteTag(warning, PaletteTagTone.Warning));
            entries.Add(PaletteDetailsEntry.WithTags(texts.DetailsUpdated, tags));
        }
        else if (freshness.Length > 0)
        {
            entries.Add(PaletteDetailsEntry.Text(texts.DetailsUpdated, freshness));
        }
    }

    /// <summary>Trend table rows "7d" / "30d": low, high, change, from a series of this pair only (none for a dated rate).</summary>
    private static List<PaletteDetailsTrend> TrendsOf(PaletteDetailsSeed seed, PaletteDetailsData data, PaletteContext context)
    {
        var trends = new List<PaletteDetailsTrend>(WindowDays.Count);
        if (seed.AsOf is not null || data.Series is not { } series || series.Base != seed.From || series.Quote != seed.To) return trends;
        IPaletteTexts texts = context.Texts;

        foreach (int days in WindowDays)
        {
            if (RateWindowStatistics.Of(series.Points, days) is not { } stats) continue;
            trends.Add(new PaletteDetailsTrend(
                texts.DetailsWindowShort(days),
                AmountFormatter.FormatRate(stats.Low, context.Culture),
                AmountFormatter.FormatRate(stats.High, context.Culture),
                stats.Change is { } change ? ChangeTag(change, context) : null));
        }
        return trends;
    }
}
