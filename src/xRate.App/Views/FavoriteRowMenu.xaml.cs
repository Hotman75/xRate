using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Context menu of a favorite row (3.11). Each item runs a command of <see cref="ViewModel"/>; Edit amount,
/// Move up and Move down follow their CanExecute (row without rate, first / last row). The root is a
/// MenuFlyout (not a FrameworkElement), so the commands are assigned here instead of through x:Bind.
/// Phase 6: "Create alert…" → <see cref="FavoritesViewModel.RequestCreateAlert"/> of the list that shows the row
/// (found from the element the menu is shown at); the host (MainView) then opens the editor anchored to the row.
/// </summary>
public sealed partial class FavoriteRowMenu : MenuFlyout
{
    private FavoriteRowViewModel? _viewModel;

    public FavoriteRowMenu()
    {
        InitializeComponent();
        Opening += (_, _) => UpdateCompareItem();
    }

    /// <summary>Row the menu acts on (set by <see cref="FavoriteRow"/>, follows container recycling).</summary>
    public FavoriteRowViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            EditAmountItem.Command = value?.BeginEditCommand;
            CopyAmountItem.Command = value?.CopyAmountCommand;
            CopyAmountWithCodeItem.Command = value?.CopyAmountWithCodeCommand;
            CopyRateItem.Command = value?.CopyRateCommand;
            MoveUpItem.Command = value?.MoveUpCommand;
            MoveDownItem.Command = value?.MoveDownCommand;
            RemoveItem.Command = value?.RemoveCommand;
            CompareItem.Command = value?.ToggleCompareCommand;
            UpdateCompareItem();
        }
    }

    // Compare entry: visible in Compare mode only, text follows the state of the row (CompareMenuText).
    private void UpdateCompareItem()
    {
        bool visible = _viewModel is { IsCompareMode: true };
        CompareItem.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (_viewModel is { } row) CompareItem.Text = row.CompareMenuText;
    }

    private void OnCreateAlertClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel is { } row && FindSection(Target)?.ViewModel is { } favorites)
            favorites.RequestCreateAlert(row);
    }

    /// <summary>Favorites section that contains <paramref name="element"/> (the ListViewItem of the row).</summary>
    private static FavoritesSection? FindSection(DependencyObject? element)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is FavoritesSection section) return section;
        }
        return null;
    }
}
