using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace xRate.App.Views;

/// <summary>
/// Result of a typed calculation ("= 190.00"), right after the amount: 18 px, 14 px when the room is short, hidden when
/// it still does not fit before the ✕. The amount itself never gives way.
/// </summary>
public sealed partial class SourceCard
{
    private static readonly (double FontSize, double Margin)[] ComputedSizes = [(18, 12), (14, 8)];

    /// <summary>Constructor: follows the room left by the amount and the text of the result.</summary>
    private void InitializeComputed()
    {
        AmountArea.SizeChanged += (_, _) => UpdateComputedFit();
        ComputedText.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => UpdateComputedFit());
        UpdateComputedFit();
    }

    /// <summary>Opacity when it does not fit, not Visibility: the layout must not depend on the result.</summary>
    private void UpdateComputedFit()
    {
        ComputedAmountFit.Collapse(ComputedText);
        if (ComputedText.Text.Length == 0) return;

        bool fits = false;
        foreach (var (fontSize, margin) in ComputedSizes)
        {
            ComputedText.FontSize = fontSize;
            ComputedText.Margin = new Thickness(margin, 0, 0, 0);
            fits = ComputedAmountFit.Fits(ComputedText, AmountArea.ActualWidth);
            if (fits) break;
        }
        ComputedText.Opacity = fits ? 1 : 0;
    }
}
