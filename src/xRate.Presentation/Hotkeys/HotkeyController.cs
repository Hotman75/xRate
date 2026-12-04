using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Hotkeys;

/// <summary>
/// Raccourci global d'un <see cref="HotkeySlot"/> (mode compact par défaut, presse-papiers en phase 7b) : enregistre
/// via <see cref="IGlobalHotkey"/> le raccourci des préférences
/// (<see cref="CompactPreferences"/>, <see cref="ClipboardHotkeyPreferences"/>) et suit leurs changements. N'écrit jamais les préférences
/// (seul <see cref="SettingsViewModel"/> les écrit) : un nouveau raccourci est d'abord essayé ici ;
/// en cas de conflit, l'ancien est restauré et rien ne doit être écrit.
/// À appeler sur le thread de la fenêtre qui reçoit WM_HOTKEY.
/// </summary>
public sealed partial class HotkeyController : ObservableObject, IDisposable
{
    /// <summary>Identifiant unique du raccourci (RegisterHotKey).</summary>
    public const int HotkeyId = 1;

    private readonly IGlobalHotkey _hotkey;
    private readonly IPreferencesService _preferences;
    private readonly IUiDispatcher _dispatcher;
    private readonly HotkeySlot _slot;
    private readonly HotkeyBinding _default;
    private HotkeyController? _sibling;
    private bool _started;
    private bool _registered;
    private bool _suspended;
    private bool _disposed;

    /// <param name="hotkey">Enregistrement système du raccourci.</param>
    /// <param name="preferences">Préférences lues (raccourci, activation) et suivies.</param>
    /// <param name="dispatcher">Thread de la fenêtre (les changements de préférences peuvent arriver d'ailleurs).</param>
    public HotkeyController(IGlobalHotkey hotkey, IPreferencesService preferences, IUiDispatcher dispatcher)
        : this(hotkey, preferences, dispatcher, HotkeySlot.Compact)
    {
    }

    /// <summary>Raccourci d'un emplacement (phase 7b : <see cref="HotkeySlot.Compact"/> id 1, <see cref="HotkeySlot.Clipboard"/> id 2).</summary>
    /// <param name="hotkey">Enregistrement système du raccourci.</param>
    /// <param name="preferences">Préférences lues (raccourci, activation) et suivies.</param>
    /// <param name="dispatcher">Thread de la fenêtre (les changements de préférences peuvent arriver d'ailleurs).</param>
    /// <param name="slot">Identifiant et emplacement du raccourci dans les préférences.</param>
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

    /// <summary>Raccourci pressé (seulement s'il est enregistré).</summary>
    public event EventHandler? Pressed;

    /// <summary>
    /// Résultat du dernier enregistrement : <see cref="HotkeyRegistration.Conflict"/> aussi après un essai refusé
    /// (l'ancien raccourci est alors restauré) ; null = « Off » (désactivé ou pas encore démarré).
    /// </summary>
    [ObservableProperty]
    public partial HotkeyRegistration? Status { get; private set; }

    /// <summary>Raccourci activé.</summary>
    [ObservableProperty]
    public partial bool IsEnabled { get; private set; }

    /// <summary>Modificateurs du raccourci retenu.</summary>
    [ObservableProperty]
    public partial HotkeyModifiers Modifiers { get; private set; }

    /// <summary>Touche virtuelle du raccourci retenu.</summary>
    [ObservableProperty]
    public partial int Key { get; private set; }

    /// <summary>
    /// True quand le dernier essai a été refusé parce que l'autre raccourci de l'app (<see cref="Link"/>) utilise déjà
    /// la combinaison, ou quand les préférences donnent aux deux la même combinaison (celui du presse-papiers cède) ;
    /// <see cref="Status"/> vaut alors <see cref="HotkeyRegistration.Conflict"/>.
    /// </summary>
    [ObservableProperty]
    public partial bool IsSiblingConflict { get; private set; }

    /// <summary>Emplacement du raccourci (identifiant RegisterHotKey, lecture des préférences).</summary>
    public HotkeySlot Slot => _slot;

    /// <summary>Modificateurs par défaut de l'emplacement (Ctrl+Alt).</summary>
    public HotkeyModifiers DefaultModifiers => _default.Modifiers;

    /// <summary>Touche par défaut de l'emplacement (X pour le mode compact, C pour le presse-papiers).</summary>
    public int DefaultKey => _default.Key;

    /// <summary>True quand le raccourci est enregistré auprès du système.</summary>
    public bool IsActive => _registered;

    /// <summary>
    /// Relie les deux raccourcis de l'app : chacun refuse la combinaison retenue par l'autre (même désactivé), avec
    /// <see cref="IsSiblingConflict"/>. Un seul lien par contrôleur ; relier à nouveau remplace l'ancien.
    /// </summary>
    public static void Link(HotkeyController first, HotkeyController second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (ReferenceEquals(first, second)) throw new ArgumentException("A shortcut cannot be linked to itself.", nameof(second));
        first._sibling = second;
        second._sibling = first;
    }

    /// <summary>True quand l'autre raccourci relié retient déjà <paramref name="modifiers"/> + <paramref name="key"/>.</summary>
    public bool IsUsedBySibling(HotkeyModifiers modifiers, int key) =>
        _sibling is { _disposed: false } sibling && sibling.Modifiers == modifiers && sibling.Key == key;

    /// <summary>True pendant l'enregistrement d'un nouveau raccourci (voir <see cref="Suspend"/>).</summary>
    public bool IsSuspended => _suspended;

    /// <summary>Enregistre le raccourci des préférences s'il est activé (une fois la fenêtre de messages créée). Idempotent.</summary>
    public void Start()
    {
        if (_disposed || _started) return;
        _started = true;
        Apply();
    }

    /// <summary>
    /// Essaie <paramref name="modifiers"/> + <paramref name="key"/>. Invalide : false, rien ne change.
    /// Désactivé ou pas démarré : retenu sans enregistrement (true). Sinon enregistré ; en cas d'échec
    /// (<see cref="Status"/> = Conflict ou Failed), l'ancien raccourci est restauré et false est renvoyé.
    /// N'écrit pas les préférences.
    /// </summary>
    public bool TrySetHotkey(HotkeyModifiers modifiers, int key)
    {
        if (_disposed || !SettingsViewModel.IsValidHotkey(modifiers, key)) return false;
        if (IsUsedBySibling(modifiers, key) && !(modifiers == Modifiers && key == Key))
        {
            // Combinaison retenue par l'autre raccourci de l'app : refusée même s'il est désactivé.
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
        if (_registered && modifiers == Modifiers && key == Key) return true;

        if (_suspended)
        {
            // Suspendu : la combinaison est seulement essayée (conflit détecté), puis libérée jusqu'à Resume.
            var probe = _hotkey.Register(_slot.Id, modifiers, key);
            Status = probe;
            if (probe != HotkeyRegistration.Registered) return false;
            _hotkey.Unregister(_slot.Id);
            Modifiers = modifiers;
            Key = key;
            return true;
        }

        var result = _hotkey.Register(_slot.Id, modifiers, key);
        if (result == HotkeyRegistration.Registered)
        {
            _registered = true;
            Modifiers = modifiers;
            Key = key;
            Status = result;
            RefreshSibling();
            return true;
        }

        // Combinaison refusée : l'ancienne reste en place (ré-enregistrée si elle l'était).
        _registered = _registered && _hotkey.Register(_slot.Id, Modifiers, Key) == HotkeyRegistration.Registered;
        Status = result;
        return false;
    }

    /// <summary>Rétablit le raccourci par défaut de l'emplacement : Ctrl+Alt+X (mode compact), Ctrl+Alt+C (presse-papiers).</summary>
    public bool ResetToDefault() =>
        TrySetHotkey(_default.Modifiers, _default.Key);

    /// <summary>Active (enregistre) ou désactive (retire) le raccourci, sans écrire les préférences.</summary>
    public void SetEnabled(bool enabled)
    {
        if (_disposed || IsEnabled == enabled) return;
        IsEnabled = enabled;
        if (_started) Apply();
    }

    /// <summary>
    /// Libère temporairement le raccourci (enregistreur de raccourci à l'écoute : la combinaison actuelle doit lui
    /// parvenir), sans changer <see cref="IsEnabled"/>, <see cref="Status"/> ni les préférences. Voir <see cref="Resume"/>.
    /// </summary>
    public void Suspend()
    {
        if (_disposed || _suspended) return;
        _suspended = true;
        if (_registered) _hotkey.Unregister(_slot.Id);
        _registered = false;
    }

    /// <summary>Fin de <see cref="Suspend"/> : le raccourci retenu est de nouveau enregistré s'il est activé.</summary>
    public void Resume()
    {
        if (_disposed || !_suspended) return;
        _suspended = false;
        if (_started) Apply();
    }

    /// <summary>
    /// Revient au raccourci des préférences (ex. écriture du nouveau raccourci échouée après son enregistrement) ;
    /// sans effet s'il est déjà retenu. N'écrit pas les préférences.
    /// </summary>
    public void Resync()
    {
        if (_dispatcher.HasThreadAccess) Reload();
        else _dispatcher.Post(Reload);
    }

    /// <summary>Retire le raccourci (sortie).</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _preferences.Changed -= OnPreferencesChanged;
        _hotkey.Pressed -= OnHotkeyPressed;
        if (_registered) _hotkey.Unregister(_slot.Id);
        _registered = false;
        Status = null;
    }

    /// <summary>Enregistre ou retire selon <see cref="IsEnabled"/>, <see cref="Modifiers"/> et <see cref="Key"/>.</summary>
    private void Apply()
    {
        if (!IsEnabled)
        {
            if (_registered) _hotkey.Unregister(_slot.Id);
            _registered = false;
            Status = null;
            IsSiblingConflict = false;
            RefreshSibling();
            return;
        }
        if (_suspended) return; // réenregistré par Resume

        if (YieldsToSibling())
        {
            // Revue phase 7b : même combinaison que l'autre raccourci de l'app (préférences modifiées ailleurs) :
            // conflit explicite, sans laisser Windows répondre « Conflict » comme pour une autre application.
            if (_registered) _hotkey.Unregister(_slot.Id);
            _registered = false;
            IsSiblingConflict = true;
            Status = HotkeyRegistration.Conflict;
            return;
        }
        IsSiblingConflict = false;
        // L'autre raccourci tient cette combinaison mais doit nous la céder (id plus grand) : il la libère d'abord.
        if (_sibling is { _disposed: false, _registered: true } holder && holder.YieldsToSibling()) holder.Apply();

        var result = _hotkey.Register(_slot.Id, Modifiers, Key);
        _registered = result == HotkeyRegistration.Registered;
        Status = result;
        RefreshSibling();
    }

    /// <summary>
    /// True quand l'autre raccourci relié, activé, retient la même combinaison et passe en premier (id plus petit :
    /// le raccourci du mode compact garde sa combinaison, celui du presse-papiers est en conflit).
    /// </summary>
    private bool YieldsToSibling() =>
        _sibling is { _disposed: false, IsEnabled: true } sibling
        && sibling.Modifiers == Modifiers && sibling.Key == Key
        && sibling._slot.Id < _slot.Id;

    /// <summary>L'autre raccourci, en conflit avec celui-ci, est réessayé quand la combinaison ne les oppose plus.</summary>
    private void RefreshSibling()
    {
        if (_sibling is { _disposed: false, _started: true, IsSiblingConflict: true } sibling && !sibling.YieldsToSibling()) sibling.Apply();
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

    /// <summary>Préférences sans section de raccourci nulle (fichier incomplet) : sections par défaut à la place.</summary>
    private static AppPreferences Guarded(AppPreferences? preferences)
    {
        if (preferences is { Compact: not null, ClipboardHotkey: not null }) return preferences;
        return new AppPreferences
        {
            Compact = preferences?.Compact ?? new CompactPreferences(),
            ClipboardHotkey = preferences?.ClipboardHotkey ?? new ClipboardHotkeyPreferences(),
        };
    }

    /// <summary>Raccourci par défaut de l'emplacement (préférences neuves) ; Ctrl+Alt+X si l'emplacement n'en a pas de valide.</summary>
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

    /// <summary>Suit un changement des préférences (réglages, autre fenêtre) ; rien si le raccourci retenu est déjà le bon.</summary>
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
