using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace xRate.App.Views;

/// <summary>
/// Attachable helper: when a TextBox gets focus from a pointer (mouse, pen, touch) while it was not focused,
/// the caret goes to the end of the text with no selection. Already focused: standard click behaviour.
/// Programmatic and keyboard focus are untouched. No reflection (trim-safe).
/// </summary>
public sealed class CaretToEndOnPointerFocus
{
    private readonly TextBox _box;
    private bool _pending;
    private bool _pressed;

    private CaretToEndOnPointerFocus(TextBox box) => _box = box;

    /// <summary>Wires the behaviour on <paramref name="box"/> (call once, after InitializeComponent).</summary>
    public static void Attach(TextBox box)
    {
        ArgumentNullException.ThrowIfNull(box);
        CaretToEndOnPointerFocus helper = new(box);
        box.GotFocus += helper.OnGotFocus;
        box.LostFocus += helper.OnLostFocus;
        box.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(helper.OnPointerPressed), true);
        box.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(helper.OnPointerReleased), true);
        box.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(helper.OnPointerCaptureLost), true);
        box.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler(helper.OnPointerCanceled), true);
    }

    private void OnGotFocus(object sender, RoutedEventArgs e)
    {
        if (_box.FocusState != FocusState.Pointer) return;
        if (_pressed)
        {
            // Press in progress: PointerReleased places the caret (never while the button is down: it would move the drag anchor).
            _pending = true;
            return;
        }

        // Focus given from Tapped (after the release): nothing will release, place the caret now. No _pending.
        _box.DispatcherQueue.TryEnqueue(() =>
        {
            if (_pressed)
            {
                // A press started in between (or arrived after GotFocus): let its release do the work.
                _pending = true;
                return;
            }
            if (_box.FocusState != FocusState.Unfocused && _box.SelectionLength == 0) MoveCaretToEnd();
        });
    }

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e) => _pressed = true;

    private void OnPointerReleased(object sender, PointerRoutedEventArgs e) => EndPress();

    private void OnPointerCaptureLost(object sender, PointerRoutedEventArgs e) => EndPress();

    private void OnPointerCanceled(object sender, PointerRoutedEventArgs e) => EndPress();

    private void EndPress()
    {
        _pressed = false;
        if (!_pending) return;
        _pending = false;
        if (_box.SelectionLength == 0) MoveCaretToEnd();
    }

    private void OnLostFocus(object sender, RoutedEventArgs e)
    {
        _pending = false;
        _pressed = false;
    }

    private void MoveCaretToEnd() => _box.Select(_box.Text.Length, 0);
}
