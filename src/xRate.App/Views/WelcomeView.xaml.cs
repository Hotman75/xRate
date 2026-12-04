using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Core.Currencies;
using xRate.Presentation.Onboarding;

namespace xRate.App.Views;

/// <summary>
/// Content of the welcome dialog (see <see cref="WelcomeDialog"/>). The ViewModel is set by the host;
/// the currency picker is shown in place when <see cref="OnboardingViewModel.IsPickerOpen"/>.
/// </summary>
public sealed partial class WelcomeView : UserControl
{
    private OnboardingViewModel? _viewModel;

    public WelcomeView()
    {
        InitializeComponent();
    }

    /// <summary>ViewModel bound by compiled x:Bind.</summary>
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

    /// <summary>Focus on the "Get started" button (when the dialog opens).</summary>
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
