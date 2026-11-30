using System;
using System.Collections.Generic;
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Presentation.Formatting;

namespace xRate.App.Controls;

/// <summary>Date axis of <see cref="HistoryChart"/>: labels placed in code at their X, kept inside the axis.</summary>
public sealed partial class HistoryChart
{
    private readonly List<TextBlock> _axisBlocks = [];
    private IReadOnlyList<ChartAxisLabel>? _axisLabels;

    /// <summary>Date axis labels with their X (ChartViewModel.AxisLabels).</summary>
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
}
