using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Hotkeys;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Quick convert part of the settings: "Quick convert shortcut" section (switch, recorder, Reset, status).
/// Same behavior as the compact mode and clipboard hotkeys: try on the controller before writing, reread without
/// rewriting a change coming from elsewhere.
/// </summary>
public sealed partial class SettingsViewModel
{
    /// <summary>Default modifiers of the quick convert hotkey: Ctrl+Alt.</summary>
    public const HotkeyModifiers DefaultQuickConvertHotkeyModifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    /// <summary>Default key of the quick convert hotkey: K (VK_K).</summary>
    public const int DefaultQuickConvertHotkeyKey = QuickConvertHotkeyPreferences.DefaultKey;

    private readonly HotkeyController? _quickConvertHotkeys;

    /// <summary>"Quick convert shortcut" on (off by default).</summary>
    [ObservableProperty]
    public partial bool QuickConvertHotkeyEnabled { get; set; }

    /// <summary>Modifiers of the quick convert hotkey (change via <see cref="TrySetQuickConvertHotkey"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDefaultQuickConvertHotkey))]
    public partial HotkeyModifiers QuickConvertHotkeyModifiers { get; private set; }

    /// <summary>Key of the quick convert hotkey (change via <see cref="TrySetQuickConvertHotkey"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDefaultQuickConvertHotkey))]
    public partial int QuickConvertHotkeyKey { get; private set; }

    /// <summary>Hotkey equal to Ctrl+Alt+K ("Reset" button disabled).</summary>
    public bool IsDefaultQuickConvertHotkey =>
        QuickConvertHotkeyModifiers == DefaultQuickConvertHotkeyModifiers && QuickConvertHotkeyKey == DefaultQuickConvertHotkeyKey;

    /// <summary>Displayed hotkey: "Ctrl + Alt + K".</summary>
    [ObservableProperty]
    public partial string QuickConvertHotkeyText { get; private set; } = string.Empty;

    /// <summary>Hotkey status ("Off", "Shortcut active"...); empty without a controller or before its start.</summary>
    [ObservableProperty]
    public partial string QuickConvertHotkeyStatusText { get; private set; } = string.Empty;

    /// <summary>Last registration result; null: off or without a controller.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQuickConvertHotkeyProblem))]
    public partial HotkeyRegistration? QuickConvertHotkeyStatus { get; private set; }

    /// <summary>True when the last registration failed (conflict, including with another xRate shortcut).</summary>
    public bool HasQuickConvertHotkeyProblem => QuickConvertHotkeyStatus is HotkeyRegistration.Conflict or HotkeyRegistration.Failed;

    /// <summary>
    /// Registers a new quick convert hotkey; false (nothing is changed) if it is invalid or, with a
    /// controller, if it is refused (another application, or another xRate shortcut combination).
    /// </summary>
    public bool TrySetQuickConvertHotkey(HotkeyModifiers modifiers, int key)
    {
        if (!IsValidHotkey(modifiers, key)) return false;
        bool same = modifiers == QuickConvertHotkeyModifiers && key == QuickConvertHotkeyKey;
        if (same && (_quickConvertHotkeys is null || _quickConvertHotkeys.IsActive || !_quickConvertHotkeys.IsEnabled)) return true;
        if (_quickConvertHotkeys is not null && !_quickConvertHotkeys.TrySetHotkey(modifiers, key))
        {
            UpdateQuickConvertHotkeyTexts();
            return false;
        }
        if (same) return true;

        _syncing = true;
        try
        {
            QuickConvertHotkeyModifiers = modifiers;
            QuickConvertHotkeyKey = key;
        }
        finally
        {
            _syncing = false;
        }
        Write(p =>
        {
            p.QuickConvertHotkey ??= new QuickConvertHotkeyPreferences();
            p.QuickConvertHotkey.Modifiers = modifiers;
            p.QuickConvertHotkey.Key = key;
        });
        return true;
    }

    /// <summary>Quick convert hotkey recorder listening (true) or not (see <see cref="SetHotkeyRecording"/>).</summary>
    public void SetQuickConvertHotkeyRecording(bool recording)
    {
        if (recording) _quickConvertHotkeys?.Suspend();
        else _quickConvertHotkeys?.Resume();
    }

    /// <summary>Restores Ctrl+Alt+K.</summary>
    [RelayCommand]
    private void ResetQuickConvertHotkey() => TrySetQuickConvertHotkey(DefaultQuickConvertHotkeyModifiers, DefaultQuickConvertHotkeyKey);

    partial void OnQuickConvertHotkeyEnabledChanged(bool value)
    {
        if (!_syncing) _quickConvertHotkeys?.SetEnabled(value);
        UpdateQuickConvertHotkeyTexts();
        WriteIfUser(p => (p.QuickConvertHotkey ??= new QuickConvertHotkeyPreferences()).Enabled = value);
    }

    partial void OnQuickConvertHotkeyModifiersChanged(HotkeyModifiers value) => UpdateQuickConvertHotkeyTexts();

    partial void OnQuickConvertHotkeyKeyChanged(int value) => UpdateQuickConvertHotkeyTexts();

    private void OnQuickConvertHotkeysPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HotkeyController.Status) or nameof(HotkeyController.IsEnabled) or nameof(HotkeyController.IsSiblingConflict))
            UpdateQuickConvertHotkeyTexts();
    }

    private void UpdateQuickConvertHotkeyTexts()
    {
        // Called from the partial On...Changed, possibly before the constructor ends.
        if (_texts is null) return;
        QuickConvertHotkeyText = HotkeyTextFormatter.Format(QuickConvertHotkeyModifiers, QuickConvertHotkeyKey, _texts);
        QuickConvertHotkeyStatus = QuickConvertHotkeyEnabled ? _quickConvertHotkeys?.Status : null;
        QuickConvertHotkeyStatusText = StatusTextOf(QuickConvertHotkeyEnabled, QuickConvertHotkeyStatus, _quickConvertHotkeys?.IsSiblingConflict == true);
    }

    /// <summary>Copies the quick convert section (called by <c>LoadFrom</c>, writes suspended).</summary>
    private void LoadQuickConvertFrom(QuickConvertHotkeyPreferences quickConvert)
    {
        QuickConvertHotkeyEnabled = quickConvert.Enabled;
        if (IsValidHotkey(quickConvert.Modifiers, quickConvert.Key))
        {
            QuickConvertHotkeyModifiers = quickConvert.Modifiers;
            QuickConvertHotkeyKey = quickConvert.Key;
        }
        else
        {
            QuickConvertHotkeyModifiers = DefaultQuickConvertHotkeyModifiers;
            QuickConvertHotkeyKey = DefaultQuickConvertHotkeyKey;
        }
    }
}
