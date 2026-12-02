using System;
using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace xRate.App.Controls;

/// <summary>
/// Horizontal row that moves a child to the next line instead of clipping it when the width runs out
/// (chart header: « 0.006678 » then the change badge, which must never be cut). Children are centered
/// vertically on their line. Built in code, no reflection.
/// </summary>
public sealed partial class WrapRowPanel : Panel
{
    /// <summary>Identifies the <see cref="Spacing"/> dependency property.</summary>
    public static readonly DependencyProperty SpacingProperty = DependencyProperty.Register(
        nameof(Spacing), typeof(double), typeof(WrapRowPanel),
        new PropertyMetadata(0.0, (d, _) => ((WrapRowPanel)d).InvalidateMeasure()));

    /// <summary>Identifies the <see cref="LineSpacing"/> dependency property.</summary>
    public static readonly DependencyProperty LineSpacingProperty = DependencyProperty.Register(
        nameof(LineSpacing), typeof(double), typeof(WrapRowPanel),
        new PropertyMetadata(2.0, (d, _) => ((WrapRowPanel)d).InvalidateMeasure()));

    /// <summary>Horizontal gap between two children of the same line.</summary>
    public double Spacing { get => (double)GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

    /// <summary>Vertical gap between two lines.</summary>
    public double LineSpacing { get => (double)GetValue(LineSpacingProperty); set => SetValue(LineSpacingProperty, value); }

    protected override Size MeasureOverride(Size availableSize)
    {
        var childAvailable = new Size(availableSize.Width, double.PositiveInfinity);
        foreach (UIElement child in Children) child.Measure(childAvailable);
        return Arrange(availableSize.Width, arrange: false);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Arrange(finalSize.Width, arrange: true);
        return finalSize;
    }

    /// <summary>Lays the children out line by line; returns the size used.</summary>
    private Size Arrange(double width, bool arrange)
    {
        double spacing = Spacing, lineSpacing = LineSpacing;
        double usedWidth = 0, top = 0;
        int lineStart = 0;
        double lineWidth = 0, lineHeight = 0;
        bool lineHasItems = false; // a visible child (even 0 wide) already sits on the line: spacing before the next one
        int count = Children.Count;

        for (int i = 0; i <= count; i++)
        {
            UIElement? child = i < count ? Children[i] : null;
            bool visible = child is not null && child.Visibility == Visibility.Visible;
            Size size = visible ? child!.DesiredSize : default;
            double needed = lineHasItems ? lineWidth + spacing + size.Width : size.Width;
            bool lineFull = child is null || (visible && lineHasItems && needed > width);

            if (lineFull)
            {
                if (arrange) ArrangeLine(lineStart, i, top, lineHeight, spacing);
                usedWidth = Math.Max(usedWidth, lineWidth);
                if (child is null) break;
                top += lineHeight + lineSpacing;
                lineStart = i;
                lineWidth = size.Width;
                lineHeight = size.Height;
                lineHasItems = true;
                continue;
            }

            if (!visible) continue;
            lineWidth = needed;
            lineHasItems = true;
            lineHeight = Math.Max(lineHeight, size.Height);
        }

        return new Size(usedWidth, top + lineHeight);
    }

    private void ArrangeLine(int start, int end, double top, double height, double spacing)
    {
        double left = 0;
        bool lineHasItems = false; // same rule as the measure pass: spacing only after a visible child
        for (int i = start; i < end; i++)
        {
            UIElement child = Children[i];
            if (child.Visibility != Visibility.Visible)
            {
                child.Arrange(default);
                continue;
            }

            if (lineHasItems) left += spacing;
            lineHasItems = true;
            Size size = child.DesiredSize;
            child.Arrange(new Rect(left, top + ((height - size.Height) / 2), size.Width, size.Height));
            left += size.Width;
        }
    }
}
