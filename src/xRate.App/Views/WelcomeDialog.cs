using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using xRate.App.Windowing;
using xRate.Presentation.Onboarding;

namespace xRate.App.Views;

/// <summary>
/// Shows the welcome in a ContentDialog. The buttons (Get started / Skip) are in <see cref="WelcomeView"/>
/// (the picker replaces them in place): the dialog has no button of its own, closes when
/// <see cref="OnboardingViewModel.Finished"/> is raised and cannot be closed otherwise (Esc ignored).
/// While it is open, <see cref="WelcomeDialogSizer"/> keeps it whole inside the window (window grown, otherwise body
/// scrolling), so the buttons are always visible.
/// </summary>
public static class WelcomeDialog
{
    /// <summary>Shows the welcome; the task completes when the dialog closes (after Complete or Skip).</summary>
    public static Task ShowAsync(XamlRoot xamlRoot, OnboardingViewModel viewModel) => ShowAsync(xamlRoot, viewModel, host: null);

    /// <summary>
    /// Shows the welcome; the task completes when the dialog closes (after Complete or Skip). <paramref name="host"/>:
    /// window grown to the dialog height while it is open (null: the dialog body scrolls when the window is too short).
    /// </summary>
    public static async Task ShowAsync(XamlRoot xamlRoot, OnboardingViewModel viewModel, IModalHeightHost? host)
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

        // The dialog lives in the popup root, outside the window content: it does not inherit the RequestedTheme the app
        // sets on the window root (AppearanceService), so it would follow the Windows theme (dark dialog in a light app).
        // It takes the root's actual theme, and follows it while open (theme changed in Windows or in the settings).
        var themeSource = xamlRoot.Content as FrameworkElement;
        void ApplyTheme() => dialog.RequestedTheme = themeSource?.ActualTheme ?? ElementTheme.Default;
        void OnRootThemeChanged(FrameworkElement sender, object args) => ApplyTheme();
        ApplyTheme();

        using var sizer = new WelcomeDialogSizer(xamlRoot, view, host);

        void OnFinished(object? sender, EventArgs e) => dialog.Hide();
        void OnClosing(ContentDialog sender, ContentDialogClosingEventArgs args)
        {
            if (!viewModel.IsFinished) args.Cancel = true;
        }
        void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
        {
            sizer.Refresh();
            view.FocusPrimary();
        }

        viewModel.Finished += OnFinished;
        dialog.Closing += OnClosing;
        dialog.Opened += OnOpened;
        if (themeSource is not null) themeSource.ActualThemeChanged += OnRootThemeChanged;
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
            if (themeSource is not null) themeSource.ActualThemeChanged -= OnRootThemeChanged;
        }
    }
}
