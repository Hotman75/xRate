using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Context menu of a favorite row (3.11). Each item runs a command of <see cref="ViewModel"/>; Edit amount,
/// Move up and Move down follow their CanExecute (row without rate, first / last row). The root is a
/// MenuFlyout (not a FrameworkElement), so the commands are assigned here instead of through x:Bind.
/// </summary>
public sealed partial class FavoriteRowMenu : MenuFlyout
{
    private FavoriteRowViewModel? _viewModel;

    public FavoriteRowMenu()
    {
        InitializeComponent();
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
        }
    }
}
