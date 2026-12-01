using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.Rating;

namespace xRate.App.Views;

/// <summary>
/// InfoBar de demande de note. Ouverture pilotée par <see cref="RatingPromptViewModel.IsOpen"/> ;
/// la croix de l'InfoBar exécute « Later » (le ViewModel referme alors IsOpen).
/// </summary>
public sealed partial class RatingPrompt : UserControl
{
    private RatingPromptViewModel? _viewModel;

    public RatingPrompt()
    {
        InitializeComponent();
    }

    /// <summary>ViewModel lié par x:Bind compilé (posé par l'hôte).</summary>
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
        // Fermeture par l'utilisateur (croix) : Later. Après Rate now / Later, IsOpen est déjà faux.
        if (_viewModel is { IsOpen: true } && args.Reason == InfoBarCloseReason.CloseButton)
        {
            _viewModel.LaterCommand.Execute(null);
        }
    }
}
