using System;
using xRate.Presentation.Clipboard;
using xRate.Presentation.Hotkeys;

namespace xRate.App.Hosting;

/// <summary>
/// Second global shortcut (phase 7b §2.3): <see cref="HotkeySlot.Clipboard"/> (id 2, Ctrl+Alt+C, off by default) on the
/// shared <see cref="NativeShellServices.Hotkey"/>, linked to the compact window shortcut (<see cref="HotkeyController.Link"/>:
/// each refuses the combination held by the other), and its <see cref="ClipboardConversionController"/>
/// (clipboard or selection converted, result shown in a notification). Never in demo. UI thread only.
/// </summary>
public sealed class ClipboardShortcutHost : IDisposable
{
    private readonly ClipboardConversionController _conversion;
    private bool _disposed;

    private ClipboardShortcutHost(HotkeyController hotkeys, ClipboardConversionController conversion)
    {
        Hotkeys = hotkeys;
        _conversion = conversion;
        Hotkeys.Pressed += _conversion.OnHotkeyPressed;
    }

    /// <summary>Clipboard shortcut controller (Settings section "Convert clipboard shortcut").</summary>
    public HotkeyController Hotkeys { get; }

    /// <summary>
    /// Creates the controller of id 2, links it to <paramref name="compactHotkeys"/> (before any registration) and starts it.
    /// </summary>
    public static ClipboardShortcutHost Create(
        AppHost host,
        NativeShellServices native,
        HotkeyController compactHotkeys,
        ClipboardConversionController conversion)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(native);
        ArgumentNullException.ThrowIfNull(compactHotkeys);
        ArgumentNullException.ThrowIfNull(conversion);

        var hotkeys = ShellViewModelsFactory.CreateHotkeys(host, native.Hotkey, HotkeySlot.Clipboard);
        try
        {
            HotkeyController.Link(compactHotkeys, hotkeys);
            var shortcut = new ClipboardShortcutHost(hotkeys, conversion);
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
        Hotkeys.Pressed -= _conversion.OnHotkeyPressed;
        Hotkeys.Dispose();
    }
}
