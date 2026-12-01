using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Hotkeys;

/// <summary>
/// Raccourci global du mode compact : enregistre via <see cref="IGlobalHotkey"/> le raccourci des préférences
/// (<see cref="CompactPreferences"/>) et suit leurs changements. N'écrit jamais les préférences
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
    private bool _started;
    private bool _registered;
    private bool _suspended;
    private bool _disposed;

    /// <param name="hotkey">Enregistrement système du raccourci.</param>
    /// <param name="preferences">Préférences lues (raccourci, activation) et suivies.</param>
    /// <param name="dispatcher">Thread de la fenêtre (les changements de préférences peuvent arriver d'ailleurs).</param>
    public HotkeyController(IGlobalHotkey hotkey, IPreferencesService preferences, IUiDispatcher dispatcher)
    {
        _hotkey = hotkey ?? throw new ArgumentNullException(nameof(hotkey));
        _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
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

    /// <summary>True quand le raccourci est enregistré auprès du système.</summary>
    public bool IsActive => _registered;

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
            var probe = _hotkey.Register(HotkeyId, modifiers, key);
            Status = probe;
            if (probe != HotkeyRegistration.Registered) return false;
            _hotkey.Unregister(HotkeyId);
            Modifiers = modifiers;
            Key = key;
            return true;
        }

        var result = _hotkey.Register(HotkeyId, modifiers, key);
        if (result == HotkeyRegistration.Registered)
        {
            _registered = true;
            Modifiers = modifiers;
            Key = key;
            Status = result;
            return true;
        }

        // Combinaison refusée : l'ancienne reste en place (ré-enregistrée si elle l'était).
        _registered = _registered && _hotkey.Register(HotkeyId, Modifiers, Key) == HotkeyRegistration.Registered;
        Status = result;
        return false;
    }

    /// <summary>Rétablit Ctrl+Alt+X (<see cref="SettingsViewModel.DefaultHotkeyModifiers"/>, <see cref="SettingsViewModel.DefaultHotkeyKey"/>).</summary>
    public bool ResetToDefault() =>
        TrySetHotkey(SettingsViewModel.DefaultHotkeyModifiers, SettingsViewModel.DefaultHotkeyKey);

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
        if (_registered) _hotkey.Unregister(HotkeyId);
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
        if (_registered) _hotkey.Unregister(HotkeyId);
        _registered = false;
        Status = null;
    }

    /// <summary>Enregistre ou retire selon <see cref="IsEnabled"/>, <see cref="Modifiers"/> et <see cref="Key"/>.</summary>
    private void Apply()
    {
        if (!IsEnabled)
        {
            if (_registered) _hotkey.Unregister(HotkeyId);
            _registered = false;
            Status = null;
            return;
        }
        if (_suspended) return; // réenregistré par Resume

        var result = _hotkey.Register(HotkeyId, Modifiers, Key);
        _registered = result == HotkeyRegistration.Registered;
        Status = result;
    }

    private void ReadPreferences(out bool enabled, out HotkeyModifiers modifiers, out int key)
    {
        var compact = _preferences.Current.Compact ?? new CompactPreferences();
        enabled = compact.HotkeyEnabled;
        if (SettingsViewModel.IsValidHotkey(compact.HotkeyModifiers, compact.HotkeyKey))
        {
            modifiers = compact.HotkeyModifiers;
            key = compact.HotkeyKey;
        }
        else
        {
            modifiers = SettingsViewModel.DefaultHotkeyModifiers;
            key = SettingsViewModel.DefaultHotkeyKey;
        }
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
        if (_disposed || id != HotkeyId || !_registered) return;
        Pressed?.Invoke(this, EventArgs.Empty);
    }
}
