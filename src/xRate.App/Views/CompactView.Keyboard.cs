using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace xRate.App.Views;

/// <summary>
/// RETOURS-TESTS §7 R5: keyboard of the compact list. The rows are one tab stop (<c>TabFocusNavigation="Once"</c> on
/// the repeater): Tab enters on the target row, ↑↓ move between rows (↑ on the first row goes back to the amount),
/// ↓ in the amount moves to the target row. Up to 17 rows no longer cost 17 Tab presses.
/// </summary>
public sealed partial class CompactView
{
    /// <summary>Constructor: keyboard handlers of the amount and of the rows.</summary>
    private void InitializeRowsKeyboard()
    {
        AmountBox.PreviewKeyDown += OnAmountPreviewKeyDown;
        RowsRepeater.KeyDown += OnRowsKeyDown;
        RowsRepeater.GettingFocus += OnRowsGettingFocus;
    }

    /// <summary>↓ in the amount: focus on the target row (the single-line box has no use for it).</summary>
    private void OnAmountPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Down) return;
        if (FocusRowAt(TargetIndex())) e.Handled = true;
    }

    /// <summary>↑↓ between rows; ↑ on the first row goes back to the amount. Handled: no XY jump out of the list.</summary>
    private void OnRowsKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is not (VirtualKey.Up or VirtualKey.Down)) return;
        int index = FocusedRowIndex(e.OriginalSource as DependencyObject);
        if (index < 0) return;

        if (e.Key == VirtualKey.Up)
        {
            e.Handled = index == 0 ? FocusAmount() : FocusRowAt(index - 1);
            return;
        }
        int count = _viewModel?.Rows.Count ?? 0;
        if (index + 1 < count) FocusRowAt(index + 1);
        // Last row: stays there (handled, no jump to another part of the window).
        e.Handled = true;
    }

    /// <summary>Tab / Shift+Tab entering the list from outside: on the target row rather than the first or last one.</summary>
    private void OnRowsGettingFocus(UIElement sender, GettingFocusEventArgs args)
    {
        if (args.FocusState != FocusState.Keyboard
            || args.Direction is not (FocusNavigationDirection.Next or FocusNavigationDirection.Previous)) return;
        if (IsInsideRows(args.OldFocusedElement)) return;
        if (RowAt(TargetIndex()) is { } target && !ReferenceEquals(args.NewFocusedElement, target.FocusTarget))
            args.TrySetNewFocusedElement(target.FocusTarget);
    }

    /// <summary>Index of the target row in <c>Rows</c> (0 when none is marked); -1 without rows.</summary>
    private int TargetIndex()
    {
        if (_viewModel is not { } vm || vm.Rows.Count == 0) return -1;
        int index = vm.Target is { } target ? vm.Rows.IndexOf(target) : -1;
        return index < 0 ? 0 : index;
    }

    /// <summary>Row element at <paramref name="index"/>, realized if needed; null out of range or list hidden.</summary>
    private CompactRow? RowAt(int index)
    {
        if (index < 0 || _viewModel is null || index >= _viewModel.Rows.Count) return null;
        if (RowsScroller.Visibility != Visibility.Visible) return null;
        return (RowsRepeater.TryGetElement(index) ?? RowsRepeater.GetOrCreateElement(index)) as CompactRow;
    }

    private bool FocusRowAt(int index)
    {
        if (RowAt(index) is not { } row) return false;
        row.StartBringIntoView();
        return row.FocusRow(FocusState.Keyboard);
    }

    /// <summary>Index of the row holding <paramref name="element"/> (a child of the repeater); -1 when outside.</summary>
    private int FocusedRowIndex(DependencyObject? element)
    {
        var child = RepeaterChildOf(element);
        return child is null ? -1 : RowsRepeater.GetElementIndex(child);
    }

    private bool IsInsideRows(DependencyObject? element) => RepeaterChildOf(element) is not null;

    /// <summary>Direct child of the repeater containing <paramref name="element"/>; null when outside the list.</summary>
    private UIElement? RepeaterChildOf(DependencyObject? element)
    {
        while (element is not null)
        {
            var parent = VisualTreeHelper.GetParent(element);
            if (ReferenceEquals(parent, RowsRepeater)) return element as UIElement;
            element = parent;
        }
        return null;
    }
}
