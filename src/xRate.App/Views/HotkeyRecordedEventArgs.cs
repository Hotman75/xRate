using System;
using xRate.Core.Settings;

namespace xRate.App.Views;

/// <summary>
/// Shortcut captured by <see cref="HotkeyRecorder"/>. The handler sets <see cref="Accepted"/> (e.g. from
/// SettingsViewModel.TrySetHotkey): accepted ends the recording, refused keeps it on so another shortcut can be tried.
/// </summary>
public sealed class HotkeyRecordedEventArgs : EventArgs
{
    public HotkeyRecordedEventArgs(HotkeyModifiers modifiers, int key)
    {
        Modifiers = modifiers;
        Key = key;
    }

    /// <summary>Modifiers held (Ctrl, Alt, Shift, Win).</summary>
    public HotkeyModifiers Modifiers { get; }

    /// <summary>Virtual-key code of the main key.</summary>
    public int Key { get; }

    /// <summary>True when the shortcut was taken; false keeps the recorder listening.</summary>
    public bool Accepted { get; set; }
}
