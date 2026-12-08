using Microsoft.UI.Xaml;

namespace xRate.App.Views;

/// <summary>
/// "Quick table…" → <see cref="xRate.Presentation.ViewModels.FavoritesViewModel.QuickTableFor"/> of the list that
/// shows the row, then a read-only flyout anchored to the row. Opened on the next dispatcher turn: the menu is
/// still closing when the item is clicked.
/// </summary>
public sealed partial class FavoriteRowMenu
{
    private void OnQuickTableClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel is not { } row || Target is not FrameworkElement anchor) return;
        if (FindSection(anchor)?.ViewModel?.QuickTableFor(row) is not { } table) return;
        anchor.DispatcherQueue.TryEnqueue(() =>
        {
            if (anchor.XamlRoot is not null) QuickTablePresenter.Show(anchor, table);
        });
    }

    /// <summary>The table needs a rate: the item is disabled while the row has none.</summary>
    private void UpdateQuickTableItem() => QuickTableItem.IsEnabled = _viewModel?.Rate is not null;
}
