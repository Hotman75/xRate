using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace xRate.App.Views;

/// <summary>
/// Right side of the compact input row: the ✕ that clears the amount (Escape keeps closing the window) and the room
/// left to the result of a calculation or, without one, to the shortcut reminder; each gives way as a whole when a
/// long amount needs the space.
/// </summary>
public sealed partial class CompactView
{
    /// <summary>Constructor: no built-in clear button next to ours, result and key caps shown only when they fit.</summary>
    private void InitializeInputRow()
    {
        NativeClearButton.Hide(AmountBox);
        KeyCapsHost.SizeChanged += (_, _) => UpdateInputRowFit();
        ComputedText.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => UpdateInputRowFit());
        UpdateInputRowFit();
    }

    private void OnClearClick(object sender, RoutedEventArgs e)
    {
        _viewModel?.ClearText();
        AmountBox.Focus(FocusState.Programmatic);
    }

    /// <summary>Opacity, not Visibility: the layout must not depend on the result.</summary>
    private void UpdateInputRowFit()
    {
        ComputedAmountFit.Collapse(ComputedText);
        if (ComputedText.Text.Length > 0)
        {
            KeyCaps.Opacity = 0;
            ComputedText.Opacity = ComputedAmountFit.Fits(ComputedText, KeyCapsHost.ActualWidth) ? 1 : 0;
            return;
        }

        double needed = KeyCaps.Spacing * (KeyCaps.Children.Count - 1);
        foreach (var cap in KeyCaps.Children)
        {
            cap.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            needed += cap.DesiredSize.Width;
        }
        KeyCaps.Opacity = needed <= KeyCapsHost.ActualWidth ? 1 : 0;
    }
}
