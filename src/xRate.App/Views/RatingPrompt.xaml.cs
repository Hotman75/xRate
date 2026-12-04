using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.Rating;

namespace xRate.App.Views;

/// <summary>
/// Rating prompt InfoBar. Opening is driven by <see cref="RatingPromptViewModel.IsOpen"/>;
/// the InfoBar cross runs "Later" (the ViewModel then closes IsOpen).
/// </summary>
public sealed partial class RatingPrompt : UserControl
{
    private RatingPromptViewModel? _viewModel;

    public RatingPrompt()
    {
        InitializeComponent();
    }

    /// <summary>ViewModel bound by compiled x:Bind (set by the host).</summary>
    public RatingPromptViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            Bindings?.Update();
        }
    }

    private void OnClosed(InfoBar sender, InfoBarClosedEventArgs args)
    {
        // Closed by the user (cross): Later. After Rate now / Later, IsOpen is already false.
        if (_viewModel is { IsOpen: true } && args.Reason == InfoBarCloseReason.CloseButton)
        {
            _viewModel.LaterCommand.Execute(null);
        }
    }
}
