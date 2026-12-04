using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;

namespace xRate.App.Views;

/// <summary>
/// Temporary currency row (docs/v2/RETOURS-TESTS.md §1.3): a star (add to favorites) and a cross (close) sit right
/// after the code on the first line, always in place; the sparkline stays. The buttons are bound by x:Bind in XAML (AddToFavoritesCommand / RemoveCommand); this part
/// names them for accessibility and automation, and lets double-click ignore them.
/// </summary>
public sealed partial class FavoriteRow
{
    private void UpdateTemporaryAutomation()
    {
        if (_viewModel is not { } row) return;
        string code = row.Code.Value;
        AutomationProperties.SetAutomationId(FavoriteButton, "RowFavoriteButton_" + code);
        AutomationProperties.SetName(FavoriteButton, row.AddToFavoritesName);
        AutomationProperties.SetAutomationId(CloseButton, "RowCloseButton_" + code);
        AutomationProperties.SetName(CloseButton, row.RemoveTemporaryName);
    }

    private bool IsOnTemporaryActions(DependencyObject? element) => IsWithin(element, TemporaryActions);
}
