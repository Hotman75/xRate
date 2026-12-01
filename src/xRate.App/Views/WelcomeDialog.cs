using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.Onboarding;

namespace xRate.App.Views;

/// <summary>
/// Affiche l'accueil dans un ContentDialog. Les boutons (Get started / Skip) sont dans <see cref="WelcomeView"/>
/// (le sélecteur les remplace sur place) : le dialogue n'a pas de bouton propre, se ferme quand
/// <see cref="OnboardingViewModel.Finished"/> est levé et ne peut pas être fermé autrement (Échap ignoré).
/// </summary>
public static class WelcomeDialog
{
    /// <summary>Montre l'accueil ; la tâche se termine à la fermeture du dialogue (après Complete ou Skip).</summary>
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
