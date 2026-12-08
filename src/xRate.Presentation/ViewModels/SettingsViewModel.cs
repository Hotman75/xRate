using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Hotkeys;
using xRate.Presentation.Text;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Settings page: curves (sparklines, history chart), theme, Windows accent,
/// notification area and global hotkey of the compact mode; also the clipboard hotkey
/// (<c>SettingsViewModel.Clipboard.cs</c>), the quick convert hotkey (<c>SettingsViewModel.QuickConvert.cs</c>)
/// and "Keep conversion history".
/// Each change is written immediately through the preferences write delegate;
/// a change coming from elsewhere (other window, file) is reread without rewriting.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    /// <summary>Smallest virtual key code accepted for the hotkey.</summary>
    internal const int MinHotkeyKey = 0x08;

    /// <summary>Largest virtual key code accepted for the hotkey.</summary>
    internal const int MaxHotkeyKey = 0xFE;

    /// <summary>Default modifiers: Ctrl+Alt.</summary>
    public const HotkeyModifiers DefaultHotkeyModifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    /// <summary>Default key: X (VK_X).</summary>
    public const int DefaultHotkeyKey = 'X';

    private const HotkeyModifiers AllModifiers =
        HotkeyModifiers.Alt | HotkeyModifiers.Control | HotkeyModifiers.Shift | HotkeyModifiers.Win;

    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task> _updatePreferences;
    private readonly IUiDispatcher _dispatcher;
    private readonly IAppTexts _texts;
    private readonly HotkeyController? _hotkeys;
    private bool _syncing;
    private bool _disposed;

    /// <param name="preferences">Reads the preferences and notifies of changes.</param>
    /// <param name="updatePreferences">Only write point for the preferences (PreferencesUpdater.UpdateAsync on the app side).</param>
    /// <param name="dispatcher">UI thread (preference changes may arrive from elsewhere).</param>
    public SettingsViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher)
        : this(preferences, updatePreferences, dispatcher, EnglishAppTexts.Instance, hotkeys: null)
    {
    }

    /// <param name="preferences">Reads the preferences and notifies of changes.</param>
    /// <param name="updatePreferences">Only write point for the preferences (PreferencesUpdater.UpdateAsync on the app side).</param>
    /// <param name="dispatcher">UI thread (preference changes may arrive from elsewhere).</param>
    /// <param name="texts">Texts ("Ctrl + Alt + X" hotkey, registration state).</param>
    /// <param name="hotkeys">
    /// Hotkey registration (not owned): a new hotkey is tried there before being written;
    /// null (demo, tests): written without trying.
    /// </param>
    public SettingsViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        IAppTexts texts,
        HotkeyController? hotkeys)
        : this(preferences, updatePreferences, dispatcher, texts, hotkeys, clipboardHotkeys: null)
    {
    }

    /// <param name="preferences">Reads the preferences and notifies of changes.</param>
    /// <param name="updatePreferences">Only write point for the preferences (PreferencesUpdater.UpdateAsync on the app side).</param>
    /// <param name="dispatcher">UI thread (preference changes may arrive from elsewhere).</param>
    /// <param name="texts">Texts ("Ctrl + Alt + X" hotkeys, registration state).</param>
    /// <param name="hotkeys">Compact mode hotkey (not owned); null: written without trying.</param>
    /// <param name="clipboardHotkeys">
    /// "Convert clipboard shortcut" hotkey (<see cref="HotkeySlot.Clipboard"/>, not owned);
    /// null (demo, tests): written without trying.
    /// </param>
    public SettingsViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        IAppTexts texts,
        HotkeyController? hotkeys,
        HotkeyController? clipboardHotkeys)
        : this(preferences, updatePreferences, dispatcher, texts, hotkeys, clipboardHotkeys, startup: null)
    {
    }

    /// <param name="preferences">Reads the preferences and notifies of changes.</param>
    /// <param name="updatePreferences">Only write point for the preferences (PreferencesUpdater.UpdateAsync on the app side).</param>
    /// <param name="dispatcher">UI thread (preference changes may arrive from elsewhere).</param>
    /// <param name="texts">Texts ("Ctrl + Alt + X" hotkeys, registration state, start with Windows).</param>
    /// <param name="hotkeys">Compact mode hotkey (not owned); null: written without trying.</param>
    /// <param name="clipboardHotkeys">Clipboard hotkey (not owned); null: written without trying.</param>
    /// <param name="startup">
    /// "Start with Windows" (<c>SettingsViewModel.Startup.cs</c>, not owned); null (demo, no package identity,
    /// tests): setting hidden.
    /// </param>
    public SettingsViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        IAppTexts texts,
        HotkeyController? hotkeys,
        HotkeyController? clipboardHotkeys,
        IStartupRegistration? startup)
        : this(preferences, updatePreferences, dispatcher, texts, hotkeys, clipboardHotkeys, quickConvertHotkeys: null, startup)
    {
    }

    /// <param name="preferences">Reads the preferences and notifies of changes.</param>
    /// <param name="updatePreferences">Only write point for the preferences (PreferencesUpdater.UpdateAsync on the app side).</param>
    /// <param name="dispatcher">UI thread (preference changes may arrive from elsewhere).</param>
    /// <param name="texts">Texts ("Ctrl + Alt + X" hotkeys, registration state, start with Windows).</param>
    /// <param name="hotkeys">Compact mode hotkey (not owned); null: written without trying.</param>
    /// <param name="clipboardHotkeys">Clipboard hotkey (not owned); null: written without trying.</param>
    /// <param name="quickConvertHotkeys">
    /// "Quick convert shortcut" hotkey (<see cref="HotkeySlot.QuickConvert"/>, not owned);
    /// null (demo, tests): written without trying.
    /// </param>
    /// <param name="startup">
    /// "Start with Windows" (<c>SettingsViewModel.Startup.cs</c>, not owned); null (demo, no package identity,
    /// tests): setting hidden.
    /// </param>
    public SettingsViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        IAppTexts texts,
        HotkeyController? hotkeys,
        HotkeyController? clipboardHotkeys,
        HotkeyController? quickConvertHotkeys,
        IStartupRegistration? startup)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(updatePreferences);
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(texts);
        _preferences = preferences;
        _updatePreferences = updatePreferences;
        _dispatcher = dispatcher;
        _texts = texts;
        _hotkeys = hotkeys;
        _clipboardHotkeys = clipboardHotkeys;
        _quickConvertHotkeys = quickConvertHotkeys;

        LoadFrom(_preferences.Current);
        UpdateHotkeyTexts();
        UpdateClipboardHotkeyTexts();
        UpdateQuickConvertHotkeyTexts();
        _preferences.Changed += OnPreferencesChanged;
        if (_hotkeys is not null) _hotkeys.PropertyChanged += OnHotkeysPropertyChanged;
        if (_clipboardHotkeys is not null) _clipboardHotkeys.PropertyChanged += OnClipboardHotkeysPropertyChanged;
        if (_quickConvertHotkeys is not null) _quickConvertHotkeys.PropertyChanged += OnQuickConvertHotkeysPropertyChanged;
        InitializeStartup(startup);
    }

    /// <summary>Themes offered, in display order.</summary>
    public static IReadOnlyList<AppTheme> Themes { get; } = [AppTheme.System, AppTheme.Light, AppTheme.Dark];

    /// <summary>"Show sparklines": 7-day sparklines of the favorites.</summary>
    [ObservableProperty]
    public partial bool ShowSparklines { get; set; }

    /// <summary>"Show history chart": history chart card.</summary>
    [ObservableProperty]
    public partial bool ShowHistoryChart { get; set; }

    /// <summary>Application theme.</summary>
    [ObservableProperty]
    public partial AppTheme Theme { get; set; }

    /// <summary>Windows accent instead of the brand blue.</summary>
    [ObservableProperty]
    public partial bool UseWindowsAccent { get; set; }

    /// <summary>Stay in the notification area when the window is closed.</summary>
    [ObservableProperty]
    public partial bool StayInTray { get; set; }

    /// <summary>Global hotkey enabled.</summary>
    [ObservableProperty]
    public partial bool HotkeyEnabled { get; set; }

    /// <summary>Hotkey modifiers (change via <see cref="TrySetHotkey"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDefaultHotkey))]
    public partial HotkeyModifiers HotkeyModifiers { get; private set; }

    /// <summary>Virtual key code of the hotkey (change via <see cref="TrySetHotkey"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDefaultHotkey))]
    public partial int HotkeyKey { get; private set; }

    /// <summary>Hotkey equal to Ctrl+Alt+X ("Reset" button disabled).</summary>
    public bool IsDefaultHotkey => HotkeyModifiers == DefaultHotkeyModifiers && HotkeyKey == DefaultHotkeyKey;

    /// <summary>Displayed hotkey: "Ctrl + Alt + X".</summary>
    [ObservableProperty]
    public partial string HotkeyText { get; private set; } = string.Empty;

    /// <summary>
    /// Hotkey status: "Off" when it is disabled, otherwise according to the registration ("Shortcut active",
    /// "Shortcut in use by another app", "Couldn't register shortcut"); empty without a controller or before its start.
    /// </summary>
    [ObservableProperty]
    public partial string HotkeyStatusText { get; private set; } = string.Empty;

    /// <summary>Last registration result (<see cref="HotkeyController.Status"/>); null: off or without a controller.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHotkeyProblem))]
    public partial HotkeyRegistration? HotkeyStatus { get; private set; }

    /// <summary>True when the last registration failed (conflict or other): error state of the recorder.</summary>
    public bool HasHotkeyProblem => HotkeyStatus is HotkeyRegistration.Conflict or HotkeyRegistration.Failed;

    /// <summary>
    /// Valid hotkey: at least one known modifier, a key between 0x08 and 0xFE that is not
    /// itself a modifier (Shift, Ctrl, Alt, Windows).
    /// </summary>
    public static bool IsValidHotkey(HotkeyModifiers modifiers, int key) =>
        modifiers != HotkeyModifiers.None
        && (modifiers & ~AllModifiers) == 0
        && key is >= MinHotkeyKey and <= MaxHotkeyKey
        && !IsModifierKey(key);

    /// <summary>
    /// Registers a new hotkey; false (nothing is changed) if it is invalid or, with a controller,
    /// if the system refuses it (conflict: the old one is restored, <see cref="HotkeyStatusText"/> says so).
    /// </summary>
    public bool TrySetHotkey(HotkeyModifiers modifiers, int key)
    {
        if (!IsValidHotkey(modifiers, key)) return false;
        bool same = modifiers == HotkeyModifiers && key == HotkeyKey;
        // Same shortcut: nothing to do, unless the controller should hold it but does not (conflict at startup):
        // entering it again retries the registration.
        if (same && (_hotkeys is null || _hotkeys.IsActive || !_hotkeys.IsEnabled)) return true;
        if (_hotkeys is not null && !_hotkeys.TrySetHotkey(modifiers, key))
        {
            UpdateHotkeyTexts();
            return false;
        }
        if (same) return true; // registered again, preferences unchanged

        _syncing = true;
        try
        {
            HotkeyModifiers = modifiers;
            HotkeyKey = key;
        }
        finally
        {
            _syncing = false;
        }
        Write(p =>
        {
            p.Compact.HotkeyModifiers = modifiers;
            p.Compact.HotkeyKey = key;
        });
        return true;
    }

    /// <summary>Task of the last write started (tests, wait before closing).</summary>
    internal Task LastWrite { get; private set; } = Task.CompletedTask;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _preferences.Changed -= OnPreferencesChanged;
        if (_hotkeys is not null) _hotkeys.PropertyChanged -= OnHotkeysPropertyChanged;
        if (_clipboardHotkeys is not null) _clipboardHotkeys.PropertyChanged -= OnClipboardHotkeysPropertyChanged;
        if (_quickConvertHotkeys is not null) _quickConvertHotkeys.PropertyChanged -= OnQuickConvertHotkeysPropertyChanged;
    }

    /// <summary>
    /// Hotkey recorder listening (true) or not: the global hotkey is suspended while listening then
    /// restored (<see cref="HotkeyController.Suspend"/>), without writing the preferences.
    /// </summary>
    public void SetHotkeyRecording(bool recording)
    {
        if (recording) _hotkeys?.Suspend();
        else _hotkeys?.Resume();
    }

    /// <summary>Restores the default hotkey Ctrl+Alt+X.</summary>
    [RelayCommand]
    private void ResetHotkey() => TrySetHotkey(DefaultHotkeyModifiers, DefaultHotkeyKey);

    partial void OnShowSparklinesChanged(bool value) => WriteIfUser(p => p.ShowSparklines = value);

    partial void OnShowHistoryChartChanged(bool value) => WriteIfUser(p => p.ShowHistoryChart = value);

    partial void OnThemeChanged(AppTheme value) => WriteIfUser(p => p.Theme = value);

    partial void OnUseWindowsAccentChanged(bool value) => WriteIfUser(p => p.UseWindowsAccent = value);

    partial void OnStayInTrayChanged(bool value)
    {
        WriteIfUser(p => p.StayInTray = value);
        UpdateStartupTexts(); // "Keep in tray" hint of the start with Windows status
    }

    partial void OnHotkeyEnabledChanged(bool value)
    {
        // The controller also follows the preferences; applied right away so as not to wait for the batched write.
        if (!_syncing) _hotkeys?.SetEnabled(value);
        UpdateHotkeyTexts();
        WriteIfUser(p => p.Compact.HotkeyEnabled = value);
    }

    partial void OnHotkeyModifiersChanged(HotkeyModifiers value) => UpdateHotkeyTexts();

    partial void OnHotkeyKeyChanged(int value) => UpdateHotkeyTexts();

    private void OnHotkeysPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HotkeyController.Status) or nameof(HotkeyController.IsEnabled) or nameof(HotkeyController.IsSiblingConflict))
            UpdateHotkeyTexts();
    }

    /// <summary>Recomputes <see cref="HotkeyText"/>, <see cref="HotkeyStatus"/> and <see cref="HotkeyStatusText"/>.</summary>
    private void UpdateHotkeyTexts()
    {
        // Called from the partial On...Changed, possibly before the constructor ends.
        if (_texts is null) return;
        HotkeyText = HotkeyTextFormatter.Format(HotkeyModifiers, HotkeyKey, _texts);
        HotkeyStatus = HotkeyEnabled ? _hotkeys?.Status : null;
        HotkeyStatusText = StatusTextOf(HotkeyEnabled, HotkeyStatus, _hotkeys?.IsSiblingConflict == true);
    }

    /// <summary>
    /// "Off", "Shortcut active", "Shortcut in use by another app", "Same shortcut as another xRate shortcut"
    /// (<paramref name="siblingConflict"/>), "Couldn't register shortcut" or empty.
    /// </summary>
    private string StatusTextOf(bool enabled, HotkeyRegistration? status, bool siblingConflict = false) =>
        !enabled
            ? _texts.HotkeyStatusOff
            : status switch
            {
                HotkeyRegistration.Registered => _texts.HotkeyStatusRegistered,
                HotkeyRegistration.Conflict when siblingConflict => _texts.HotkeyStatusSiblingConflict,
                HotkeyRegistration.Conflict => _texts.HotkeyStatusConflict,
                HotkeyRegistration.Failed => _texts.HotkeyStatusFailed,
                _ => string.Empty,
            };

    private static bool IsModifierKey(int key) => key is
        0x10 or 0x11 or 0x12      // VK_SHIFT, VK_CONTROL, VK_MENU
        or 0x5B or 0x5C           // VK_LWIN, VK_RWIN
        or (>= 0xA0 and <= 0xA5); // VK_LSHIFT … VK_RMENU

    private void WriteIfUser(Action<AppPreferences> mutate)
    {
        if (!_syncing) Write(mutate);
    }

    private void Write(Action<AppPreferences> mutate)
    {
        if (_disposed) return;
        LastWrite = WriteAsync(mutate);
    }

    private async Task WriteAsync(Action<AppPreferences> mutate)
    {
        try
        {
            await _updatePreferences(mutate);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Write failed: the really saved values are displayed again, and the global hotkey
            // goes back to the one from the preferences (the new one may have been registered before the failure).
            Reload();
            _hotkeys?.Resync();
            _clipboardHotkeys?.Resync();
            _quickConvertHotkeys?.Resync();
        }
    }

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.HasThreadAccess) Reload();
        else _dispatcher.Post(Reload);
    }

    private void Reload()
    {
        if (!_disposed) LoadFrom(_preferences.Current);
    }

    /// <summary>Copies <paramref name="p"/> into the properties, without triggering a write.</summary>
    private void LoadFrom(AppPreferences p)
    {
        _syncing = true;
        try
        {
            ShowSparklines = p.ShowSparklines;
            ShowHistoryChart = p.ShowHistoryChart;
            Theme = Enum.IsDefined(p.Theme) ? p.Theme : AppTheme.System;
            UseWindowsAccent = p.UseWindowsAccent;
            StayInTray = p.StayInTray;
            var compact = p.Compact ?? new CompactPreferences();
            HotkeyEnabled = compact.HotkeyEnabled;
            if (IsValidHotkey(compact.HotkeyModifiers, compact.HotkeyKey))
            {
                HotkeyModifiers = compact.HotkeyModifiers;
                HotkeyKey = compact.HotkeyKey;
            }
            else
            {
                HotkeyModifiers = DefaultHotkeyModifiers;
                HotkeyKey = DefaultHotkeyKey;
            }
            KeepConversionHistory = p.KeepConversionHistory;
            LoadClipboardFrom(p.ClipboardHotkey ?? new ClipboardHotkeyPreferences());
            LoadQuickConvertFrom(p.QuickConvertHotkey ?? new QuickConvertHotkeyPreferences());
            LoadCopyFrom(p);
            LoadTrendFrom(p);
        }
        finally
        {
            _syncing = false;
        }
        // Really saved values (including a failed write): the controller aligns with them.
        _hotkeys?.SetEnabled(HotkeyEnabled);
        _clipboardHotkeys?.SetEnabled(ClipboardHotkeyEnabled);
        _quickConvertHotkeys?.SetEnabled(QuickConvertHotkeyEnabled);
    }
}
