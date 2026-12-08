using System;
using xRate.Presentation.Hotkeys;

namespace xRate.App.Hosting;

/// <summary>
/// Third global shortcut: <see cref="HotkeySlot.QuickConvert"/> (id 3, Ctrl+Alt+K, off by default) on the
/// shared <see cref="NativeShellServices.Hotkey"/>, linked to the other app shortcuts (<see cref="HotkeyController.Link(HotkeyController[])"/>:
/// each refuses the combination held by any other), invoking the "Quick convert" popup action. Never in demo. UI thread only.
/// </summary>
public sealed class QuickConvertShortcutHost : IDisposable
{
    private readonly Action _openQuickConvert;
    private bool _disposed;

    private QuickConvertShortcutHost(HotkeyController hotkeys, Action openQuickConvert)
    {
        Hotkeys = hotkeys;
        _openQuickConvert = openQuickConvert;
        Hotkeys.Pressed += OnPressed;
    }

    /// <summary>Quick convert shortcut controller (Settings section "Quick convert shortcut").</summary>
    public HotkeyController Hotkeys { get; }

    /// <summary>
    /// Creates the controller of id 3, links it to <paramref name="siblings"/> (before any registration) and starts it.
    /// </summary>
    public static QuickConvertShortcutHost Create(
        AppHost host,
        NativeShellServices native,
        Action openQuickConvert,
        params HotkeyController[] siblings)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(native);
        ArgumentNullException.ThrowIfNull(openQuickConvert);
        ArgumentNullException.ThrowIfNull(siblings);

        var hotkeys = ShellViewModelsFactory.CreateHotkeys(host, native.Hotkey, HotkeySlot.QuickConvert);
        try
        {
            if (siblings.Length > 0) HotkeyController.Link([.. siblings, hotkeys]);
            var shortcut = new QuickConvertShortcutHost(hotkeys, openQuickConvert);
            hotkeys.Start();
            return shortcut;
        }
        catch
        {
            hotkeys.Dispose();
            throw;
        }
    }

    /// <summary>Stops listening and unregisters the shortcut.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Hotkeys.Pressed -= OnPressed;
        Hotkeys.Dispose();
    }

    private void OnPressed(object? sender, EventArgs e)
    {
        if (!_disposed) _openQuickConvert();
    }
}
