using System;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace xRate.App.Controls;

/// <summary>Inputs of <see cref="HistoryChart"/>: pointer (mouse, pen, touch), keyboard and focus.</summary>
public sealed partial class HistoryChart
{
    private uint? _capturedPointerId;
    private bool _pointerOver;

    /// <summary>
    /// Set by a keyboard step, consumed by the next HoverText change (screen reader notification). Reset by pointer
    /// input and after the step's dispatch pass, so a step that does not change the reading announces nothing later.
    /// </summary>
    private bool _announceReading;

    // ---------- Pointer (mouse, pen, touch) ----------

    private void Plot_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse && Plot.CapturePointer(e.Pointer))
            _capturedPointerId = e.Pointer.PointerId;
        else SelectionPressed(e); // phase 11: left mouse press arms the zoom band (nothing changes under 6 px)
        RequestHoverAt(e);
    }

    private void Plot_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (SelectionMoved(e)) return;
        // Touch / pen read only while pressed (dragging); the mouse reads on hover.
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse && _capturedPointerId != e.Pointer.PointerId) return;
        RequestHoverAt(e);
    }

    private void Plot_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (SelectionReleased(e)) return;
        if (_capturedPointerId == e.Pointer.PointerId) Plot.ReleasePointerCapture(e.Pointer);
    }

    private void Plot_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (_capturedPointerId == e.Pointer.PointerId) return; // dragging outside keeps the reading
        if (!Selector.Exit(e)) return; // captured band: the drag goes on outside
        ClearReading();
    }

    private void Plot_PointerEnded(object sender, PointerRoutedEventArgs e)
    {
        if (Selector.End(e)) UpdateHoverVisuals();
        if (_capturedPointerId != e.Pointer.PointerId) return;
        _capturedPointerId = null;
        ClearReading();
    }

    private void RequestHoverAt(PointerRoutedEventArgs e)
    {
        if (Layout is not { IsEmpty: false }) return;
        _announceReading = false;
        double x = Math.Clamp(e.GetCurrentPoint(Plot).Position.X, 0, Plot.ActualWidth);
        HoverRequested?.Invoke(this, x);
        e.Handled = true;
    }

    private void ClearReading()
    {
        _announceReading = false;
        if (Hover is not null) HoverCleared?.Invoke(this, null);
    }

    // ---------- Keyboard ----------

    protected override void OnKeyDown(KeyRoutedEventArgs e)
    {
        if (Layout is { IsEmpty: false } layout)
        {
            switch (e.Key)
            {
                case VirtualKey.Left:
                    AnnounceNextReading();
                    HoverStep?.Invoke(this, -1);
                    e.Handled = true;
                    break;
                case VirtualKey.Right:
                    AnnounceNextReading();
                    HoverStep?.Invoke(this, 1);
                    e.Handled = true;
                    break;
                case VirtualKey.Home:
                    AnnounceNextReading();
                    HoverRequested?.Invoke(this, layout.Samples[0].Position.X);
                    e.Handled = true;
                    break;
                case VirtualKey.End:
                    AnnounceNextReading();
                    HoverRequested?.Invoke(this, layout.Samples[^1].Position.X);
                    e.Handled = true;
                    break;
            }
        }
        // Phase 11 §3.3: Esc drops the band, else clears the reading, else resets the zoom; handled only if one happened.
        if (e.Key == VirtualKey.Escape) e.Handled = HandleEscape();
        if (!e.Handled) base.OnKeyDown(e);
    }

    private bool HandleEscape()
    {
        if (CancelSelection()) return true;
        if (Hover is not null && !IsReadingAtRest)
        {
            _announceReading = false;
            HoverCleared?.Invoke(this, null);
            return true;
        }
        return RequestZoom(PlotZoomCommand.Reset);
    }

    /// <summary>The reading produced by this keyboard step is announced (x:Bind updates HoverText synchronously).</summary>
    private void AnnounceNextReading()
    {
        _announceReading = true;
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => _announceReading = false);
    }

    protected override void OnLostFocus(RoutedEventArgs e)
    {
        base.OnLostFocus(e);
        // A mouse still over the chart keeps its reading; keyboard / touch readings end with the focus.
        if (_capturedPointerId is null && !_pointerOver) ClearReading();
    }

    protected override void OnPointerEntered(PointerRoutedEventArgs e)
    {
        base.OnPointerEntered(e);
        _pointerOver = true;
    }

    protected override void OnPointerExited(PointerRoutedEventArgs e)
    {
        base.OnPointerExited(e);
        _pointerOver = false;
    }
}
