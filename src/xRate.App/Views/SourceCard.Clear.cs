using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace xRate.App.Views;

/// <summary>Clearing the amount in one go: the ✕ button, or Escape while the caret is in the amount.</summary>
public sealed partial class SourceCard
{
    private bool _composing;

    /// <summary>Constructor: Escape in the amount, and no built-in clear button next to ours.</summary>
    private void InitializeClear()
    {
        NativeClearButton.Hide(AmountBox);
        AmountBox.KeyDown += OnAmountKeyDown;
        // IME composition: Escape cancels the composition, it must not clear the whole amount.
        AmountBox.TextCompositionStarted += (_, _) => _composing = true;
        AmountBox.TextCompositionEnded += (_, _) => _composing = false;
    }

    private void OnClearClick(object sender, RoutedEventArgs e)
    {
        // Focus first: ending a row edit gives the focus back to the row when its field still has it.
        AmountBox.Focus(FocusState.Programmatic);
        _viewModel?.ClearText();
    }

    private void OnAmountKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape || _composing || _viewModel is not { HasText: true } vm) return;
        vm.ClearText();
        e.Handled = true;
    }
}
