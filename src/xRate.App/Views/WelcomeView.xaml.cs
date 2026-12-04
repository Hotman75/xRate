using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Core.Currencies;
using xRate.Presentation.Onboarding;

namespace xRate.App.Views;

/// <summary>
/// Contenu du dialogue d'accueil (voir <see cref="WelcomeDialog"/>). Le ViewModel est posé par l'hôte ;
/// le sélecteur de devises s'affiche sur place quand <see cref="OnboardingViewModel.IsPickerOpen"/>.
/// </summary>
public sealed partial class WelcomeView : UserControl
{
    private OnboardingViewModel? _viewModel;

    public WelcomeView()
    {
        InitializeComponent();
    }

    /// <summary>ViewModel lié par x:Bind compilé.</summary>
    public OnboardingViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            _viewModel = value;
            WelcomePicker.ViewModel = _viewModel?.Picker;
            Bindings?.Update();
        }
    }

    /// <summary>Focus sur le bouton « Get started » (à l'ouverture du dialogue).</summary>
    public bool FocusPrimary() => WelcomeGetStartedButton.Focus(FocusState.Programmatic);

    internal static string ItemName(string code, string name) => $"{code}, {name}";

    internal static Visibility MainPanelVisibility(bool isPickerOpen) =>
        isPickerOpen ? Visibility.Collapsed : Visibility.Visible;

    internal static Visibility PickerPanelVisibility(bool isPickerOpen) =>
        isPickerOpen ? Visibility.Visible : Visibility.Collapsed;

    private void OnRemoveFavoriteClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: CurrencyInfo currency })
        {
            _viewModel?.RemoveFavoriteCommand.Execute(currency);
        }
    }

    private void OnPickerCloseRequested(object? sender, EventArgs e) => _viewModel?.ClosePickerCommand.Execute(null);
}
