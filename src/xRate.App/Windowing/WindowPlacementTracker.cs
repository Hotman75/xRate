using System;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using xRate.Core.Settings;
using xRate.Presentation.Windowing;

namespace xRate.App.Windowing;

/// <summary>
/// Tracks the position and size of a window and saves them through <c>save</c>:
/// batched save (~500 ms after the last move/resize) and on close.
/// Nothing is saved while the window is maximized or minimized (the maximized state is not remembered):
/// the last known "normal" placement is kept. UI thread only.
/// </summary>
public sealed class WindowPlacementTracker : IDisposable
{
    /// <summary>Default batching delay.</summary>
    public static readonly TimeSpan DefaultDebounce = TimeSpan.FromMilliseconds(500);

    private readonly Window _window;
    private readonly AppWindow _appWindow;
    private readonly Func<WindowPlacement, Task> _save;
    private readonly DispatcherQueueTimer _timer;

    private ScreenRect? _pending;   // last normal placement observed, not yet saved
    private ScreenRect? _lastSaved; // last placement passed to _save
    private bool _disposed;

    /// <param name="window">Tracked window (UI thread).</param>
    /// <param name="save">Writes the placement (e.g. PreferencesUpdater). Errors are swallowed.</param>
    /// <param name="debounce">Batching delay; <see cref="DefaultDebounce"/> if null.</param>
    public WindowPlacementTracker(Window window, Func<WindowPlacement, Task> save, TimeSpan? debounce = null)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _save = save ?? throw new ArgumentNullException(nameof(save));
        _appWindow = window.AppWindow;

        _timer = window.DispatcherQueue.CreateTimer();
        _timer.Interval = debounce ?? DefaultDebounce;
        _timer.IsRepeating = false;
        _timer.Tick += OnTimerTick;

        _appWindow.Changed += OnAppWindowChanged;
        _window.Closed += OnWindowClosed;
    }

    /// <summary>Last save started (to await before quitting if needed); completed task otherwise.</summary>
    public Task PendingSave { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Reports the placement already known to the storage (e.g. the one restored at startup)
    /// to avoid a useless write if it did not change.
    /// </summary>
    public void SetKnownPlacement(WindowPlacement? placement) =>
        _lastSaved = placement is null ? null : ScreenRect.FromPlacement(placement);

    /// <summary>Immediately saves the pending placement, if any.</summary>
    public Task FlushAsync()
    {
        _timer.Stop();
        if (_pending is not { } rect || rect == _lastSaved) return PendingSave;

        _pending = null;
        _lastSaved = rect;
        PendingSave = SaveSafeAsync(rect.ToPlacement());
        return PendingSave;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
        _appWindow.Changed -= OnAppWindowChanged;
        _window.Closed -= OnWindowClosed;
    }

    private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (!args.DidPositionChange && !args.DidSizeChange && !args.DidPresenterChange) return;
        if (!IsRestored(sender)) return; // maximized or minimized: keep the last normal placement

        var pos = sender.Position;
        var size = sender.Size;
        var rect = new ScreenRect(pos.X, pos.Y, size.Width, size.Height);
        if (rect.IsEmpty) return;

        _pending = rect;
        _timer.Stop();
        _timer.Start();
    }

    private void OnTimerTick(DispatcherQueueTimer sender, object args) => _ = FlushAsync();

    private void OnWindowClosed(object sender, WindowEventArgs args)
    {
        _ = FlushAsync();
        Dispose();
    }

    // Full screen / compact overlay: no "normal" placement to remember.
    private static bool IsRestored(AppWindow appWindow) =>
        appWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Restored };

    private async Task SaveSafeAsync(WindowPlacement placement)
    {
        try
        {
            await _save(placement).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Placement not saved: harmless, the window will return to its default size.
        }
    }
}
