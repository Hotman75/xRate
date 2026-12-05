using xRate.Core.Charting;
using xRate.Core.History;
using xRate.Presentation.Formatting;
using xRate.Presentation.Imaging;

namespace xRate.Presentation.Palette.Details;

/// <summary>
/// Caption drawn on the hero chart of the Details pane, pure: "EUR → USD · 30 days" (the period of the chart, only when
/// the 30-day series of this pair is loaded and the rate is not dated), the rate ("1.0834", market rate when a fee
/// applies) and the 7-day change badge, same text as the list tag (<see cref="FavoritesTrendComposer.WeekChangeTag"/>).
/// </summary>
public static class PairHeroCaptionComposer
{
    /// <summary>Caption of <paramref name="seed"/>; null for a pair of one currency or a rate that cannot be shown.</summary>
    public static HeroCaption? Compose(PaletteDetailsSeed seed, PaletteDetailsData data, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(seed);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(context);
        double rate = seed.MarketRate is { } market && double.IsFinite(market) && market > 0 ? market : seed.Rate;
        if (seed.From == seed.To || !double.IsFinite(rate) || rate <= 0) return null;

        string pair = $"{seed.From.Value} → {seed.To.Value}";
        RateSeries? series = seed.AsOf is null && data.Series is { } s && s.Base == seed.From && s.Quote == seed.To ? s : null;
        string label = series is null ? pair : context.Texts.DetailsHeroPeriod(pair, PaletteDetailsComposer.WindowDays[^1]);
        string value = AmountFormatter.FormatRate(rate, context.Culture);

        if (FavoritesTrendComposer.WeekChangeTag(series, context) is not { } badge) return new HeroCaption(label, value);
        return new HeroCaption(label, value, badge.Text, DirectionOf(badge.Tone));
    }

    private static TrendDirection DirectionOf(PaletteTagTone tone) => tone switch
    {
        PaletteTagTone.Up => TrendDirection.Up,
        PaletteTagTone.Down => TrendDirection.Down,
        _ => TrendDirection.Flat,
    };
}
