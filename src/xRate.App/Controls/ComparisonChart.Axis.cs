using System;
using System.Collections.Generic;
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.Formatting;

namespace xRate.App.Controls;

/// <summary>
/// Axes of <see cref="ComparisonChart"/>: date labels placed in code at their X (as HistoryChart), % labels right-aligned
/// in the fixed left gutter, 6 px before the plot, centered on their Y (mockup: "+5 %", "0 %", "−5 %").
/// </summary>
public sealed partial class ComparisonChart
{
    private const double ValueLabelGap = 6;

    /// <summary>Width of the % gutter (first column of ComparisonChart.xaml, mockup padLeft 38).</summary>
    private const double ValueGutterWidth = 38;

    private readonly List<TextBlock> _axisBlocks = [];
    private readonly List<TextBlock> _valueBlocks = [];
    private IReadOnlyList<ChartAxisLabel>? _axisLabels;
    private IReadOnlyList<ChartValueLabel>? _valueLabels;

    /// <summary>Date axis labels with their X (ComparisonViewModel.AxisLabels).</summary>
    /// <remarks>CLR property (not a dependency property), see the class remarks.</remarks>
    public IReadOnlyList<ChartAxisLabel>? AxisLabels
    {
        get => _axisLabels;
        set
        {
            if (ReferenceEquals(_axisLabels, value)) return;
            _axisLabels = value;
            BuildAxis();
        }
    }

    /// <summary>% axis labels with their Y (ComparisonViewModel.ValueLabels).</summary>
    /// <remarks>CLR property (not a dependency property), see the class remarks.</remarks>
    public IReadOnlyList<ChartValueLabel>? ValueLabels
    {
        get => _valueLabels;
        set
        {
            if (ReferenceEquals(_valueLabels, value)) return;
            _valueLabels = value;
            BuildValueAxis();
        }
    }

    // ---------- Dates ----------

    private void BuildAxis()
    {
        var labels = AxisLabels ?? [];
        var style = (Style)Resources["AxisLabelStyle"];
        while (_axisBlocks.Count < labels.Count)
        {
            var block = new TextBlock { Style = style, HorizontalAlignment = HorizontalAlignment.Left };
            block.SizeChanged += (_, _) => PlaceAxisLabels();
            _axisBlocks.Add(block);
            Axis.Children.Add(block);
        }
        for (int i = 0; i < _axisBlocks.Count; i++)
        {
            bool used = i < labels.Count;
            _axisBlocks[i].Text = used ? labels[i].Text : string.Empty;
            _axisBlocks[i].Visibility = used ? Visibility.Visible : Visibility.Collapsed;
        }
        PlaceAxisLabels();
    }

    private void Axis_SizeChanged(object sender, SizeChangedEventArgs e) => PlaceAxisLabels();

    /// <summary>Each label centered on its X, kept inside the axis (first and last stick to the edges).</summary>
    private void PlaceAxisLabels()
    {
        var labels = AxisLabels ?? [];
        double width = Axis.ActualWidth;
        for (int i = 0; i < labels.Count && i < _axisBlocks.Count; i++)
        {
            var block = _axisBlocks[i];
            double bw = block.ActualWidth;
            double x = Math.Clamp(labels[i].X - bw / 2, 0, Math.Max(0, width - bw));
            block.Translation = new Vector3((float)Math.Round(x), 0, 0);
        }
    }

    // ---------- Percents ----------

    private void BuildValueAxis()
    {
        var labels = ValueLabels ?? [];
        var style = (Style)Resources["AxisLabelStyle"];
        while (_valueBlocks.Count < labels.Count)
        {
            var block = new TextBlock { Style = style };
            block.SizeChanged += (_, _) => PlaceValueLabels();
            _valueBlocks.Add(block);
            ValueAxis.Children.Add(block);
        }
        for (int i = 0; i < _valueBlocks.Count; i++)
        {
            bool used = i < labels.Count;
            _valueBlocks[i].Text = used ? labels[i].Text : string.Empty;
            _valueBlocks[i].Visibility = used ? Visibility.Visible : Visibility.Collapsed;
        }
        PlaceValueLabels();
    }

    /// <summary>Right edge 6 px before the plot, vertically centered on the tick (labels may overflow to the left).</summary>
    private void PlaceValueLabels()
    {
        var labels = ValueLabels ?? [];
        double right = ValueGutterWidth - ValueLabelGap;
        for (int i = 0; i < labels.Count && i < _valueBlocks.Count; i++)
        {
            var block = _valueBlocks[i];
            double x = right - block.ActualWidth;
            double y = labels[i].Y - block.ActualHeight / 2;
            block.Translation = new Vector3((float)Math.Round(x), (float)Math.Round(y), 0);
        }
    }
}
