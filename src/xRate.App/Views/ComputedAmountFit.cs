using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace xRate.App.Views;

/// <summary>Room check of the "= 190.00" text of the main and compact views: shown whole or not at all.</summary>
internal static class ComputedAmountFit
{
    /// <summary>Without a result the text leaves the accessibility tree.</summary>
    public static void Collapse(TextBlock text) =>
        text.Visibility = text.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>True when the text (margins included) fits in <paramref name="room"/> without being trimmed.</summary>
    public static bool Fits(TextBlock text, double room)
    {
        text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        bool fits = text.DesiredSize.Width <= room;
        // The measure above ignored the column: the next layout pass must redo it.
        text.InvalidateMeasure();
        return fits;
    }
}
