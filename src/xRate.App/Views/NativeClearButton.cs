using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace xRate.App.Views;

/// <summary>
/// Attachable helper: removes the built-in clear button of a TextBox (template part "DeleteButton"), for the fields
/// that carry their own one. The built-in one only shows while the field is focused and wide enough, and it would
/// double ours. Its visibility belongs to the visual states of the template, so its size is what gets zeroed:
/// through MaxWidth, because the TextBox sets Width again each time it shows the button.
/// </summary>
public static class NativeClearButton
{
    private const string PartName = "DeleteButton";

    /// <summary>Hides the button of <paramref name="box"/> once its template is there (call once, after InitializeComponent).</summary>
    public static void Hide(TextBox box)
    {
        ArgumentNullException.ThrowIfNull(box);
        box.Loaded += (_, _) =>
        {
            if (FindPart(box) is not { } button) return;
            button.MinWidth = 0;
            button.MaxWidth = 0;
        };
    }

    private static Button? FindPart(DependencyObject parent)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Button { Name: PartName } button) return button;
            if (FindPart(child) is { } nested) return nested;
        }
        return null;
    }
}
