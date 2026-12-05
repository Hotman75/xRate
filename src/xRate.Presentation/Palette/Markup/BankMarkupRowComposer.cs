using xRate.Core.Currencies;
using xRate.Core.Parsing;
using xRate.Core.Rates.Adjustments;
using xRate.Presentation.Formatting;
using xRate.Presentation.Palette.Details;
using xRate.Presentation.Palette.Search;

namespace xRate.Presentation.Palette.Markup;

/// <summary>
/// Row of a bank markup query over acquired rates. Pure, no I/O.
/// <list type="bullet">
/// <item>Title "Bank rate 1 EUR = 1.0714 USD · 1.1% below market" ("above market" when the bank did better, "same as
/// market" under 0.05%).</item>
/// <item>Subtitle "Market 1.0834 · costs you 1.24 EUR" ("saves you" when negative; market alone at the market rate).</item>
/// <item>Copy sentence (title · subtitle) as primary action; Copy Rate (bank rate), Copy raw value (markup %), Open in
/// xRate after the v1 menu; "rate of …" tag for a dated query; Details pane of the pair at the market rate.</item>
/// </list>
/// The market rate is the plain rate of the set: neither the fee nor a custom rate applies.
/// A missing rate gives the conversion error row ("No rate for …").
/// </summary>
public static class BankMarkupRowComposer
{
    /// <param name="intent">Intent of <see cref="BankMarkupQuery.ToIntent"/> (<see cref="PaletteIntent.BankMarkup"/> set).</param>
    /// <param name="context">Culture and texts.</param>
    /// <param name="rates">Rates of the pair of <paramref name="intent"/>.</param>
    public static IReadOnlyList<PaletteRow> Compose(PaletteIntent intent, PaletteContext context, PaletteRateSet rates)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(rates);
        if (intent.BankMarkup is not { } query) throw new ArgumentException("The intent is not a bank markup query.", nameof(intent));

        PaletteComputation computation = PaletteCalculator.Compute(intent, context, rates.Lookup);
        if (computation.Status != QueryEvaluationStatus.Success || computation.Lines is not [{ Rate: { } market }])
        {
            PaletteErrorKind error = PaletteErrorMapper.FromEvaluation(computation.Status);
            if (error == PaletteErrorKind.MissingRate && query.AsOf is not null) error = PaletteErrorKind.MissingDatedRate;
            string? code = error is PaletteErrorKind.MissingRate or PaletteErrorKind.MissingDatedRate ? computation.MissingCode : null;
            return ConversionRowComposer.Error(error, code, context, query.AsOf);
        }

        BankMarkup? markup = BankMarkupCalculator.Compute(query.Paid, query.PaidCurrency, query.Received, query.ReceivedCurrency, market);
        if (markup is null) return ConversionRowComposer.Error(PaletteErrorKind.AmountError, null, context);

        return [Row(markup, context, rates)];
    }

    /// <summary>"Bank rate 1 EUR = 1.0714 USD · 1.1% below market".</summary>
    public static string Title(BankMarkup markup, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(markup);
        ArgumentNullException.ThrowIfNull(context);
        IPaletteTexts texts = context.Texts;
        string percent = BankMarkupFormatter.Percent(markup, context.Culture);
        string gap = markup.RoundedPercent switch
        {
            > 0 => texts.BankMarkupBelowMarket(percent),
            < 0 => texts.BankMarkupAboveMarket(percent),
            _ => texts.BankMarkupAtMarket,
        };
        return texts.BankMarkupTitle(BankMarkupFormatter.BankRateLine(markup, context.Culture), gap);
    }

    /// <summary>"Market 1.0834 · costs you 1.24 EUR" ("saves you …" when negative; market alone at the market rate).</summary>
    public static string Subtitle(BankMarkup markup, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(markup);
        ArgumentNullException.ThrowIfNull(context);
        IPaletteTexts texts = context.Texts;
        string market = texts.BankMarkupMarket(BankMarkupFormatter.MarketRate(markup, context.Culture));
        string cost = BankMarkupFormatter.Cost(markup, context.Culture);
        return markup.RoundedPercent switch
        {
            > 0 => $"{market} · {texts.BankMarkupCost(cost)}",
            < 0 => $"{market} · {texts.BankMarkupSaving(cost)}",
            _ => market,
        };
    }

    private static PaletteRow Row(BankMarkup markup, PaletteContext context, PaletteRateSet rates)
    {
        IPaletteTexts texts = context.Texts;
        CurrencyCode from = markup.PaidCurrency;
        CurrencyCode to = markup.ReceivedCurrency;
        string title = Title(markup, context);
        string subtitle = Subtitle(markup, context);

        var more = new List<PaletteAction>(8);
        PaletteActions.AddV1Menu(more, texts, withRefresh: true); // first: Ctrl+Enter stays "Supported Currencies" (v1)
        more.Add(PaletteActions.Copy(texts.CopyRate, PaletteCopyTexts.Rate(markup.BankRate, context.Culture)));
        more.Add(PaletteActions.Copy(texts.CopyRawValue, PaletteCopyTexts.Raw(markup.RoundedPercent, 1)));
        PaletteActions.AddIf(more, PaletteActions.OpenPair(texts, from, to));
        more.Add(PaletteActions.OpenFavorites(texts));

        // Date tag only: the fee and custom rates never apply to the market rate of a markup.
        IReadOnlyList<string> tags = PaletteAdjustments.Tags(rates.Pairs, null, rates.AsOf, rates.EffectiveDate, context);

        return new PaletteRow(
            PaletteRowKind.Result,
            title,
            subtitle,
            from,
            PaletteActions.Copy(texts.CopySentence, $"{title} · {subtitle}"),
            more,
            PaletteTag.From(tags),
            Section: texts.SectionConversions,
            WithSyncInfo: true,
            Details: new PaletteDetailsSeed(from, to, markup.Paid, markup.MarketRate, AsOf: rates.AsOf));
    }
}
