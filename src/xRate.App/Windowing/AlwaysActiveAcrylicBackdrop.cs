using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace xRate.App.Windowing;

/// <summary>
/// Desktop acrylic that STAYS acrylic when the window loses the focus (taken from
/// prototypes/VisualProto/Interop/AlwaysActiveAcrylicBackdrop.cs). DesktopAcrylicBackdrop follows the activation and
/// turns into a solid color as soon as the user clicks elsewhere, which does not suit an "always on top" window.
/// Check <see cref="IsSupported"/> before use: when acrylic is not available, the host keeps a solid background.
/// </summary>
public sealed partial class AlwaysActiveAcrylicBackdrop : SystemBackdrop
{
    private DesktopAcrylicController? _controller;
    private SystemBackdropConfiguration? _config;
    private XamlRoot? _xamlRoot;
    private FrameworkElement? _root;

    /// <summary>True when the system can draw desktop acrylic (false e.g. on some remote sessions or old builds).</summary>
    public static bool IsSupported => DesktopAcrylicController.IsSupported();

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop connectedTarget, XamlRoot xamlRoot)
    {
        base.OnTargetConnected(connectedTarget, xamlRoot);
        if (!IsSupported) return; // Fallback: nothing drawn, the content background shows.

        _config = new SystemBackdropConfiguration { IsInputActive = true };
        _controller = new DesktopAcrylicController { Kind = DesktopAcrylicKind.Default };
        _controller.SetSystemBackdropConfiguration(_config);
        _controller.AddSystemBackdropTarget(connectedTarget);

        // Pitfall: connected BEFORE Window.Content exists (xamlRoot.Content is null here) → hook it when it appears.
        _xamlRoot = xamlRoot;
        _xamlRoot.Changed += OnXamlRootChanged;
        SyncTheme();
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop disconnectedTarget)
    {
        base.OnTargetDisconnected(disconnectedTarget);
        if (_xamlRoot is not null) _xamlRoot.Changed -= OnXamlRootChanged;
        if (_root is not null) _root.ActualThemeChanged -= OnThemeChanged;
        _controller?.RemoveSystemBackdropTarget(disconnectedTarget);
        _controller?.Dispose();
        _controller = null;
        _config = null;
        _xamlRoot = null;
        _root = null;
    }

    // Deliberately ignored: the default configuration would set IsInputActive back to false.
    protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target, XamlRoot xamlRoot) { }

    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => SyncTheme();

    private void OnThemeChanged(FrameworkElement sender, object args) => SyncTheme();

    private void SyncTheme()
    {
        if (_root is null && _xamlRoot?.Content is FrameworkElement root)
        {
            _root = root;
            _root.ActualThemeChanged += OnThemeChanged;
        }
        if (_config is not null && _root is not null) _config.Theme = ToBackdropTheme(_root.ActualTheme);
    }

    private static SystemBackdropTheme ToBackdropTheme(ElementTheme theme) => theme switch
    {
        ElementTheme.Light => SystemBackdropTheme.Light,
        ElementTheme.Dark => SystemBackdropTheme.Dark,
        _ => SystemBackdropTheme.Default,
    };
}
