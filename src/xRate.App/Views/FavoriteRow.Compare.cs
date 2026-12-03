using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using xRate.App.Controls;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Compare dot of the row (phase 11 §3.4): shown in Compare mode between the name and the sparkline, filled with the
/// color of the series when compared (rank 1 = selected favorite, locked, blue), outlined otherwise, disabled with
/// a tooltip once four series are shown. A click on the dot runs ToggleCompareCommand (bound in XAML) and never
/// selects the row; elsewhere on the row the selection works as usual.
/// </summary>
public sealed partial class FavoriteRow
{
    /// <summary>Row width under which the Compare columns are tightened (360 px window), so the name stays readable.</summary>
    private const double NarrowRowWidth = 360;

    // Contrast theme followed while the row is loaded (HighContrastWatcher: guarded, any thread).
    private bool _contrastWatched;

    private void UpdateCompare()
    {
        if (_viewModel is not { IsCompareMode: true } row)
        {
            CompareDotHost.Visibility = Visibility.Collapsed;
            VisualStateManager.GoToState(this, nameof(CompareOff), useTransitions: false);
            ToolTipService.SetToolTip(CompareDotHost, null);
            ApplyCompareLayout();
            return;
        }

        CompareDotHost.Visibility = Visibility.Visible;
        VisualStateManager.GoToState(this, row.CompareSlot switch
        {
            1 => nameof(CompareSlot1),
            2 => nameof(CompareSlot2),
            3 => nameof(CompareSlot3),
            4 => nameof(CompareSlot4),
            _ => nameof(CompareOff),
        }, useTransitions: false);

        bool limited = row.CompareSlot == 0 && !row.CanToggleCompare;
        bool highContrast = HighContrastWatcher.IsOn;
        CompareDotButton.IsChecked = row.CompareSlot > 0;
        DotCheck.Glyph = row.IsCompareLocked ? "" : ""; // lock for the selected favorite, check otherwise
        CompareDotButton.Opacity = limited && !highContrast ? 0.38 : 1;
        DotEllipse.StrokeDashArray = limited && highContrast ? new DoubleCollection { 2, 1.5 } : null;
        AutomationProperties.SetAutomationId(CompareDotButton, "FavoriteCompareToggle_" + row.Code.Value);
        AutomationProperties.SetName(CompareDotButton, row.CompareToggleName);
        ToolTipService.SetToolTip(CompareDotHost, row.IsCompareLimitReached ? row.CompareLimitText : null);
        ApplyCompareLayout();
    }

    /// <summary>Compare mode at 360 px: sparkline 44, amount column 92 (as the mockup), narrower dot. Untouched outside Compare.</summary>
    private void ApplyCompareLayout()
    {
        bool narrow = _viewModel is { IsCompareMode: true } && RootGrid.ActualWidth is > 0 and < NarrowRowWidth;
        FlagControl.Margin = new Thickness(0, 0, narrow ? 10 : 12, 0);
        CompareDotHost.Width = narrow ? 28 : 32;
        SparklineControl.Width = narrow ? 44 : 56;
        SparklineControl.Margin = new Thickness(0, 0, narrow ? 12 : 18, 0);
        AmountColumn.Width = new GridLength(narrow ? 92 : 104);
    }

    private void OnRootSizeChanged(object sender, SizeChangedEventArgs e) => ApplyCompareLayout();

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

    // The toggle flips its own IsChecked on click: put it back on the state of the list once the command ran.
    private void OnCompareDotClick(object sender, RoutedEventArgs e) =>
        DispatcherQueue?.TryEnqueue(UpdateCompare);

    // Reaches the host only when the button did not take the gesture (disabled dot): no selection, no edit.
    private void OnCompareHostPointerPressed(object sender, PointerRoutedEventArgs e) => e.Handled = true;

    private void OnCompareHostPointerReleased(object sender, PointerRoutedEventArgs e) => e.Handled = true;

    private void OnCompareHostTapped(object sender, TappedRoutedEventArgs e) => e.Handled = true;
}
