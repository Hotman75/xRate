using System;
using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.Windowing;

namespace xRate.App.Controls;

/// <summary>
/// Middle of a favorite row, three children in this order: name block (a panel whose first child is the code line),
/// mini curve, amount. Widths shared by <see cref="FavoriteRowLayout"/> in a single layout pass: nothing is written
/// back from a SizeChanged, so no layout cycle.
/// </summary>
public sealed partial class FavoriteRowPanel : Panel
{
    private FavoriteRowWidths _widths;

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children is not [FrameworkElement name, UIElement sparkline, UIElement amount]) return default;

        // Natural widths first.
        foreach (UIElement child in Children) child.Measure(availableSize);
        double nameWidth = name.DesiredSize.Width;
        double amountWidth = amount.DesiredSize.Width;
        double codeWidth = name is Panel { Children: [UIElement code, ..] }
            ? code.DesiredSize.Width + name.Margin.Left + name.Margin.Right
            : nameWidth;
        double sparklineWidth = sparkline.DesiredSize.Width;

        double width = double.IsInfinity(availableSize.Width)
            ? nameWidth + sparklineWidth + Math.Max(FavoriteRowLayout.MinAmountWidth, amountWidth)
            : availableSize.Width;
        _widths = FavoriteRowLayout.Share(width, nameWidth, codeWidth, sparklineWidth, amountWidth);

        // Measured again only when cut: a text measured at exactly its own width could be trimmed by rounding.
        if (_widths.Name < nameWidth) name.Measure(new Size(_widths.Name, availableSize.Height));
        if (_widths.Amount < amountWidth) amount.Measure(new Size(_widths.Amount, availableSize.Height));

        double height = Math.Max(name.DesiredSize.Height, Math.Max(sparkline.DesiredSize.Height, amount.DesiredSize.Height));
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Children is not [UIElement name, UIElement sparkline, UIElement amount]) return finalSize;

        double amountLeft = Math.Max(0, finalSize.Width - _widths.Amount);
        double sparklineLeft = Math.Max(0, amountLeft - _widths.Sparkline);
        name.Arrange(new Rect(0, 0, sparklineLeft, finalSize.Height));
        // No room for the curve: empty slot, the curve is clipped away.
        sparkline.Arrange(_widths.Sparkline > 0
            ? new Rect(sparklineLeft, 0, _widths.Sparkline, finalSize.Height)
            : new Rect(sparklineLeft, 0, 0, 0));
        amount.Arrange(new Rect(amountLeft, 0, _widths.Amount, finalSize.Height));
        return finalSize;
    }
}
