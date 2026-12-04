using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Parsing;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Free range of the chart card (phase 7b §2.6): « Custom » → From / To / Apply. Valid when
/// From &lt; To ≤ today and From ≥ <see cref="QueryDateParser.MinDate"/>; the step (day up to 366 days, week up to
/// 5 years, month beyond) is chosen by <see cref="IHistoryRangeService"/>. Never persisted; choosing a preset range
/// leaves it. Available with the phase 7b constructor only.
/// </summary>
public sealed partial class ChartViewModel
{
    private readonly IHistoryRangeService? _rangeService;
    private readonly IFileDialogs? _fileDialogs;
    private readonly bool _isDemo;
    private readonly TimeProvider _time = TimeProvider.System;
    private DateOnly? _appliedFrom;
    private DateOnly? _appliedTo;

    /// <summary>« Custom » is offered (phase 7b constructor).</summary>
    public bool IsCustomRangeAvailable => _rangeService is not null;

    /// <summary>True while the free range is shown (the preset range buttons are then unselected).</summary>
    [ObservableProperty]
    public partial bool IsCustomRange { get; private set; }

    /// <summary>« From » of the flyout.</summary>
    [ObservableProperty]
    public partial DateOnly? CustomFrom { get; set; }

    /// <summary>« To » of the flyout.</summary>
    [ObservableProperty]
    public partial DateOnly? CustomTo { get; set; }

    /// <summary>Why the flyout dates can't be applied ("Date is in the future"…); empty when valid or incomplete.</summary>
    [ObservableProperty]
    public partial string CustomRangeError { get; private set; } = string.Empty;

    /// <summary>« Apply » enabled.</summary>
    public bool CanApplyCustomRange =>
        IsCustomRangeAvailable && ValidateRange(CustomFrom, CustomTo, Today, _texts) is null;

    /// <summary>Free range shown: first date; null without free range.</summary>
    public DateOnly? AppliedFrom => IsCustomRange ? _appliedFrom : null;

    /// <summary>Free range shown: last date; null without free range.</summary>
    public DateOnly? AppliedTo => IsCustomRange ? _appliedTo : null;

    /// <summary>Earliest date of the date pickers.</summary>
    public static DateOnly MinDate => QueryDateParser.MinDate;

    /// <summary>
    /// Today (local, <see cref="HistoryCalendar.Today"/>: same date as the history services), latest date of the date
    /// pickers, bound of the zoom and reference of the Compare window.
    /// </summary>
    public DateOnly Today => HistoryCalendar.Today(_time);

    /// <summary>« Custom ».</summary>
    public string CustomRangeText => _texts.ChartCustomRange;

    /// <summary>« From ».</summary>
    public string CustomFromText => _texts.ChartFrom;

    /// <summary>« To ».</summary>
    public string CustomToText => _texts.ChartTo;

    /// <summary>« Apply ».</summary>
    public string ApplyText => _texts.ChartApply;

    /// <summary>
    /// Error of a free range, null when valid: incomplete or From ≥ To → "Invalid date", To after today → "Date is in
    /// the future", From before 1999-01-04 → "No rates before Jan 4, 1999".
    /// </summary>
    public static string? ValidateRange(DateOnly? from, DateOnly? to, DateOnly today, IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        if (from is not { } f || to is not { } t) return texts.InvalidDate;
        if (t > today || f > today) return texts.DateInFuture;
        if (f < QueryDateParser.MinDate) return texts.NoRatesBefore;
        if (f >= t) return texts.InvalidDate;
        return null;
    }

    /// <summary>
    /// Preset range whose date formats (axis, hover, legend) suit a free range of this length (phase 11: 3M included;
    /// Max never, its formats are those of 5Y).
    /// </summary>
    internal static HistoryRange TextRangeFor(DateOnly from, DateOnly to)
    {
        int days = to.DayNumber - from.DayNumber;
        if (days <= 8) return HistoryRange.Week;
        if (days <= 62) return HistoryRange.Month;
        if (days <= 124) return HistoryRange.ThreeMonths;
        if (days <= 731) return HistoryRange.Year;
        return HistoryRange.FiveYears;
    }

    /// <summary>Shows the free range of the flyout (« Apply »).</summary>
    [RelayCommand(CanExecute = nameof(CanApplyCustomRange))]
    private async Task ApplyCustomRangeAsync()
    {
        if (!CanApplyCustomRange) return;
        ClearZoom(); // Phase 11 : le flyout Custom efface l'état zoomé.
        _appliedFrom = CustomFrom;
        _appliedTo = CustomTo;
        IsCustomRange = true;
        NotifyAppliedRange();
        await EnsureLoadedAsync();
    }

    partial void OnCustomFromChanged(DateOnly? value) => RevalidateCustomRange();

    partial void OnCustomToChanged(DateOnly? value) => RevalidateCustomRange();

    partial void OnIsCustomRangeChanged(bool value) => NotifyAppliedRange();

    /// <summary>Flyout dates at opening: the preset range shown (From = start, To = today).</summary>
    private void InitCustomRangeDates()
    {
        DateOnly today = Today;
        CustomFrom = Range.From(today);
        CustomTo = today;
    }

    private void RevalidateCustomRange()
    {
        // _texts is null while the base constructor initializes the generated properties.
        if (_texts is null) return;
        CustomRangeError = CustomFrom is null || CustomTo is null ? string.Empty : ValidateRange(CustomFrom, CustomTo, Today, _texts) ?? string.Empty;
        OnPropertyChanged(nameof(CanApplyCustomRange));
        ApplyCustomRangeCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Series to show for <paramref name="quote"/>: free range when applied, otherwise the preset range.</summary>
    private ChartLoadKey CurrentKey(CurrencyCode quote) =>
        IsCustomRange && _appliedFrom is { } from && _appliedTo is { } to
            ? new ChartLoadKey(Base, quote, TextRangeFor(from, to), from, to)
            : new ChartLoadKey(Base, quote, Range, null, null);

    /// <summary>Dates of <paramref name="key"/> (preset range: start → today).</summary>
    private (DateOnly From, DateOnly To) DatesOf(ChartLoadKey key)
    {
        if (key is { From: { } from, To: { } to }) return (from, to);
        DateOnly today = Today;
        return (key.Range.From(today), today);
    }

    private Task<RateSeries?> FetchChartSeriesAsync(ChartLoadKey key, CancellationToken ct) =>
        key is { From: { } from, To: { } to } && _rangeService is { } ranges
            ? ranges.GetRangeAsync(key.Base, key.Quote, from, to, HistoryDetail.Chart, ct)
            : _history.GetSeriesAsync(key.Base, key.Quote, key.Range, ct);
}
