using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Zoom of the chart card (phase 11 §3.3): the zoom reloads the sub-window through the free range path
/// (<see cref="IHistoryRangeService"/>), never by scaling the drawn geometry. Floor of 7 days, bounds MinDate and today
/// (<see cref="ZoomWindow"/>); the range shown before the first zoom is remembered (<see cref="ResetZoomCommand"/> goes
/// back to it); a range segment or the Custom flyout clears the zoomed state; never persisted. Ctrl+wheel steps through
/// the preset ranges (<see cref="StepRange"/>, persisted like a click). Same zoom in Compare mode. Each zoom is
/// announced (« Showing 12 Nov to 3 Dec 2026 »), as the reset (« Zoom reset »). Available with the phase 7b constructor.
/// </summary>
public sealed partial class ChartViewModel
{
    private readonly IAnnouncer? _announcer;

    // Range shown before the first zoom: preset range (From/To null) or free range.
    private ZoomOrigin? _zoomOrigin;

    // Hover is the automatic resting reading (last point), not a point read by the user: it is no zoom pivot.
    private bool _hoverAtRest;

    /// <summary>The zoom is offered (phase 7b constructor: the zoom goes through the free range).</summary>
    public bool IsZoomAvailable => _rangeService is not null;

    /// <summary>True while a zoomed window is shown (« Reset zoom » button visible).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ResetZoomCommand))]
    public partial bool IsZoomed { get; private set; }

    /// <summary>« Reset zoom » (button: accessible name and tooltip).</summary>
    public string ResetZoomText => _texts.ChartResetZoom;

    /// <summary>« + » enabled: the window shown can still be halved (floor of 7 days).</summary>
    public bool CanZoomIn => IsZoomAvailable && Quote is not null && CurrentWindow().CanZoomIn;

    /// <summary>« - » enabled: the window shown can still be widened (bounds MinDate and today).</summary>
    public bool CanZoomOut => IsZoomAvailable && Quote is not null && CurrentWindow().CanZoomOut(Today);

    /// <summary>
    /// Selection band released (or any explicit window): shows <paramref name="a"/> – <paramref name="b"/> in any order,
    /// widened to 7 days and kept within the bounds. False when unavailable or unchanged.
    /// </summary>
    public Task<bool> ZoomToDatesAsync(DateOnly a, DateOnly b) =>
        IsZoomAvailable ? ApplyZoomAsync(ZoomWindow.Create(a, b, Today)) : Task.FromResult(false);

    /// <summary>
    /// Ctrl+wheel: next longer (<paramref name="direction"/> &gt; 0) or shorter (&lt; 0) preset range, 1W → Max, without
    /// wrapping around. From a free or zoomed window, the step starts from the nearest preset range (that range itself
    /// at either end of the ladder). Persisted like a click on the segment; announced. False when nothing changes.
    /// </summary>
    public async Task<bool> StepRange(int direction)
    {
        if (direction == 0 || _disposed) return false;

        HistoryRange? target;
        if (IsCustomRange && _appliedFrom is { } from && _appliedTo is { } to)
        {
            HistoryRange nearest = HistoryRangeLadder.Nearest(from, to, Today);
            target = (direction > 0 ? HistoryRangeLadder.Next(nearest) : HistoryRangeLadder.Previous(nearest)) ?? nearest;
        }
        else
        {
            target = direction > 0 ? HistoryRangeLadder.Next(Range) : HistoryRangeLadder.Previous(Range);
        }
        if (target is not { } range) return false;

        _announcer?.Announce(_texts.RangeAccessibleName(range));
        await SelectRangeAsync(range);
        return true;
    }

    /// <summary>« + » / « = »: window halved around the point read (or its center).</summary>
    [RelayCommand(CanExecute = nameof(CanZoomIn), AllowConcurrentExecutions = true)]
    private Task<bool> ZoomInAsync() =>
        CanZoomIn ? ApplyZoomAsync(CurrentWindow().ZoomIn(ZoomAnchor, Today)) : Task.FromResult(false);

    /// <summary>
    /// « - »: window doubled around the point read (or its center), symmetric of « + ». Once the doubled window covers
    /// the range shown before the first zoom (which itself contains the window shown), the zoom is left: back to that
    /// range, as « Reset zoom ». A further « - » widens again from it.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanZoomOut), AllowConcurrentExecutions = true)]
    private async Task<bool> ZoomOutAsync()
    {
        if (!CanZoomOut) return false;
        ZoomWindow current = CurrentWindow();
        ZoomWindow widened = current.ZoomOut(ZoomAnchor, Today);
        if (IsZoomed && _zoomOrigin is { } origin
            && OriginWindow(origin) is var back && back.Contains(current) && widened.Contains(back))
        {
            await ResetZoomAsync();
            return true;
        }
        return await ApplyZoomAsync(widened);
    }

    /// <summary>
    /// Resting reading on the last point (shown at rest by the card): same reading as <see cref="HoverIndex"/> on the last
    /// point, but not a zoom pivot (« + » / « - » then scale around the center of the window).
    /// </summary>
    public void RestHoverOnLastPoint()
    {
        Hover = ChartHitTester.At(Layout, Layout.Samples.Count - 1);
        _hoverAtRest = true;
    }

    /// <summary>Reading asked by the user (pointer, arrows, index) or cleared: a zoom pivot again.</summary>
    private void SetUserHover(ChartHit? hit)
    {
        _hoverAtRest = false;
        Hover = hit;
    }

    /// <summary>Window of the range shown before the first zoom.</summary>
    private ZoomWindow OriginWindow(ZoomOrigin origin) =>
        origin is { From: { } from, To: { } to } ? new ZoomWindow(from, to) : ZoomWindow.ForRange(origin.Range, Today);

    /// <summary>« 0 », double-click, Esc or « Reset zoom »: back to the range shown before the first zoom.</summary>
    [RelayCommand(CanExecute = nameof(IsZoomed), AllowConcurrentExecutions = true)]
    private async Task ResetZoomAsync()
    {
        if (!IsZoomed || _zoomOrigin is not { } origin) return;

        _zoomOrigin = null;
        IsZoomed = false;
        if (origin is { From: { } from, To: { } to })
        {
            _appliedFrom = from;
            _appliedTo = to;
            IsCustomRange = true;
            NotifyAppliedRange();
        }
        else
        {
            IsCustomRange = false;
            Range = origin.Range;
        }
        _announcer?.Announce(_texts.ChartZoomReset);
        await EnsureLoadedAsync();
    }

    /// <summary>Window shown: free range when applied, otherwise the preset range ending today.</summary>
    private ZoomWindow CurrentWindow() =>
        IsCustomRange && _appliedFrom is { } from && _appliedTo is { } to
            ? new ZoomWindow(from, to)
            : ZoomWindow.ForRange(Range, Today);

    /// <summary>
    /// Date of the point read (Compare chart in Compare mode), the zoom pivot; null without reading or when the reading is
    /// the resting one (<see cref="RestHoverOnLastPoint"/>): otherwise the pivot would stick to the right edge and « - »
    /// would only widen to the left, never coming back to the range shown before the zoom.
    /// </summary>
    private DateOnly? ZoomAnchor => IsCompare ? Comparison.Hover?.Date : _hoverAtRest ? null : Hover?.Sample.Date;

    private async Task<bool> ApplyZoomAsync(ZoomWindow window)
    {
        if (_disposed || !IsZoomAvailable) return false;
        ZoomWindow current = CurrentWindow();
        // Same window as the one shown (preset range included): nothing to zoom, nothing announced.
        if (window == current) return false;

        if (!IsZoomed)
        {
            _zoomOrigin = IsCustomRange && _appliedFrom is { } from && _appliedTo is { } to
                ? new ZoomOrigin(Range, from, to)
                : new ZoomOrigin(Range, null, null);
        }

        _appliedFrom = window.From;
        _appliedTo = window.To;
        IsZoomed = true;
        IsCustomRange = true;
        NotifyAppliedRange();

        var (fromText, toText) = ChartTextFormatter.ZoomDates(window.From, window.To, UserCulture.Current);
        _announcer?.Announce(_texts.ChartZoomShowing(fromText, toText));
        await EnsureLoadedAsync();
        return true;
    }

    /// <summary>A range segment or the Custom flyout leaves the zoomed state (no announcement).</summary>
    private void ClearZoom()
    {
        _zoomOrigin = null;
        IsZoomed = false;
    }

    private void NotifyAppliedRange()
    {
        OnPropertyChanged(nameof(AppliedFrom));
        OnPropertyChanged(nameof(AppliedTo));
        NotifyZoomCommands();
    }

    private void NotifyZoomCommands()
    {
        // _texts is null while the generated properties are initialized.
        if (_texts is null) return;
        OnPropertyChanged(nameof(CanZoomIn));
        OnPropertyChanged(nameof(CanZoomOut));
        ZoomInCommand.NotifyCanExecuteChanged();
        ZoomOutCommand.NotifyCanExecuteChanged();
    }

    partial void OnRangeChanged(HistoryRange value) => NotifyZoomCommands();

    partial void OnQuoteChanged(CurrencyCode? value) => NotifyZoomCommands();

    /// <summary>Range shown before the first zoom.</summary>
    private readonly record struct ZoomOrigin(HistoryRange Range, DateOnly? From, DateOnly? To);
}
