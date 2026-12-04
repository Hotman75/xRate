using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Hotkeys;
using xRate.Presentation.Text;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Page des réglages : courbes (mini-courbes, graphe d'historique), thème, accent Windows,
/// zone de notification et raccourci global du mode compact ; phase 7b : raccourci du presse-papiers
/// (<c>SettingsViewModel.Clipboard.cs</c>) et « Keep conversion history ».
/// Chaque modification est écrite immédiatement via le délégué d'écriture des préférences ;
/// un changement venu d'ailleurs (autre fenêtre, fichier) est relu sans réécriture.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    /// <summary>Plus petit code de touche virtuelle accepté pour le raccourci.</summary>
    internal const int MinHotkeyKey = 0x08;

    /// <summary>Plus grand code de touche virtuelle accepté pour le raccourci.</summary>
    internal const int MaxHotkeyKey = 0xFE;

    /// <summary>Modificateurs par défaut : Ctrl+Alt.</summary>
    public const HotkeyModifiers DefaultHotkeyModifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt;

    /// <summary>Touche par défaut : X (VK_X).</summary>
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

    /// <param name="preferences">Lecture des préférences et notification des changements.</param>
    /// <param name="updatePreferences">Seul point d'écriture des préférences (PreferencesUpdater.UpdateAsync côté app).</param>
    /// <param name="dispatcher">Thread UI (les changements de préférences peuvent arriver d'ailleurs).</param>
    public SettingsViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher)
        : this(preferences, updatePreferences, dispatcher, EnglishAppTexts.Instance, hotkeys: null)
    {
    }

    /// <param name="preferences">Lecture des préférences et notification des changements.</param>
    /// <param name="updatePreferences">Seul point d'écriture des préférences (PreferencesUpdater.UpdateAsync côté app).</param>
    /// <param name="dispatcher">Thread UI (les changements de préférences peuvent arriver d'ailleurs).</param>
    /// <param name="texts">Textes (raccourci « Ctrl + Alt + X », état de l'enregistrement).</param>
    /// <param name="hotkeys">
    /// Enregistrement du raccourci (non possédé) : un nouveau raccourci y est essayé avant d'être écrit ;
    /// null (démo, tests) : écrit sans essai.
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

    /// <param name="preferences">Lecture des préférences et notification des changements.</param>
    /// <param name="updatePreferences">Seul point d'écriture des préférences (PreferencesUpdater.UpdateAsync côté app).</param>
    /// <param name="dispatcher">Thread UI (les changements de préférences peuvent arriver d'ailleurs).</param>
    /// <param name="texts">Textes (raccourcis « Ctrl + Alt + X », état de l'enregistrement).</param>
    /// <param name="hotkeys">Raccourci du mode compact (non possédé) ; null : écrit sans essai.</param>
    /// <param name="clipboardHotkeys">
    /// Phase 7b : raccourci « Convert clipboard shortcut » (<see cref="HotkeySlot.Clipboard"/>, non possédé) ;
    /// null (démo, tests) : écrit sans essai.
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

    /// <param name="preferences">Lecture des préférences et notification des changements.</param>
    /// <param name="updatePreferences">Seul point d'écriture des préférences (PreferencesUpdater.UpdateAsync côté app).</param>
    /// <param name="dispatcher">Thread UI (les changements de préférences peuvent arriver d'ailleurs).</param>
    /// <param name="texts">Textes (raccourcis « Ctrl + Alt + X », état de l'enregistrement, démarrage avec Windows).</param>
    /// <param name="hotkeys">Raccourci du mode compact (non possédé) ; null : écrit sans essai.</param>
    /// <param name="clipboardHotkeys">Phase 7b : raccourci du presse-papiers (non possédé) ; null : écrit sans essai.</param>
    /// <param name="startup">
    /// Phase 11 : « Start with Windows » (<c>SettingsViewModel.Startup.cs</c>, non possédé) ; null (démo, sans identité
    /// de paquet, tests) : réglage masqué.
    /// </param>
    public SettingsViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        IAppTexts texts,
        HotkeyController? hotkeys,
        HotkeyController? clipboardHotkeys,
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

        LoadFrom(_preferences.Current);
        UpdateHotkeyTexts();
        UpdateClipboardHotkeyTexts();
        _preferences.Changed += OnPreferencesChanged;
        if (_hotkeys is not null) _hotkeys.PropertyChanged += OnHotkeysPropertyChanged;
        if (_clipboardHotkeys is not null) _clipboardHotkeys.PropertyChanged += OnClipboardHotkeysPropertyChanged;
        InitializeStartup(startup);
    }

    /// <summary>Thèmes proposés, dans l'ordre d'affichage.</summary>
    public static IReadOnlyList<AppTheme> Themes { get; } = [AppTheme.System, AppTheme.Light, AppTheme.Dark];

    /// <summary>« Show sparklines » : mini-courbes 7 jours des favorites.</summary>
    [ObservableProperty]
    public partial bool ShowSparklines { get; set; }

    /// <summary>« Show history chart » : carte du graphe d'historique.</summary>
    [ObservableProperty]
    public partial bool ShowHistoryChart { get; set; }

    /// <summary>Thème de l'application.</summary>
    [ObservableProperty]
    public partial AppTheme Theme { get; set; }

    /// <summary>Accent Windows au lieu du bleu de la marque.</summary>
    [ObservableProperty]
    public partial bool UseWindowsAccent { get; set; }

    /// <summary>Rester dans la zone de notification quand la fenêtre est fermée.</summary>
    [ObservableProperty]
    public partial bool StayInTray { get; set; }

    /// <summary>Raccourci global activé.</summary>
    [ObservableProperty]
    public partial bool HotkeyEnabled { get; set; }

    /// <summary>Modificateurs du raccourci (modifier via <see cref="TrySetHotkey"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDefaultHotkey))]
    public partial HotkeyModifiers HotkeyModifiers { get; private set; }

    /// <summary>Code de touche virtuelle du raccourci (modifier via <see cref="TrySetHotkey"/>).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDefaultHotkey))]
    public partial int HotkeyKey { get; private set; }

    /// <summary>Raccourci égal à Ctrl+Alt+X (bouton « Reset » désactivé).</summary>
    public bool IsDefaultHotkey => HotkeyModifiers == DefaultHotkeyModifiers && HotkeyKey == DefaultHotkeyKey;

    /// <summary>Raccourci affiché : « Ctrl + Alt + X ».</summary>
    [ObservableProperty]
    public partial string HotkeyText { get; private set; } = string.Empty;

    /// <summary>
    /// État du raccourci : « Off » quand il est désactivé, sinon selon l'enregistrement (« Shortcut active »,
    /// « Shortcut in use by another app », « Couldn't register shortcut ») ; vide sans contrôleur ou avant son démarrage.
    /// </summary>
    [ObservableProperty]
    public partial string HotkeyStatusText { get; private set; } = string.Empty;

    /// <summary>Dernier résultat d'enregistrement (<see cref="HotkeyController.Status"/>) ; null : off ou sans contrôleur.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHotkeyProblem))]
    public partial HotkeyRegistration? HotkeyStatus { get; private set; }

    /// <summary>True quand le dernier enregistrement a échoué (conflit ou autre) : état d'erreur de l'enregistreur.</summary>
    public bool HasHotkeyProblem => HotkeyStatus is HotkeyRegistration.Conflict or HotkeyRegistration.Failed;

    /// <summary>
    /// Raccourci valide : au moins un modificateur connu, une touche entre 0x08 et 0xFE qui n'est pas
    /// elle-même un modificateur (Shift, Ctrl, Alt, Windows).
    /// </summary>
    public static bool IsValidHotkey(HotkeyModifiers modifiers, int key) =>
        modifiers != HotkeyModifiers.None
        && (modifiers & ~AllModifiers) == 0
        && key is >= MinHotkeyKey and <= MaxHotkeyKey
        && !IsModifierKey(key);

    /// <summary>
    /// Enregistre un nouveau raccourci ; false (rien n'est changé) s'il est invalide ou, avec un contrôleur,
    /// si le système le refuse (conflit : l'ancien est restauré, <see cref="HotkeyStatusText"/> l'indique).
    /// </summary>
    public bool TrySetHotkey(HotkeyModifiers modifiers, int key)
    {
        if (!IsValidHotkey(modifiers, key)) return false;
        bool same = modifiers == HotkeyModifiers && key == HotkeyKey;
        // Same shortcut: nothing to do, unless the controller should hold it but does not (conflict at startup):
        // entering it again retries the registration.
        if (same && (_hotkeys is null || _hotkeys.IsActive || !_hotkeys.IsEnabled)) return true;
        if (_hotkeys is not null && !_hotkeys.TrySetHotkey(modifiers, key)) return false;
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

    /// <summary>Tâche de la dernière écriture lancée (tests, attente avant fermeture).</summary>
    internal Task LastWrite { get; private set; } = Task.CompletedTask;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _preferences.Changed -= OnPreferencesChanged;
        if (_hotkeys is not null) _hotkeys.PropertyChanged -= OnHotkeysPropertyChanged;
        if (_clipboardHotkeys is not null) _clipboardHotkeys.PropertyChanged -= OnClipboardHotkeysPropertyChanged;
    }

    /// <summary>
    /// Enregistreur de raccourci à l'écoute (true) ou non : le raccourci global est suspendu pendant l'écoute puis
    /// rétabli (<see cref="HotkeyController.Suspend"/>), sans écrire les préférences.
    /// </summary>
    public void SetHotkeyRecording(bool recording)
    {
        if (recording) _hotkeys?.Suspend();
        else _hotkeys?.Resume();
    }

    /// <summary>Rétablit le raccourci par défaut Ctrl+Alt+X.</summary>
    [RelayCommand]
    private void ResetHotkey() => TrySetHotkey(DefaultHotkeyModifiers, DefaultHotkeyKey);

    partial void OnShowSparklinesChanged(bool value) => WriteIfUser(p => p.ShowSparklines = value);

    partial void OnShowHistoryChartChanged(bool value) => WriteIfUser(p => p.ShowHistoryChart = value);

    partial void OnThemeChanged(AppTheme value) => WriteIfUser(p => p.Theme = value);

    partial void OnUseWindowsAccentChanged(bool value) => WriteIfUser(p => p.UseWindowsAccent = value);

    partial void OnStayInTrayChanged(bool value)
    {
        WriteIfUser(p => p.StayInTray = value);
        UpdateStartupTexts(); // phase 11: "Keep in tray" hint of the start with Windows status
    }

    partial void OnHotkeyEnabledChanged(bool value)
    {
        // Le contrôleur suit aussi les préférences ; appliqué tout de suite pour ne pas attendre l'écriture regroupée.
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

    /// <summary>Recalcule <see cref="HotkeyText"/>, <see cref="HotkeyStatus"/> et <see cref="HotkeyStatusText"/>.</summary>
    private void UpdateHotkeyTexts()
    {
        // Appelé depuis les partial On…Changed, éventuellement avant la fin du constructeur.
        if (_texts is null) return;
        HotkeyText = HotkeyTextFormatter.Format(HotkeyModifiers, HotkeyKey, _texts);
        HotkeyStatus = HotkeyEnabled ? _hotkeys?.Status : null;
        HotkeyStatusText = StatusTextOf(HotkeyEnabled, HotkeyStatus, _hotkeys?.IsSiblingConflict == true);
    }

    /// <summary>
    /// « Off », « Shortcut active », « Shortcut in use by another app », « Same shortcut as the other xRate shortcut »
    /// (<paramref name="siblingConflict"/>), « Couldn't register shortcut » ou vide.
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
            // Écriture impossible : on réaffiche les valeurs réellement enregistrées, et le raccourci global
            // revient à celui des préférences (le nouveau a pu être enregistré avant l'échec).
            Reload();
            _hotkeys?.Resync();
            _clipboardHotkeys?.Resync();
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

    /// <summary>Recopie <paramref name="p"/> dans les propriétés, sans déclencher d'écriture.</summary>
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
        }
        finally
        {
            _syncing = false;
        }
        // Valeurs réellement enregistrées (écriture échouée comprise) : le contrôleur s'y aligne.
        _hotkeys?.SetEnabled(HotkeyEnabled);
        _clipboardHotkeys?.SetEnabled(ClipboardHotkeyEnabled);
    }
}
