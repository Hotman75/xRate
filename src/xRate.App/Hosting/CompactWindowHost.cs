using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using xRate.App.Interop;
using xRate.App.Windowing;
using xRate.Core.Settings;
using xRate.Presentation.ViewModels;
using xRate.Presentation.Windowing;

namespace xRate.App.Hosting;

/// <summary>
/// Hosts the <see cref="CompactWindow"/>: creation, placement (saved <c>Compact.Placement</c>, otherwise top-right of
/// the primary screen), size chosen by the user (<c>Compact.Width</c>/<c>Height</c>, saved with the placement), placement saving, theme registration after the first Loaded (the window corrects its size
/// then), show/hide with focus on the amount, shortcut reminder. Never closes the window except <see cref="CloseForExit"/>.
/// UI thread only.
/// </summary>
public sealed class CompactWindowHost : IDisposable
{
    private readonly AppHost _host;
    private readonly CompactWindow _window;
    private readonly FrameworkElement? _root;
    private WindowPlacementTracker? _placementTracker;
    private bool _loaded;

    public CompactWindowHost(AppHost host, CompactViewModel viewModel)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        ArgumentNullException.ThrowIfNull(viewModel);

        _window = new CompactWindow();
        _window.Initialize(viewModel);
        ViewModel = viewModel;

        // Estimated size (before the first layout): placed now to avoid a flash at the system default position.
        Place();

        // Size chosen earlier by resizing the window (otherwise automatic: default width, height from the rows).
        // Applied once on the saved monitor (its work area caps the height), then placed again with that size.
        if (_host.Core.Preferences.Current.Compact is { Width: int savedWidth, Height: int savedHeight })
        {
            _window.ApplyUserSize(savedWidth, savedHeight);
            Place();
        }

        _root = _window.Content as FrameworkElement;
        if (_root is not null) _root.Loaded += OnFirstLoaded;
    }

    /// <summary>The compact window.</summary>
    public CompactWindow Window => _window;

    /// <summary>Its ViewModel.</summary>
    public CompactViewModel ViewModel { get; }

    /// <summary>Visible on screen.</summary>
    public bool IsVisible => !_window.IsClosed && _window.AppWindow.IsVisible;

    /// <summary>Shortcut reminder ("Ctrl + Alt + X"); empty hides it.</summary>
    public string HotkeyText
    {
        get => _window.HotkeyText;
        set => _window.HotkeyText = value ?? string.Empty;
    }

    /// <summary>Shows, brings to the foreground and focuses the amount (all selected).</summary>
    public void Show()
    {
        if (_window.IsClosed) return;
        _window.AppWindow.Show(true);
        _window.Activate();
        ForegroundWindow.Bring(WinRT.Interop.WindowNative.GetWindowHandle(_window));
        // After the activation is processed (and after the first layout on the very first show).
        _window.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => _window.FocusAmount());
    }

    /// <summary>Hides (the window stays alive).</summary>
    public void Hide()
    {
        if (_window.IsClosed) return;
        _window.AppWindow.Hide();
    }

    /// <summary>Saves the pending placement now (on hide, before the preferences flush).</summary>
    public Task FlushPlacementAsync() => _placementTracker?.FlushAsync() ?? Task.CompletedTask;

    /// <summary>Really closes the window (exit only); the placement tracker saves on Closed.</summary>
    public void CloseForExit()
    {
        if (_root is not null) _root.Loaded -= OnFirstLoaded;
        _window.CloseForExit();
    }

    /// <summary>Stops the placement tracker (after <see cref="CloseForExit"/>: Closed has saved the placement).</summary>
    public void Dispose()
    {
        _window.AutomaticSizeRestored -= OnAutomaticSizeRestored;
        _placementTracker?.Dispose();
    }

    private void OnFirstLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded || _window.IsClosed) return;
        _loaded = true;
        if (_root is not null) _root.Loaded -= OnFirstLoaded;

        // The chrome (subscribed first) has corrected the size: final placement with the real size.
        Place();
        _host.Appearance.Register(_window);

        var updater = _host.PreferencesUpdater;
        // The user size is saved with the placement (same debounce, flushed on hide and on exit).
        _placementTracker = new WindowPlacementTracker(
            _window,
            placement =>
            {
                var userSize = _window.UserSize;
                return updater.UpdateAsync(p =>
                {
                    var compact = p.Compact ??= new CompactPreferences();
                    compact.Placement = placement;
                    compact.Width = userSize?.Width;
                    compact.Height = userSize?.Height;
                });
            });
        _window.AutomaticSizeRestored += OnAutomaticSizeRestored;
        var pos = _window.AppWindow.Position;
        var size = _window.AppWindow.Size;
        _placementTracker.SetKnownPlacement(new ScreenRect(pos.X, pos.Y, size.Width, size.Height).ToPlacement());

        if (_window.AppWindow.IsVisible) _window.FocusAmount();
    }

    // Double-click on the top bar: saved size cleared now (the automatic size may equal the old one: no placement change).
    private void OnAutomaticSizeRestored(object? sender, EventArgs e) =>
        _ = _host.PreferencesUpdater.UpdateAsync(p =>
        {
            var compact = p.Compact ??= new CompactPreferences();
            compact.Width = null;
            compact.Height = null;
        });

    /// <summary>Moves the window (size unchanged) to its saved placement, or top-right of the primary work area.</summary>
    private void Place()
    {
        var size = _window.AppWindow.Size;
        if (size.Width <= 0 || size.Height <= 0) return;

        double scale = ScaleOf(_window);
        int width = Math.Max(1, (int)Math.Round(size.Width / scale));
        int height = Math.Max(1, (int)Math.Round(size.Height / scale));
        var spec = new WindowSizeSpec(width, height, width, height);

        var (workAreas, primary) = ReadWorkAreas();
        var saved = _host.Core.Preferences.Current.Compact?.Placement;
        var rect = PlacementCalculator.Compute(saved, workAreas, primary, scale, spec, PlacementAnchor.TopRight);
        _window.AppWindow.Move(new PointInt32(rect.X, rect.Y));
    }

    private static double ScaleOf(Window window)
    {
        uint dpi = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(window));
        return dpi == 0 ? 1.0 : dpi / 96.0;
    }

    private static (IReadOnlyList<ScreenRect> WorkAreas, ScreenRect Primary) ReadWorkAreas()
    {
        var list = new List<ScreenRect>();
        var all = DisplayArea.FindAll();
        // Index access: enumerating this collection was a problem with CsWinRT (see WindowSizer).
        for (int i = 0; i < all.Count; i++)
            list.Add(ToScreenRect(all[i].WorkArea));

        var primary = DisplayArea.Primary is { } p ? ToScreenRect(p.WorkArea) : (list.Count > 0 ? list[0] : default);
        return (list, primary);
    }

    private static ScreenRect ToScreenRect(RectInt32 r) => new(r.X, r.Y, r.Width, r.Height);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);
}
