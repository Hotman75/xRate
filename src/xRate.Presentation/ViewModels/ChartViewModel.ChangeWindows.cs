using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// 7-day and 30-day change pills of the chart legend ("▲ 0.42 % 7d", "▼ 1.10 % 30d"), next to Low / High / Avg.
/// <list type="bullet">
/// <item>Independent of the displayed range: always the latest days of the pair, from a complete series of the last
/// <see cref="ChartChangeWindow.MonthDays"/> + <see cref="ChangeWindowMarginDays"/> days (range service, extended
/// constructor only; the short constructor shows no pill).</item>
/// <item>Computed by <see cref="ChartChangeWindow"/> (Core <see cref="RateWindowStatistics"/>); a pill whose window is not
/// covered by the series stays empty.</item>
/// <item>Requested with the statistics, once per pair (a range change does not request them again); cleared with the
/// statistics (pair change, Compare mode) and requested again after a rates refresh.</item>
/// </list>
/// </summary>
public sealed partial class ChartViewModel
{
    /// <summary>Days fetched before the long window, so that a point on or before its start exists (weekends, holidays).</summary>
    internal const int ChangeWindowMarginDays = 10;

    private CancellationTokenSource? _windowsCts;
    private (CurrencyCode Base, CurrencyCode Quote)? _windowsPair;

    /// <summary>7-day pill ("0.42 % 7d"); empty without a change over a covered window.</summary>
    [ObservableProperty]
    public partial string WeekChangeText { get; private set; } = string.Empty;

    /// <summary>Direction of the 7-day pill (arrow and color).</summary>
    [ObservableProperty]
    public partial TrendDirection WeekChangeDirection { get; private set; }

    /// <summary>Accessible name of the 7-day pill ("up 0.42 % over the last 7 days"); empty without a pill.</summary>
    [ObservableProperty]
    public partial string WeekChangeAccessibleName { get; private set; } = string.Empty;

    /// <summary>30-day pill ("1.10 % 30d"); empty without a change over a covered window.</summary>
    [ObservableProperty]
    public partial string MonthChangeText { get; private set; } = string.Empty;

    /// <summary>Direction of the 30-day pill (arrow and color).</summary>
    [ObservableProperty]
    public partial TrendDirection MonthChangeDirection { get; private set; }

    /// <summary>Accessible name of the 30-day pill; empty without a pill.</summary>
    [ObservableProperty]
    public partial string MonthChangeAccessibleName { get; private set; } = string.Empty;

    /// <summary>Loading of the change pills of the last pair (tests).</summary>
    internal Task ChangeWindowsTask { get; private set; } = Task.CompletedTask;

    /// <summary>Requests the pills of the pair of <paramref name="key"/> unless already shown or loading.</summary>
    private void StartChangeWindows(ChartLoadKey key)
    {
        if (_rangeService is null) return;
        var pair = (key.Base, key.Quote);
        if (_windowsPair == pair) return;

        CancelChangeWindows();
        _windowsPair = pair;
        SetChangeWindows(null);
        var cts = new CancellationTokenSource();
        _windowsCts = cts;
        ChangeWindowsTask = LoadChangeWindowsAsync(key.Base, key.Quote, cts.Token);
    }

    private async Task LoadChangeWindowsAsync(CurrencyCode @base, CurrencyCode quote, CancellationToken ct)
    {
        DateOnly today = Today;
        DateOnly from = today.AddDays(-(ChartChangeWindow.MonthDays + ChangeWindowMarginDays));
        RateSeries? series;
        try
        {
            series = await _rangeService!.GetRangeAsync(@base, quote, from, today, HistoryDetail.Full, ct);
        }
        catch (OperationCanceledException)
        {
            return;
        }
#pragma warning disable CA1031 // Pills unavailable: the legend stays without them.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"ChartViewModel: change windows unavailable: {ex.Message}");
            series = null;
        }

        if (_disposed || ct.IsCancellationRequested) return;
        if (series is null || series.Base != @base || series.Quote != quote)
        {
            _windowsPair = null; // requested again with the next series shown
            SetChangeWindows(null);
            return;
        }
        SetChangeWindows(series.Points);
    }

    /// <summary>Clears the pills (pair change, Compare mode).</summary>
    private void ClearChangeWindows()
    {
        CancelChangeWindows();
        _windowsPair = null;
        SetChangeWindows(null);
    }

    /// <summary>Rates refreshed: the pills are requested again with the next series shown.</summary>
    private void InvalidateChangeWindows() => _windowsPair = null;

    private void CancelChangeWindows()
    {
        _windowsCts?.Cancel();
        _windowsCts?.Dispose();
        _windowsCts = null;
    }

    private void SetChangeWindows(IReadOnlyList<RatePoint>? points)
    {
        var culture = UserCulture.Current;
        ChartChangeWindow? week = points is null ? null : ChartChangeWindow.Of(points, ChartChangeWindow.WeekDays, _texts, culture);
        ChartChangeWindow? month = points is null ? null : ChartChangeWindow.Of(points, ChartChangeWindow.MonthDays, _texts, culture);

        WeekChangeText = week?.Text ?? string.Empty;
        WeekChangeDirection = week?.Direction ?? TrendDirection.Flat;
        WeekChangeAccessibleName = week?.AccessibleName ?? string.Empty;
        MonthChangeText = month?.Text ?? string.Empty;
        MonthChangeDirection = month?.Direction ?? TrendDirection.Flat;
        MonthChangeAccessibleName = month?.AccessibleName ?? string.Empty;
    }
}
