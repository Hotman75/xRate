using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// Shows an <see cref="AlertEditorView"/> in a Flyout anchored to an element (menu "Create alert…" of a favorite
/// on the main screen). The flyout closes when the editor raises <see cref="AlertEditorViewModel.Closed"/> (saved,
/// deleted, canceled); light dismiss (click outside) cancels the editor.
/// </summary>
public static class AlertEditorPresenter
{
    private const double EditorWidth = 296;

    /// <summary>
    /// Opens <paramref name="editor"/> in a flyout anchored to <paramref name="anchor"/> (bottom placement,
    /// content 296 px wide). Pass the editor returned by <c>AlertsViewModel.BeginCreate(quote)</c> or raised by
    /// <c>AlertsViewModel.EditorRequested</c>; does nothing when it is null. The flyout is one-shot: ViewModel and
    /// handlers are released when it closes.
    /// </summary>
    public static void Show(FrameworkElement anchor, AlertEditorViewModel? editor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        if (editor is null) return;

        var view = new AlertEditorView { Width = EditorWidth, ViewModel = editor };
        var presenterStyle = new Style(typeof(FlyoutPresenter));
        presenterStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(16)));
        presenterStyle.Setters.Add(new Setter(FrameworkElement.MaxWidthProperty, EditorWidth + 34));

        var flyout = new Flyout
        {
            Content = view,
            Placement = FlyoutPlacementMode.Bottom,
            FlyoutPresenterStyle = presenterStyle,
        };

        bool done = false;

        void OnEditorClosed(object? s, EventArgs e)
        {
            if (done) return;
            done = true;
            flyout.Hide();
        }

        void OnFlyoutOpened(object? s, object e) => view.FocusThreshold();

        void OnFlyoutClosed(object? s, object e)
        {
            editor.Closed -= OnEditorClosed;
            flyout.Opened -= OnFlyoutOpened;
            flyout.Closed -= OnFlyoutClosed;
            view.ViewModel = null;
            // Light dismiss: cancel (no-op when the editor is already closed).
            if (!done && editor.CancelCommand.CanExecute(null)) editor.CancelCommand.Execute(null);
            done = true;
        }

        editor.Closed += OnEditorClosed;
        flyout.Opened += OnFlyoutOpened;
        flyout.Closed += OnFlyoutClosed;
        flyout.ShowAt(anchor);
    }
}
