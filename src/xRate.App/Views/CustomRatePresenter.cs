using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Shows a <see cref="CustomRateFlyout"/> in a Flyout anchored to an element (menu "Set custom rate…" of a favorite
/// on the main screen, phase 7b). Focus in the rate on Opened; the flyout closes when the editor raises
/// <see cref="CustomRateFlyout.Completed"/> (saved, market rate restored). One-shot: released when it closes.
/// </summary>
public static class CustomRatePresenter
{
    private const double EditorWidth = 264;

    /// <summary>Opens <paramref name="editor"/> in a flyout anchored to <paramref name="anchor"/> (bottom placement).</summary>
    public static void Show(FrameworkElement anchor, CustomRateViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        ArgumentNullException.ThrowIfNull(editor);

        var view = new CustomRateFlyout { ViewModel = editor };
        var presenterStyle = new Style(typeof(FlyoutPresenter));
        presenterStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(16)));
        presenterStyle.Setters.Add(new Setter(FrameworkElement.MaxWidthProperty, EditorWidth + 34));

        var flyout = new Flyout
        {
            Content = view,
            Placement = FlyoutPlacementMode.Bottom,
            FlyoutPresenterStyle = presenterStyle,
        };

        void OnCompleted(object? s, EventArgs e) => flyout.Hide();

        // Flyout content is laid out after Opened: focus on the next dispatcher turn.
        void OnFlyoutOpened(object? s, object e) => view.DispatcherQueue.TryEnqueue(view.FocusRate);

        void OnFlyoutClosed(object? s, object e)
        {
            view.Completed -= OnCompleted;
            flyout.Opened -= OnFlyoutOpened;
            flyout.Closed -= OnFlyoutClosed;
            view.ViewModel = null;
        }

        view.Completed += OnCompleted;
        flyout.Opened += OnFlyoutOpened;
        flyout.Closed += OnFlyoutClosed;
        flyout.ShowAt(anchor);
    }
}
