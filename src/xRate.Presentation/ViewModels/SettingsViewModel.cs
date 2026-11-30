using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Page des réglages : courbes (mini-courbes, graphe d'historique), thème, accent Windows,
/// zone de notification et raccourci global du mode compact.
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
    private bool _syncing;
    private bool _disposed;

    /// <param name="preferences">Lecture des préférences et notification des changements.</param>
    /// <param name="updatePreferences">Seul point d'écriture des préférences (PreferencesUpdater.UpdateAsync côté app).</param>
    /// <param name="dispatcher">Thread UI (les changements de préférences peuvent arriver d'ailleurs).</param>
    public SettingsViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(updatePreferences);
        ArgumentNullException.ThrowIfNull(dispatcher);
        _preferences = preferences;
        _updatePreferences = updatePreferences;
        _dispatcher = dispatcher;

        LoadFrom(_preferences.Current);
        _preferences.Changed += OnPreferencesChanged;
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

    /// <summary>
    /// Raccourci valide : au moins un modificateur connu, une touche entre 0x08 et 0xFE qui n'est pas
    /// elle-même un modificateur (Shift, Ctrl, Alt, Windows).
    /// </summary>
    public static bool IsValidHotkey(HotkeyModifiers modifiers, int key) =>
        modifiers != HotkeyModifiers.None
        && (modifiers & ~AllModifiers) == 0
        && key is >= MinHotkeyKey and <= MaxHotkeyKey
        && !IsModifierKey(key);

    /// <summary>Enregistre un nouveau raccourci ; false (rien n'est changé) s'il est invalide.</summary>
    public bool TrySetHotkey(HotkeyModifiers modifiers, int key)
    {
        if (!IsValidHotkey(modifiers, key)) return false;
        if (modifiers == HotkeyModifiers && key == HotkeyKey) return true;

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
    }

    /// <summary>Rétablit le raccourci par défaut Ctrl+Alt+X.</summary>
    [RelayCommand]
    private void ResetHotkey() => TrySetHotkey(DefaultHotkeyModifiers, DefaultHotkeyKey);

    partial void OnShowSparklinesChanged(bool value) => WriteIfUser(p => p.ShowSparklines = value);

    partial void OnShowHistoryChartChanged(bool value) => WriteIfUser(p => p.ShowHistoryChart = value);

    partial void OnThemeChanged(AppTheme value) => WriteIfUser(p => p.Theme = value);

    partial void OnUseWindowsAccentChanged(bool value) => WriteIfUser(p => p.UseWindowsAccent = value);

    partial void OnStayInTrayChanged(bool value) => WriteIfUser(p => p.StayInTray = value);

    partial void OnHotkeyEnabledChanged(bool value) => WriteIfUser(p => p.Compact.HotkeyEnabled = value);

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
            // Écriture impossible : on réaffiche les valeurs réellement enregistrées.
            Reload();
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
        }
        finally
        {
            _syncing = false;
        }
    }
}
