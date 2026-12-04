using Microsoft.UI.Xaml;

namespace xRate.App.Views;

/// <summary>
/// Phase 7b: "Set custom rate…" → <see cref="xRate.Presentation.ViewModels.FavoritesViewModel.RequestSetCustomRate"/>
/// of the list that shows the row; the host (MainView) then opens the custom rate editor anchored to the row.
/// </summary>
public sealed partial class FavoriteRowMenu
{
    private void OnSetCustomRateClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel is { } row && FindSection(Target)?.ViewModel is { } favorites)
            favorites.RequestSetCustomRate(row);
    }
}
