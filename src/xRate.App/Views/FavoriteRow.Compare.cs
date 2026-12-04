using System;
using Microsoft.UI.Xaml;
using xRate.App.Controls;

namespace xRate.App.Views;

/// <summary>
/// Compare dot of the row (docs/v2/RETOURS-TESTS.md D6): an 8 px disc after the currency code, shown only when the row
/// is on a chart curve (Compare mode and rank 1 to 4), filled with the color of that curve. Non-interactive and hidden
/// from accessibility (the curves are turned on or off with the chart chips).
/// </summary>
public sealed partial class FavoriteRow
{
    // Contrast theme followed while the row is loaded (HighContrastWatcher: guarded, any thread).
    private bool _contrastWatched;

    private void UpdateCompare()
    {
        int slot = _viewModel is { IsCompareMode: true } row ? row.CompareSlot : 0;
        VisualStateManager.GoToState(this, slot switch
        {
            1 => nameof(CompareSlot1),
            2 => nameof(CompareSlot2),
            3 => nameof(CompareSlot3),
            4 => nameof(CompareSlot4),
            _ => nameof(CompareOff),
        }, useTransitions: false);
        if (slot is < 1 or > 4) DotEllipse.Visibility = Visibility.Collapsed;
    }

    // ---------- Contrast theme ----------

    private void OnCompareLoaded(object sender, RoutedEventArgs e)
    {
        if (!_contrastWatched)
        {
            _contrastWatched = true;
            HighContrastWatcher.Changed += OnHighContrastChanged;
        }
        UpdateCompare();
    }

    private void OnCompareUnloaded(object sender, RoutedEventArgs e)
    {
        if (!_contrastWatched) return;
        _contrastWatched = false;
        HighContrastWatcher.Changed -= OnHighContrastChanged;
    }

    // Raised off the UI thread; the callback may run after the window closed.
    private void OnHighContrastChanged(object? sender, EventArgs e) =>
        DispatcherQueue?.TryEnqueue(() =>
        {
            if (!IsLoaded) return;
            try
            {
                UpdateCompare();
            }
            catch (System.Runtime.InteropServices.COMException ex)
            {
                System.Diagnostics.Debug.WriteLine($"FavoriteRow: compare dot not updated: {ex.Message}");
            }
        });
}
