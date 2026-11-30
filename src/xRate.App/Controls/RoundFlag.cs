using System;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using xRate.App.Flags;

namespace xRate.App.Controls;

/// <summary>
/// Round currency flag (taken from prototypes/VisualProto/Controls/RoundFlag.cs): an Ellipse filled by an
/// ImageBrush (anti-aliased edge) plus a thin ring (FlagRingBrush). The image is the flag-icons SVG rasterized
/// at the physical size (re-rasterized when the display scale changes), or the PNG, or a token drawn here
/// for metals, cryptos and XDR (see <see cref="FlagAssetResolver"/>). Built in code (light enough for lists).
/// Decorative by default (AccessibilityView Raw): the currency code is read next to it.
/// </summary>
public sealed partial class RoundFlag : Grid
{
    /// <summary>Identifies the <see cref="Code"/> dependency property.</summary>
    public static readonly DependencyProperty CodeProperty = DependencyProperty.Register(
        nameof(Code), typeof(string), typeof(RoundFlag), new PropertyMetadata(null, OnChanged));

    /// <summary>Identifies the <see cref="Diameter"/> dependency property.</summary>
    public static readonly DependencyProperty DiameterProperty = DependencyProperty.Register(
        nameof(Diameter), typeof(double), typeof(RoundFlag), new PropertyMetadata(32.0, OnChanged));

    private const string RingBrushKey = "FlagRingBrush";

    private readonly Ellipse _fill = new();
    private readonly TextBlock _label = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        TextAlignment = TextAlignment.Center,
        FontWeight = FontWeights.SemiBold,
        IsTextScaleFactorEnabled = false,
        Visibility = Visibility.Collapsed,
    };
    private readonly Ellipse _ring = new() { StrokeThickness = 1 };
    private XamlRoot? _observedRoot;
    private double _lastScale;
    private Uri? _shownUri;

    public RoundFlag()
    {
        IsHitTestVisible = false;
        AutomationProperties.SetAccessibilityView(this, AccessibilityView.Raw);
        if (Application.Current?.Resources.TryGetValue("AppTextFontFamily", out var font) == true && font is FontFamily family)
            _label.FontFamily = family;
        Children.Add(_fill);
        Children.Add(_label);
        Children.Add(_ring);
        Width = Height = Diameter;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        ActualThemeChanged += (_, _) => UpdateRing();
    }

    /// <summary>Currency code ("EUR", "XAU", "BTC"), case-insensitive; null or blank draws an empty neutral disc.</summary>
    public string? Code { get => (string?)GetValue(CodeProperty); set => SetValue(CodeProperty, value); }

    /// <summary>Diameter in effective pixels (28 for the source card, 32 for rows by default).</summary>
    public double Diameter { get => (double)GetValue(DiameterProperty); set => SetValue(DiameterProperty, value); }

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((RoundFlag)d).Refresh();

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Detach();
        _observedRoot = XamlRoot;
        if (_observedRoot is not null) _observedRoot.Changed += OnXamlRootChanged;
        FlagImageCache.SourceFailed += OnSourceFailed;
        UpdateRing();
        Refresh();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => Detach();

    private void Detach()
    {
        if (_observedRoot is not null) _observedRoot.Changed -= OnXamlRootChanged;
        _observedRoot = null;
        FlagImageCache.SourceFailed -= OnSourceFailed;
    }

    // Display or scale change: rasterize again at the new physical size.
    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        if (Math.Abs(sender.RasterizationScale - _lastScale) > 0.01) Refresh();
    }

    private void OnSourceFailed(object? sender, Uri uri)
    {
        if (_shownUri is not null && _shownUri.OriginalString == uri.OriginalString) Refresh();
    }

    private void UpdateRing() =>
        _ring.Stroke = ThemeResourceLookup.Find(RingBrushKey, ActualTheme) as Brush;

    private void Refresh()
    {
        double diameter = Diameter > 0 && double.IsFinite(Diameter) ? Diameter : 32;
        Width = Height = diameter;

        var asset = FlagAssetResolver.Resolve(Code);
        if (asset.Kind == FlagAssetKind.Token)
        {
            ShowToken(asset, diameter);
            return;
        }

        if (XamlRoot is null) return; // Loaded will call again with the display scale.
        _lastScale = XamlRoot.RasterizationScale;
        int px = (int)Math.Round(diameter * _lastScale);
        var source = FlagImageCache.Get(asset, px);
        if (source is null)
        {
            ShowToken(asset, diameter);
            return;
        }
        _label.Visibility = Visibility.Collapsed;
        _shownUri = asset.Uri;
        _fill.Fill = new ImageBrush { ImageSource = source, Stretch = Stretch.UniformToFill };
    }

    private void ShowToken(FlagAsset asset, double diameter)
    {
        _shownUri = null;
        _fill.Fill = FlagTokenPalette.CreateFill(asset.TokenKind);
        _label.Text = asset.TokenLabel;
        _label.Foreground = new SolidColorBrush(FlagTokenPalette.LabelColor(asset.TokenKind));
        _label.FontSize = Math.Max(1, diameter * asset.TokenLabel.Length switch
        {
            <= 1 => 0.5,
            2 => 0.4,
            _ => 0.3,
        });
        _label.Visibility = asset.TokenLabel.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
}
