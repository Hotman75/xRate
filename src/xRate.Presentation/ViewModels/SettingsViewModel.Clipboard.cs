using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Hotkeys;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Phase 7b des réglages : section « Convert clipboard shortcut » (§2.3 : interrupteur, enregistreur, Reset,
/// « Copy the result to the clipboard », « Convert the selected text ») et « Keep conversion history » (§2.5).
/// Même fonctionnement que le raccourci du mode compact : essai sur le contrôleur avant écriture, relecture sans
/// réécriture d'un changement venu d'ailleurs.
/// </summary>
public sealed partial class SettingsViewModel
{
    /// <summary>Modificateurs par défaut du raccourci du presse-papiers : Ctrl+Alt.</summary>
    public const HotkeyModifiers DefaultClipboardHotkeyModifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    /// <summary>Touche par défaut du raccourci du presse-papiers : C (VK_C).</summary>
    public const int DefaultClipboardHotkeyKey = ClipboardHotkeyPreferences.DefaultKey;

    private readonly HotkeyController? _clipboardHotkeys;

    /// <summary>« Keep conversion history » (activé par défaut).</summary>
    [ObservableProperty]
    public partial bool KeepConversionHistory { get; set; }

    /// <summary>« Convert clipboard shortcut » activé (désactivé par défaut).</summary>
    [ObservableProperty]
    public partial bool ClipboardHotkeyEnabled { get; set; }

    /// <summary>Modificateurs du raccourci du presse-papiers (modifier via <see cref="TrySetClipboardHotkey"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDefaultClipboardHotkey))]
    public partial HotkeyModifiers ClipboardHotkeyModifiers { get; private set; }

    /// <summary>Touche du raccourci du presse-papiers (modifier via <see cref="TrySetClipboardHotkey"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDefaultClipboardHotkey))]
    public partial int ClipboardHotkeyKey { get; private set; }

    /// <summary>Raccourci égal à Ctrl+Alt+C (bouton « Reset » désactivé).</summary>
    public bool IsDefaultClipboardHotkey =>
        ClipboardHotkeyModifiers == DefaultClipboardHotkeyModifiers && ClipboardHotkeyKey == DefaultClipboardHotkeyKey;

    /// <summary>Raccourci affiché : « Ctrl + Alt + C ».</summary>
    [ObservableProperty]
    public partial string ClipboardHotkeyText { get; private set; } = string.Empty;

    /// <summary>État du raccourci (« Off », « Shortcut active »…) ; vide sans contrôleur ou avant son démarrage.</summary>
    [ObservableProperty]
    public partial string ClipboardHotkeyStatusText { get; private set; } = string.Empty;

    /// <summary>Dernier résultat d'enregistrement ; null : off ou sans contrôleur.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasClipboardHotkeyProblem))]
    public partial HotkeyRegistration? ClipboardHotkeyStatus { get; private set; }

    /// <summary>True quand le dernier enregistrement a échoué (conflit, y compris avec le raccourci du mode compact).</summary>
    public bool HasClipboardHotkeyProblem => ClipboardHotkeyStatus is HotkeyRegistration.Conflict or HotkeyRegistration.Failed;

    /// <summary>« Copy the result to the clipboard » (désactivé par défaut).</summary>
    [ObservableProperty]
    public partial bool ClipboardCopyResult { get; set; }

    /// <summary>« Convert the selected text » (Ctrl+C simulé, désactivé par défaut).</summary>
    [ObservableProperty]
    public partial bool ClipboardUseSelection { get; set; }

    /// <summary>
    /// Enregistre un nouveau raccourci du presse-papiers ; false (rien n'est changé) s'il est invalide ou, avec un
    /// contrôleur, s'il est refusé (autre application, ou combinaison du raccourci du mode compact).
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

    /// <summary>Enregistreur du raccourci du presse-papiers à l'écoute (true) ou non (voir <see cref="SetHotkeyRecording"/>).</summary>
    public void SetClipboardHotkeyRecording(bool recording)
    {
        if (recording) _clipboardHotkeys?.Suspend();
        else _clipboardHotkeys?.Resume();
    }

    /// <summary>Rétablit Ctrl+Alt+C.</summary>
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
        // Appelé depuis les partial On…Changed, éventuellement avant la fin du constructeur.
        if (_texts is null) return;
        ClipboardHotkeyText = HotkeyTextFormatter.Format(ClipboardHotkeyModifiers, ClipboardHotkeyKey, _texts);
        ClipboardHotkeyStatus = ClipboardHotkeyEnabled ? _clipboardHotkeys?.Status : null;
        ClipboardHotkeyStatusText = StatusTextOf(ClipboardHotkeyEnabled, ClipboardHotkeyStatus, _clipboardHotkeys?.IsSiblingConflict == true);
    }

    /// <summary>Recopie la section presse-papiers (appelé par <c>LoadFrom</c>, écritures suspendues).</summary>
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
