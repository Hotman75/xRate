using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using xRate.Presentation.Conversions;

namespace xRate.App.Views;

/// <summary>
/// Shows a <see cref="QuickTableView"/> in a Flyout anchored to an element (menu "Quick table…" of a favorite).
/// Read-only: light dismiss (Esc, click outside). One-shot: a new flyout each time.
/// </summary>
public static class QuickTablePresenter
{
    /// <summary>Opens <paramref name="table"/> in a flyout anchored to <paramref name="anchor"/> (bottom placement).</summary>
    public static void Show(FrameworkElement anchor, QuickTable table)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        ArgumentNullException.ThrowIfNull(table);

        var presenterStyle = new Style(typeof(FlyoutPresenter));
        presenterStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(16)));

        var flyout = new Flyout
        {
            Content = new QuickTableView(table),
            Placement = FlyoutPlacementMode.Bottom,
            FlyoutPresenterStyle = presenterStyle,
        };
        flyout.ShowAt(anchor);
    }
}
