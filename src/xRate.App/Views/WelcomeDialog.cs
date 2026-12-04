using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.Onboarding;

namespace xRate.App.Views;

/// <summary>
/// Shows the welcome in a ContentDialog. The buttons (Get started / Skip) are in <see cref="WelcomeView"/>
/// (the picker replaces them in place): the dialog has no button of its own, closes when
/// <see cref="OnboardingViewModel.Finished"/> is raised and cannot be closed otherwise (Esc ignored).
/// </summary>
public static class WelcomeDialog
{
    /// <summary>Shows the welcome; the task completes when the dialog closes (after Complete or Skip).</summary>
    public static async Task ShowAsync(XamlRoot xamlRoot, OnboardingViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(xamlRoot);
        ArgumentNullException.ThrowIfNull(viewModel);

        var view = new WelcomeView { ViewModel = viewModel };
        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Content = view,
            DefaultButton = ContentDialogButton.None,
            MinWidth = 360,
            Padding = new Thickness(0),
        };
        AutomationProperties.SetAutomationId(dialog, "WelcomeDialog");
        AutomationProperties.SetName(dialog, viewModel.Texts.WelcomeTitle);

        void OnFinished(object? sender, EventArgs e) => dialog.Hide();
        void OnClosing(ContentDialog sender, ContentDialogClosingEventArgs args)
        {
            if (!viewModel.IsFinished) args.Cancel = true;
        }
        void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args) => view.FocusPrimary();

        viewModel.Finished += OnFinished;
        dialog.Closing += OnClosing;
        dialog.Opened += OnOpened;
        try
        {
            if (viewModel.IsFinished) return;
            await dialog.ShowAsync();
        }
        finally
        {
            viewModel.Finished -= OnFinished;
            dialog.Closing -= OnClosing;
            dialog.Opened -= OnOpened;
        }
    }
}
