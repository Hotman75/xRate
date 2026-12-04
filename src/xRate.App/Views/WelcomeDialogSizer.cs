using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using xRate.App.Windowing;
using xRate.Presentation.Windowing;

namespace xRate.App.Views;

/// <summary>
/// Keeps the welcome dialog whole inside the main window while it is open, so its buttons are always visible:
/// <list type="bullet">
/// <item>the window is grown to the dialog's natural height plus a margin above and below
/// (<see cref="IModalHeightHost.HoldMinimumClientHeight"/>, work area permitting), again whenever the natural height
/// changes (favorites added or removed), and released on <see cref="Dispose"/> (the content fit resumes);</item>
/// <item>fallback when the window still is too short (small work area, fixed demo size): the view height is capped to
/// the XamlRoot height minus the dialog chrome, so its body scrolls while the header and the buttons stay visible
/// (never under the measured header + footer, <see cref="WelcomeView.MinimumContentHeight"/>).</item>
/// </list>
/// No loop: resizing the window changes neither the natural height nor the chrome, only the cap. UI thread only.
/// </summary>
internal sealed class WelcomeDialogSizer : IDisposable
{
    /// <summary>Space kept above and below the dialog when the window grows (clears the title bar).</summary>
    private const double GrowMargin = MainLayout.TitleBarHeight;

    /// <summary>Space kept above and below the dialog when its content has to be capped.</summary>
    private const double CapMargin = 12;

    /// <summary>Dialog chrome before the template is laid out: ContentDialogPadding (24) twice + 1 px borders.</summary>
    private const double DefaultChrome = 50;

    /// <summary>Name of the dialog box in the ContentDialog template.</summary>
    private const string DialogBoxName = "BackgroundElement";

    private readonly XamlRoot _xamlRoot;
    private readonly WelcomeView _view;
    private readonly IModalHeightHost? _host;
    private double _heldHeight;
    private bool _disposed;

    /// <param name="xamlRoot">XamlRoot showing the dialog (the main window content).</param>
    /// <param name="view">Content of the dialog.</param>
    /// <param name="host">Window to grow; null: only the fallback cap applies.</param>
    public WelcomeDialogSizer(XamlRoot xamlRoot, WelcomeView view, IModalHeightHost? host)
    {
        _xamlRoot = xamlRoot ?? throw new ArgumentNullException(nameof(xamlRoot));
        _view = view ?? throw new ArgumentNullException(nameof(view));
        _host = host;

        _view.NaturalHeightChanged += OnNaturalHeightChanged;
        _xamlRoot.Changed += OnXamlRootChanged;
        UpdateCap();
    }

    /// <summary>Measures again (dialog opened: its template is laid out).</summary>
    public void Refresh()
    {
        if (_disposed) return;
        UpdateCap();
        HoldWindowHeight();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _view.NaturalHeightChanged -= OnNaturalHeightChanged;
        _xamlRoot.Changed -= OnXamlRootChanged;
        if (_heldHeight > 0) _host?.ReleaseMinimumClientHeight();
    }

    private void OnNaturalHeightChanged(object? sender, EventArgs e) => Refresh();

    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        if (!_disposed) UpdateCap();
    }

    private void HoldWindowHeight()
    {
        if (_host is null) return;
        double natural = _view.NaturalHeight;
        if (natural <= 0) return;

        double required = DialogFitCalculator.RequiredClientHeight(natural + Chrome(), GrowMargin);
        if (required <= 0 || Math.Abs(required - _heldHeight) < 0.5) return;
        _heldHeight = required;
        _host.HoldMinimumClientHeight(required);
    }

    // Floor: the measured header + footer (buttons never clipped, even with a very small window).
    private void UpdateCap() =>
        _view.SetMaxContentHeight(
            DialogFitCalculator.ContentMaxHeight(
                _xamlRoot.Size.Height, Chrome(), CapMargin, WelcomeView.DesignMaxHeight, _view.MinimumContentHeight));

    /// <summary>Dialog box height minus its content (padding, borders), measured once laid out.</summary>
    private double Chrome()
    {
        if (_view.ActualHeight > 0 && FindDialogBox() is { ActualHeight: > 0 } box)
        {
            double chrome = box.ActualHeight - _view.ActualHeight;
            if (chrome >= 0) return chrome;
        }
        return DefaultChrome;
    }

    private FrameworkElement? FindDialogBox()
    {
        DependencyObject? node = _view;
        while ((node = VisualTreeHelper.GetParent(node)) is not null)
        {
            if (node is FrameworkElement { Name: DialogBoxName } element) return element;
        }
        return null;
    }
}
