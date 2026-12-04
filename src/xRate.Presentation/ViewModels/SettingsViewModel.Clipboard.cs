using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Hotkeys;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Clipboard part of the settings: "Convert clipboard shortcut" section (switch, recorder, Reset,
/// "Copy the result to the clipboard", "Convert the selected text") and "Keep conversion history".
/// Same behavior as the compact mode hotkey: try on the controller before writing, reread without
/// rewriting a change coming from elsewhere.
/// </summary>
public sealed partial class SettingsViewModel
{
    /// <summary>Default modifiers of the clipboard hotkey: Ctrl+Alt.</summary>
    public const HotkeyModifiers DefaultClipboardHotkeyModifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    /// <summary>Default key of the clipboard hotkey: C (VK_C).</summary>
    public const int DefaultClipboardHotkeyKey = ClipboardHotkeyPreferences.DefaultKey;

    private readonly HotkeyController? _clipboardHotkeys;

    /// <summary>"Keep conversion history" (on by default).</summary>
    [ObservableProperty]
    public partial bool KeepConversionHistory { get; set; }

    /// <summary>"Convert clipboard shortcut" on (off by default).</summary>
    [ObservableProperty]
    public partial bool ClipboardHotkeyEnabled { get; set; }

    /// <summary>Modifiers of the clipboard hotkey (change via <see cref="TrySetClipboardHotkey"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDefaultClipboardHotkey))]
    public partial HotkeyModifiers ClipboardHotkeyModifiers { get; private set; }

    /// <summary>Key of the clipboard hotkey (change via <see cref="TrySetClipboardHotkey"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDefaultClipboardHotkey))]
    public partial int ClipboardHotkeyKey { get; private set; }

    /// <summary>Hotkey equal to Ctrl+Alt+C ("Reset" button disabled).</summary>
    public bool IsDefaultClipboardHotkey =>
        ClipboardHotkeyModifiers == DefaultClipboardHotkeyModifiers && ClipboardHotkeyKey == DefaultClipboardHotkeyKey;

    /// <summary>Displayed hotkey: "Ctrl + Alt + C".</summary>
    [ObservableProperty]
    public partial string ClipboardHotkeyText { get; private set; } = string.Empty;

    /// <summary>Hotkey status ("Off", "Shortcut active"...); empty without a controller or before its start.</summary>
    [ObservableProperty]
    public partial string ClipboardHotkeyStatusText { get; private set; } = string.Empty;

    /// <summary>Last registration result; null: off or without a controller.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasClipboardHotkeyProblem))]
    public partial HotkeyRegistration? ClipboardHotkeyStatus { get; private set; }

    /// <summary>True when the last registration failed (conflict, including with the compact mode hotkey).</summary>
    public bool HasClipboardHotkeyProblem => ClipboardHotkeyStatus is HotkeyRegistration.Conflict or HotkeyRegistration.Failed;

    /// <summary>"Copy the result to the clipboard" (off by default).</summary>
    [ObservableProperty]
    public partial bool ClipboardCopyResult { get; set; }

    /// <summary>"Convert the selected text" (simulated Ctrl+C, off by default).</summary>
    [ObservableProperty]
    public partial bool ClipboardUseSelection { get; set; }

    /// <summary>
    /// Registers a new clipboard hotkey; false (nothing is changed) if it is invalid or, with a
    /// controller, if it is refused (another application, or the compact mode hotkey combination).
    /// </summary>
    public bool TrySetClipboardHotkey(HotkeyModifiers modifiers, int key)
    {
        if (!IsValidHotkey(modifiers, key)) return false;
        bool same = modifiers == ClipboardHotkeyModifiers && key == ClipboardHotkeyKey;
        if (same && (_clipboardHotkeys is null || _clipboardHotkeys.IsActive || !_clipboardHotkeys.IsEnabled)) return true;
        if (_clipboardHotkeys is not null && !_clipboardHotkeys.TrySetHotkey(modifiers, key))
        {
            UpdateClipboardHotkeyTexts();
            return false;
        }
        if (same) return true;

        _syncing = true;
        try
        {
            ClipboardHotkeyModifiers = modifiers;
            ClipboardHotkeyKey = key;
        }
        finally
        {
            _syncing = false;
        }
        Write(p =>
        {
            p.ClipboardHotkey ??= new ClipboardHotkeyPreferences();
            p.ClipboardHotkey.Modifiers = modifiers;
            p.ClipboardHotkey.Key = key;
        });
        return true;
    }

    /// <summary>Clipboard hotkey recorder listening (true) or not (see <see cref="SetHotkeyRecording"/>).</summary>
    public void SetClipboardHotkeyRecording(bool recording)
    {
        if (recording) _clipboardHotkeys?.Suspend();
        else _clipboardHotkeys?.Resume();
    }

    /// <summary>Restores Ctrl+Alt+C.</summary>
    [RelayCommand]
    private void ResetClipboardHotkey() => TrySetClipboardHotkey(DefaultClipboardHotkeyModifiers, DefaultClipboardHotkeyKey);

    partial void OnKeepConversionHistoryChanged(bool value) => WriteIfUser(p => p.KeepConversionHistory = value);

    partial void OnClipboardHotkeyEnabledChanged(bool value)
    {
        if (!_syncing) _clipboardHotkeys?.SetEnabled(value);
        UpdateClipboardHotkeyTexts();
        WriteIfUser(p => (p.ClipboardHotkey ??= new ClipboardHotkeyPreferences()).Enabled = value);
    }

    partial void OnClipboardHotkeyModifiersChanged(HotkeyModifiers value) => UpdateClipboardHotkeyTexts();

    partial void OnClipboardHotkeyKeyChanged(int value) => UpdateClipboardHotkeyTexts();

    partial void OnClipboardCopyResultChanged(bool value) =>
        WriteIfUser(p => (p.ClipboardHotkey ??= new ClipboardHotkeyPreferences()).CopyResult = value);

    partial void OnClipboardUseSelectionChanged(bool value) =>
        WriteIfUser(p => (p.ClipboardHotkey ??= new ClipboardHotkeyPreferences()).UseSelection = value);

    private void OnClipboardHotkeysPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HotkeyController.Status) or nameof(HotkeyController.IsEnabled) or nameof(HotkeyController.IsSiblingConflict))
            UpdateClipboardHotkeyTexts();
    }

    private void UpdateClipboardHotkeyTexts()
    {
        // Called from the partial On...Changed, possibly before the constructor ends.
        if (_texts is null) return;
        ClipboardHotkeyText = HotkeyTextFormatter.Format(ClipboardHotkeyModifiers, ClipboardHotkeyKey, _texts);
        ClipboardHotkeyStatus = ClipboardHotkeyEnabled ? _clipboardHotkeys?.Status : null;
        ClipboardHotkeyStatusText = StatusTextOf(ClipboardHotkeyEnabled, ClipboardHotkeyStatus, _clipboardHotkeys?.IsSiblingConflict == true);
    }

    /// <summary>Copies the clipboard section (called by <c>LoadFrom</c>, writes suspended).</summary>
    private void LoadClipboardFrom(ClipboardHotkeyPreferences clipboard)
    {
        ClipboardHotkeyEnabled = clipboard.Enabled;
        if (IsValidHotkey(clipboard.Modifiers, clipboard.Key))
        {
            ClipboardHotkeyModifiers = clipboard.Modifiers;
            ClipboardHotkeyKey = clipboard.Key;
        }
        else
        {
            ClipboardHotkeyModifiers = DefaultClipboardHotkeyModifiers;
            ClipboardHotkeyKey = DefaultClipboardHotkeyKey;
        }
        ClipboardCopyResult = clipboard.CopyResult;
        ClipboardUseSelection = clipboard.UseSelection;
    }
}
