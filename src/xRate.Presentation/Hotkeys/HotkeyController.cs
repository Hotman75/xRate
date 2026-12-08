using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Hotkeys;

/// <summary>
/// Global hotkey of a <see cref="HotkeySlot"/> (compact mode by default, clipboard, quick convert): registers
/// via <see cref="IGlobalHotkey"/> the hotkey from the preferences
/// (<see cref="CompactPreferences"/>, <see cref="ClipboardHotkeyPreferences"/>,
/// <see cref="QuickConvertHotkeyPreferences"/>) and follows their changes. Never writes the preferences
/// (only <see cref="SettingsViewModel"/> writes them): a new hotkey is first tried here;
/// on conflict, the old one is restored and nothing must be written.
/// Call on the thread of the window that receives WM_HOTKEY.
/// </summary>
public sealed partial class HotkeyController : ObservableObject, IDisposable
{
    /// <summary>Single identifier of the hotkey (RegisterHotKey).</summary>
    public const int HotkeyId = 1;

    private readonly IGlobalHotkey _hotkey;
    private readonly IPreferencesService _preferences;
    private readonly IUiDispatcher _dispatcher;
    private readonly HotkeySlot _slot;
    private readonly HotkeyBinding _default;
    private readonly List<HotkeyController> _siblings = [];
    private bool _started;
    private bool _registered;
    private bool _suspended;
    private bool _disposed;

    /// <param name="hotkey">System registration of the hotkey.</param>
    /// <param name="preferences">Preferences read (hotkey, enabled) and followed.</param>
    /// <param name="dispatcher">Window thread (preference changes may arrive from elsewhere).</param>
    public HotkeyController(IGlobalHotkey hotkey, IPreferencesService preferences, IUiDispatcher dispatcher)
        : this(hotkey, preferences, dispatcher, HotkeySlot.Compact)
    {
    }

    /// <summary>Hotkey of a slot (<see cref="HotkeySlot.Compact"/> id 1, <see cref="HotkeySlot.Clipboard"/> id 2, <see cref="HotkeySlot.QuickConvert"/> id 3).</summary>
    /// <param name="hotkey">System registration of the hotkey.</param>
    /// <param name="preferences">Preferences read (hotkey, enabled) and followed.</param>
    /// <param name="dispatcher">Window thread (preference changes may arrive from elsewhere).</param>
    /// <param name="slot">Identifier and location of the hotkey in the preferences.</param>
    public HotkeyController(IGlobalHotkey hotkey, IPreferencesService preferences, IUiDispatcher dispatcher, HotkeySlot slot)
    {
        _hotkey = hotkey ?? throw new ArgumentNullException(nameof(hotkey));
        _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _slot = slot ?? throw new ArgumentNullException(nameof(slot));
        _default = DefaultOf(slot);
        ReadPreferences(out bool enabled, out var modifiers, out int key);
        IsEnabled = enabled;
        Modifiers = modifiers;
        Key = key;
        _hotkey.Pressed += OnHotkeyPressed;
        _preferences.Changed += OnPreferencesChanged;
    }

    /// <summary>Hotkey pressed (only if it is registered).</summary>
    public event EventHandler? Pressed;

    /// <summary>
    /// Result of the last registration: <see cref="HotkeyRegistration.Conflict"/> also after a refused attempt
    /// (the old hotkey is then restored); null = "Off" (disabled or not started yet).
    /// </summary>
    [ObservableProperty]
    public partial HotkeyRegistration? Status { get; private set; }

    /// <summary>Hotkey enabled.</summary>
    [ObservableProperty]
    public partial bool IsEnabled { get; private set; }

    /// <summary>Modifiers of the retained hotkey.</summary>
    [ObservableProperty]
    public partial HotkeyModifiers Modifiers { get; private set; }

    /// <summary>Virtual key of the retained hotkey.</summary>
    [ObservableProperty]
    public partial int Key { get; private set; }

    /// <summary>
    /// True when the last attempt was refused because another linked app hotkey (<see cref="Link(HotkeyController[])"/>)
    /// already uses the combination, or when the preferences give more than one enabled hotkey the same combination
    /// (the lowest slot id keeps it, higher ids yield); <see cref="Status"/> is then <see cref="HotkeyRegistration.Conflict"/>.
    /// </summary>
    [ObservableProperty]
    public partial bool IsSiblingConflict { get; private set; }

    /// <summary>Hotkey slot (RegisterHotKey identifier, preferences reading).</summary>
    public HotkeySlot Slot => _slot;

    /// <summary>Default modifiers of the slot (Ctrl+Alt).</summary>
    public HotkeyModifiers DefaultModifiers => _default.Modifiers;

    /// <summary>Default key of the slot (X for compact mode, C for clipboard, K for quick convert).</summary>
    public int DefaultKey => _default.Key;

    /// <summary>True when the hotkey is registered with the system.</summary>
    public bool IsActive => _registered;

    /// <summary>
    /// Links two app hotkeys (and any hotkeys already linked to either): each refuses a combination held by any
    /// other (even disabled), with <see cref="IsSiblingConflict"/>.
    /// </summary>
    public static void Link(HotkeyController first, HotkeyController second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (ReferenceEquals(first, second)) throw new ArgumentException("A shortcut cannot be linked to itself.", nameof(second));
        LinkGroup([first, second]);
    }

    /// <summary>
    /// Links all given app hotkeys (and any hotkeys already linked to them) into one sibling group: each refuses a
    /// combination held by any other (even disabled), with <see cref="IsSiblingConflict"/>.
    /// </summary>
    public static void Link(params HotkeyController[] controllers)
    {
        ArgumentNullException.ThrowIfNull(controllers);
        for (int i = 0; i < controllers.Length; i++)
        {
            if (controllers[i] is null)
                throw new ArgumentNullException(nameof(controllers), "A linked shortcut cannot be null.");
            for (int j = i + 1; j < controllers.Length; j++)
            {
                if (ReferenceEquals(controllers[i], controllers[j]))
                    throw new ArgumentException("A shortcut cannot be linked to itself.", nameof(controllers));
            }
        }
        if (controllers.Length < 2) return;
        LinkGroup(controllers);
    }

    /// <summary>True when another linked hotkey already holds <paramref name="modifiers"/> + <paramref name="key"/>.</summary>
    public bool IsUsedBySibling(HotkeyModifiers modifiers, int key)
    {
        foreach (var sibling in _siblings)
        {
            if (!sibling._disposed && sibling.Modifiers == modifiers && sibling.Key == key)
                return true;
        }
        return false;
    }

    /// <summary>True while a new hotkey is being registered (see <see cref="Suspend"/>).</summary>
    public bool IsSuspended => _suspended;

    /// <summary>Registers the hotkey from the preferences if enabled (once the message window is created). Idempotent.</summary>
    public void Start()
    {
        if (_disposed || _started) return;
        _started = true;
        Apply();
    }

    /// <summary>
    /// Tries <paramref name="modifiers"/> + <paramref name="key"/>. Invalid: false, nothing changes.
    /// Disabled or not started: retained without registration (true). Otherwise registered; on failure
    /// (<see cref="Status"/> = Conflict or Failed), the old hotkey is restored and false is returned.
    /// Does not write the preferences.
    /// </summary>
    public bool TrySetHotkey(HotkeyModifiers modifiers, int key)
    {
        if (_disposed || !SettingsViewModel.IsValidHotkey(modifiers, key)) return false;
        bool same = modifiers == Modifiers && key == Key;
        if ((!same && IsUsedBySibling(modifiers, key)) || (same && YieldsToSibling()))
        {
            // Combination held by another app hotkey: refused even if disabled when changing, or when retrying a yielded combination.
            IsSiblingConflict = true;
            Status = HotkeyRegistration.Conflict;
            return false;
        }
        IsSiblingConflict = false;
        if (!_started || !IsEnabled)
        {
            Modifiers = modifiers;
            Key = key;
            return true;
        }
        if (_registered && same) return true;

        if (_suspended)
        {
            // Suspended: the combination is only tried (conflict detected), then released until Resume.
            var probe = _hotkey.Register(_slot.Id, modifiers, key);
            Status = probe;
            if (probe != HotkeyRegistration.Registered) return false;
            _hotkey.Unregister(_slot.Id);
            Modifiers = modifiers;
            Key = key;
            RefreshSiblings();
            return true;
        }

        EvictYieldingSiblings();

        var result = _hotkey.Register(_slot.Id, modifiers, key);
        if (result == HotkeyRegistration.Registered)
        {
            _registered = true;
            Modifiers = modifiers;
            Key = key;
            Status = result;
            RefreshSiblings();
            return true;
        }

        // Combination refused: the old one stays in place (registered again if it was).
        _registered = _registered && _hotkey.Register(_slot.Id, Modifiers, Key) == HotkeyRegistration.Registered;
        Status = result;
        return false;
    }

    /// <summary>Restores the slot's default hotkey: Ctrl+Alt+X (compact mode), Ctrl+Alt+C (clipboard), Ctrl+Alt+K (quick convert).</summary>
    public bool ResetToDefault() =>
        TrySetHotkey(_default.Modifiers, _default.Key);

    /// <summary>Enables (registers) or disables (removes) the hotkey, without writing the preferences.</summary>
    public void SetEnabled(bool enabled)
    {
        if (_disposed || IsEnabled == enabled) return;
        IsEnabled = enabled;
        if (_started) Apply();
    }

    /// <summary>
    /// Temporarily releases the hotkey (hotkey recorder listening: the current combination must reach
    /// it), without changing <see cref="IsEnabled"/>, <see cref="Status"/> or the preferences. See <see cref="Resume"/>.
    /// </summary>
    public void Suspend()
    {
        if (_disposed || _suspended) return;
        _suspended = true;
        if (_registered) _hotkey.Unregister(_slot.Id);
        _registered = false;
    }

    /// <summary>End of <see cref="Suspend"/>: the retained hotkey is registered again if it is enabled.</summary>
    public void Resume()
    {
        if (_disposed || !_suspended) return;
        _suspended = false;
        if (_started) Apply();
    }

    /// <summary>
    /// Goes back to the hotkey from the preferences (e.g. writing the new hotkey failed after it was registered);
    /// no effect if it is already the retained one. Does not write the preferences.
    /// </summary>
    public void Resync()
    {
        if (_dispatcher.HasThreadAccess) Reload();
        else _dispatcher.Post(Reload);
    }

    /// <summary>Removes the hotkey (exit).</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _preferences.Changed -= OnPreferencesChanged;
        _hotkey.Pressed -= OnHotkeyPressed;
        if (_registered) _hotkey.Unregister(_slot.Id);
        _registered = false;
        Status = null;
        RefreshSiblings();
    }

    /// <summary>Registers or removes according to <see cref="IsEnabled"/>, <see cref="Modifiers"/> and <see cref="Key"/>.</summary>
    private void Apply()
    {
        if (!IsEnabled)
        {
            if (_registered) _hotkey.Unregister(_slot.Id);
            _registered = false;
            Status = null;
            IsSiblingConflict = false;
            RefreshSiblings();
            return;
        }
        if (_suspended) return; // registered again by Resume

        if (YieldsToSibling())
        {
            // Same combination as a higher-priority app hotkey (preferences modified elsewhere):
            // explicit conflict, without letting Windows answer "Conflict" as for another application.
            if (_registered) _hotkey.Unregister(_slot.Id);
            _registered = false;
            IsSiblingConflict = true;
            Status = HotkeyRegistration.Conflict;
            RefreshSiblings(); // the combination held before may be awaited by another sibling
            return;
        }
        IsSiblingConflict = false;
        // Any sibling holding this combination that must yield it (higher id) releases it first.
        EvictYieldingSiblings();

        var result = _hotkey.Register(_slot.Id, Modifiers, Key);
        _registered = result == HotkeyRegistration.Registered;
        Status = result;
        RefreshSiblings();
    }

    /// <summary>
    /// True when any linked hotkey, enabled, holds the same combination and goes first (lower slot id wins,
    /// deterministic and free of cycles).
    /// </summary>
    private bool YieldsToSibling()
    {
        foreach (var sibling in _siblings)
        {
            if (sibling is { _disposed: false, IsEnabled: true }
                && sibling.Modifiers == Modifiers && sibling.Key == Key
                && sibling._slot.Id < _slot.Id)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Unregisters any linked hotkey that currently holds a combination it must now yield.</summary>
    private void EvictYieldingSiblings()
    {
        foreach (var sibling in _siblings)
        {
            if (sibling is { _disposed: false, _registered: true } && sibling.YieldsToSibling())
                sibling.Apply();
        }
    }

    /// <summary>
    /// Linked hotkeys in sibling conflict are retried in ascending slot id order once no lower-id enabled sibling
    /// opposes them; the lowest waiting id registers and higher ids still sharing its combination keep yielding.
    /// </summary>
    private void RefreshSiblings()
    {
        foreach (var sibling in _siblings)
        {
            if (sibling is { _disposed: false, _started: true, IsEnabled: true, IsSiblingConflict: true }
                && !sibling.YieldsToSibling())
            {
                sibling.Apply();
            }
        }
    }

    private static void LinkGroup(HotkeyController[] controllers)
    {
        var group = new List<HotkeyController>();
        void Collect(HotkeyController c)
        {
            if (group.Contains(c)) return;
            group.Add(c);
            foreach (var s in c._siblings) Collect(s);
        }
        foreach (var c in controllers) Collect(c);

        foreach (var a in group)
        {
            foreach (var b in group)
            {
                if (!ReferenceEquals(a, b) && !a._siblings.Contains(b))
                    a._siblings.Add(b);
            }
            a._siblings.Sort((x, y) => x._slot.Id.CompareTo(y._slot.Id));
        }
    }

    private void ReadPreferences(out bool enabled, out HotkeyModifiers modifiers, out int key)
    {
        var binding = _slot.Read(Guarded(_preferences.Current));
        enabled = binding.Enabled;
        if (SettingsViewModel.IsValidHotkey(binding.Modifiers, binding.Key))
        {
            modifiers = binding.Modifiers;
            key = binding.Key;
        }
        else
        {
            modifiers = _default.Modifiers;
            key = _default.Key;
        }
    }

    /// <summary>Preferences without a null hotkey section (incomplete file): default sections instead.</summary>
    private static AppPreferences Guarded(AppPreferences? preferences)
    {
        if (preferences is { Compact: not null, ClipboardHotkey: not null, QuickConvertHotkey: not null }) return preferences;
        return new AppPreferences
        {
            Compact = preferences?.Compact ?? new CompactPreferences(),
            ClipboardHotkey = preferences?.ClipboardHotkey ?? new ClipboardHotkeyPreferences(),
            QuickConvertHotkey = preferences?.QuickConvertHotkey ?? new QuickConvertHotkeyPreferences(),
        };
    }

    /// <summary>Default hotkey of the slot (new preferences); Ctrl+Alt+X if the slot has no valid one.</summary>
    private static HotkeyBinding DefaultOf(HotkeySlot slot)
    {
        var binding = slot.Read(new AppPreferences());
        return SettingsViewModel.IsValidHotkey(binding.Modifiers, binding.Key)
            ? binding
            : new HotkeyBinding(binding.Enabled, SettingsViewModel.DefaultHotkeyModifiers, SettingsViewModel.DefaultHotkeyKey);
    }

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.HasThreadAccess) Reload();
        else _dispatcher.Post(Reload);
    }

    /// <summary>Follows a preferences change (settings, other window); nothing if the retained hotkey is already the right one.</summary>
    private void Reload()
    {
        if (_disposed) return;
        ReadPreferences(out bool enabled, out var modifiers, out int key);
        if (enabled == IsEnabled && modifiers == Modifiers && key == Key) return;
        IsEnabled = enabled;
        Modifiers = modifiers;
        Key = key;
        if (_started) Apply();
    }

    private void OnHotkeyPressed(object? sender, int id)
    {
        if (_disposed || id != _slot.Id || !_registered) return;
        Pressed?.Invoke(this, EventArgs.Empty);
    }
}
