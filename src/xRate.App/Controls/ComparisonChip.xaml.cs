using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using xRate.Presentation.ViewModels;

namespace xRate.App.Controls;

/// <summary>
/// Chip of one Compare series (phase 11 §3.4): color swatch, code, value (change over the window, or value read),
/// « from … » / « unavailable », remove button for series 2 to 4 (<see cref="ComparisonSeriesViewModel.RemoveCommand"/>).
/// Focusable; AutomationId ComparisonChip_{slot}, remove button ComparisonChipRemove_{slot}. The swatch color comes from
/// <see cref="SeriesBrush"/> (ThemeResource set by the host, same brush as the stroke); in contrast themes the swatch is
/// a stroke sample with the series dash pattern (<see cref="ComparisonStrokeStyle"/>).
/// </summary>
public sealed partial class ComparisonChip : UserControl
{
    /// <summary>Identifies the <see cref="SeriesBrush"/> dependency property.</summary>
    public static readonly DependencyProperty SeriesBrushProperty = DependencyProperty.Register(
        nameof(SeriesBrush), typeof(Brush), typeof(ComparisonChip), new PropertyMetadata(null));

    private ComparisonSeriesViewModel? _series;
    private bool _contrastWatched;

    public ComparisonChip()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>Series of the slot (ComparisonViewModel.Series1 to Series4).</summary>
    /// <remarks>CLR property assigned by compiled x:Bind (no boxing into WinRT), as the chart inputs.</remarks>
    public ComparisonSeriesViewModel? Series
    {
        get => _series;
        set
        {
            if (ReferenceEquals(_series, value)) return;
            _series = value;
            ApplyIdentity();
            Bindings?.Update();
        }
    }

    /// <summary>Color of the series (swatch); set with a ThemeResource so it follows the theme.</summary>
    public Brush? SeriesBrush
    {
        get => (Brush?)GetValue(SeriesBrushProperty);
        set => SetValue(SeriesBrushProperty, value);
    }

    // ---------- x:Bind functions ----------

    internal static Visibility VisibleIfText(string? text) =>
        string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;

    // ---------- Lifetime ----------

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_contrastWatched)
        {
            _contrastWatched = true;
            HighContrastWatcher.Changed += OnHighContrastChanged;
        }
        ApplySwatch();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!_contrastWatched) return;
        _contrastWatched = false;
        HighContrastWatcher.Changed -= OnHighContrastChanged;
    }

    // Raised off the UI thread; the callback may run after the window closed.
    private void OnHighContrastChanged(object? sender, EventArgs e) =>
        DispatcherQueue?.TryEnqueue(() =>
        {
            if (!IsLoaded) return;
            try
            {
                ApplySwatch();
            }
            catch (System.Runtime.InteropServices.COMException ex)
            {
                System.Diagnostics.Debug.WriteLine($"ComparisonChip: swatch not updated: {ex.Message}");
            }
        });

    private void ApplyIdentity()
    {
        int slot = _series?.Slot ?? 0;
        AutomationProperties.SetAutomationId(this, slot > 0 ? $"ComparisonChip_{slot}" : "ComparisonChip");
        AutomationProperties.SetAutomationId(RemoveButton, slot > 0 ? $"ComparisonChipRemove_{slot}" : "ComparisonChipRemove");
        ApplySwatch();
    }

    /// <summary>Disc of the series color; in contrast themes a 20 px stroke sample with the series pattern.</summary>
    private void ApplySwatch()
    {
        bool contrast = HighContrastWatcher.IsOn;
        SwatchDot.Visibility = contrast ? Visibility.Collapsed : Visibility.Visible;
        SwatchLine.Visibility = contrast ? Visibility.Visible : Visibility.Collapsed;
        ComparisonStrokeStyle.Apply(SwatchLine, _series?.Index ?? 0, contrast);
    }
}
