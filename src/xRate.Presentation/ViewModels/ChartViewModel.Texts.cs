using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Charting;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Texts of the chart card (ChartTextFormatter, user culture). Targeted update:
/// <list type="bullet">
/// <item>new geometry (<see cref="RebuildLayout"/>): all texts, including <see cref="AxisLabels"/>;</item>
/// <item>board republished, same pair (each keystroke): current rate and accessible summary only;</item>
/// <item>new range: nothing until its series is displayed; the texts follow the range of the
/// displayed series (<c>_seriesRange</c>), not <see cref="Range"/>.</item>
/// </list>
/// </summary>
public sealed partial class ChartViewModel
{
    /// <summary>Current rate of the pair: the board's, otherwise the last point of the series; null if unknown.</summary>
    [ObservableProperty]
    public partial double? CurrentRate { get; private set; }

    /// <summary>"EUR -> USD"; empty without a favorite.</summary>
    [ObservableProperty]
    public partial string PairText { get; private set; }

    /// <summary>Current rate ("1.0969"); "-" if unknown.</summary>
    [ObservableProperty]
    public partial string RateText { get; private set; }

    /// <summary>Change chip over the range ("+0.40%"); empty without a trend.</summary>
    [ObservableProperty]
    public partial string TrendText { get; private set; }

    /// <summary>Date axis labels according to the range, with their position.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ChartAxisLabel> AxisLabels { get; private set; }

    /// <summary>Reading tooltip ("12 Nov · 1.0942"); empty outside a reading.</summary>
    [ObservableProperty]
    public partial string HoverText { get; private set; }

    /// <summary>Accessible name of the chart ("EUR to USD history chart"); empty without a favorite.</summary>
    [ObservableProperty]
    public partial string AccessibleName { get; private set; }

    /// <summary>Accessible summary (name, range, rate, change); empty without a favorite.</summary>
    [ObservableProperty]
    public partial string AccessibleSummary { get; private set; }

    /// <summary>Recomputes all displayed texts (pair, rate, chip, axis, tooltip, accessibility).</summary>
    private void RefreshTexts()
    {
        var culture = UserCulture.Current;
        CurrentRate = ResolveCurrentRate();

        if (Quote is { } quote)
        {
            PairText = ChartTextFormatter.Pair(Base, quote);
            AccessibleName = _texts.HistoryChartName(Base.Value, quote.Value);
        }
        else
        {
            PairText = string.Empty;
            AccessibleName = string.Empty;
        }

        RefreshSummary(culture);
        RateText = ChartTextFormatter.Rate(CurrentRate, culture);
        TrendText = ChartTextFormatter.TrendPill(Trend, culture);
        AxisLabels = ChartTextFormatter.AxisLabels(Layout.DateTicks, _seriesRange, culture);
        HoverText = ChartTextFormatter.Hover(Hover, _seriesRange, culture);
    }

    /// <summary>Same pair, board republished: only the current rate and the accessible summary may change.</summary>
    private void RefreshRateTexts()
    {
        var culture = UserCulture.Current;
        CurrentRate = ResolveCurrentRate();
        RateText = ChartTextFormatter.Rate(CurrentRate, culture);
        RefreshSummary(culture);
    }

    /// <summary>Accessible summary (depends on the pair, range, rate and trend).</summary>
    private void RefreshSummary(CultureInfo culture)
    {
        AccessibleSummary = Quote is { } quote
            ? ChartTextFormatter.AccessibleSummary(_texts, Base, quote, _seriesRange, CurrentRate, Trend, culture)
            : string.Empty;
    }

    /// <summary>
    /// Board market rate for the displayed favorite (never the rate adjusted by fees or a custom rate:
    /// the chart shows the market), otherwise the last point of the pair's series.
    /// </summary>
    private double? ResolveCurrentRate()
    {
        if (Quote is not { } quote) return null;
        foreach (var q in _board.State.Quotes)
        {
            if (q.Currency.Code == quote && q.MarketRate is { } rate && double.IsFinite(rate)) return rate;
        }
        return Series is { Points.Count: > 0 } series && series.Base == Base && series.Quote == quote
            ? series.Points[^1].Rate
            : null;
    }

    partial void OnHoverChanged(ChartHit? value)
    {
        if (value is null) _hoverAtRest = false; // no reading: no "at rest" reading either

        // During construction, _texts is not assigned yet (initial Layout).
        if (_texts is not null) HoverText = ChartTextFormatter.Hover(value, _seriesRange, UserCulture.Current);
    }

    // No reaction to a Range change: ticks, tooltip, trend and summary describe the displayed series
    // (_seriesRange) and only change with it, in RebuildLayout.
}
