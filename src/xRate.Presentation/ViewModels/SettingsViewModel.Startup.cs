using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Phase 11 des réglages (PHASE11.md §3.5) : « Start with Windows ». L'état système est la seule source de vérité
/// (rien dans preferences.json) : relu à la construction et à chaque ouverture du panneau (<see cref="RefreshStartupAsync"/>).
/// <list type="table">
/// <item>Disabled / Enabled : interrupteur modifiable, pas de texte (sauf le conseil « Keep in tray »).</item>
/// <item>DisabledByUser : désactivé, verrouillé, « Turned off in Windows settings » + lien ms-settings:startupapps.</item>
/// <item>DisabledByPolicy / EnabledByPolicy : verrouillé, « Managed by your organization ».</item>
/// <item>Unavailable (démo, sans identité, sans registre) : réglage masqué.</item>
/// </list>
/// Activation refusée : l'interrupteur revient à l'état réel. « Keep in tray » désactivé alors que le démarrage est
/// actif : conseil dans la ligne d'état, aucun réglage changé à la place de l'utilisateur.
/// </summary>
public sealed partial class SettingsViewModel
{
    private IStartupRegistration? _startup;
    private int _startupVersion;

    /// <summary>État système du démarrage avec Windows (<see cref="StartupState.Unavailable"/> sans registre).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStartupAvailable), nameof(IsStartupToggleEnabled), nameof(ShowStartupSettingsLink))]
    public partial StartupState StartupState { get; private set; }

    /// <summary>Interrupteur « Start with Windows » (activé = Enabled ou EnabledByPolicy).</summary>
    [ObservableProperty]
    public partial bool StartWithWindows { get; set; }

    /// <summary>Ligne d'état sous l'interrupteur ; vide : masquée.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStartupStatus))]
    public partial string StartupStatusText { get; private set; } = string.Empty;

    /// <summary>Réglage affiché (registre présent et état lu).</summary>
    public bool IsStartupAvailable => StartupState != StartupState.Unavailable;

    /// <summary>Interrupteur modifiable (Disabled, Enabled) ; verrouillé par Windows ou une stratégie sinon.</summary>
    public bool IsStartupToggleEnabled => StartupState is StartupState.Disabled or StartupState.Enabled;

    /// <summary>Lien « Open Windows settings » (ms-settings:startupapps) : seulement après une désactivation dans Windows.</summary>
    public bool ShowStartupSettingsLink => StartupState == StartupState.DisabledByUser;

    /// <summary>Ligne d'état non vide.</summary>
    public bool HasStartupStatus => StartupStatusText.Length > 0;

    /// <summary>« Start with Windows » (en-tête et nom accessible de l'interrupteur).</summary>
    public string StartWithWindowsLabel => _texts.StartWithWindows;

    /// <summary>« Open Windows settings » (lien vers ms-settings:startupapps).</summary>
    public string OpenWindowsSettingsLabel => _texts.OpenWindowsSettings;

    /// <summary>Dernière opération de démarrage lancée (tests).</summary>
    internal Task LastStartupOperation { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Relit l'état système (à chaque ouverture du panneau : l'utilisateur a pu le changer dans Windows). Sans registre :
    /// rien (réglage masqué).
    /// </summary>
    public Task RefreshStartupAsync()
    {
        if (_startup is null || _disposed) return Task.CompletedTask;
        return LastStartupOperation = RunStartupAsync(static s => s.GetStateAsync());
    }

    private void InitializeStartup(IStartupRegistration? startup)
    {
        _startup = startup;
        UpdateStartupTexts();
        _ = RefreshStartupAsync();
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (_syncing || _startup is null || _disposed) return;
        LastStartupOperation = value
            ? RunStartupAsync(static s => s.RequestEnableAsync())
            : RunStartupAsync(static s => s.DisableAsync());
    }

    /// <summary>Lance <paramref name="operation"/> puis applique l'état rendu, sauf si une opération plus récente a suivi.</summary>
    private async Task RunStartupAsync(Func<IStartupRegistration, Task<StartupState>> operation)
    {
        var startup = _startup!;
        int version = ++_startupVersion;
        StartupState state;
        try
        {
            state = await operation(startup);
        }
        catch (Exception)
        {
            // Contrat : ne lève pas ; par prudence, l'état réel est relu (indisponible s'il échoue encore).
            try
            {
                state = await startup.GetStateAsync();
            }
            catch (Exception)
            {
                state = StartupState.Unavailable;
            }
        }
        if (_disposed || version != _startupVersion) return;
        ApplyStartupState(state);
    }

    /// <summary>Recopie l'état système dans l'interrupteur (sans relancer d'opération) et la ligne d'état.</summary>
    private void ApplyStartupState(StartupState state)
    {
        bool syncing = _syncing;
        _syncing = true;
        try
        {
            StartupState = Enum.IsDefined(state) ? state : StartupState.Unavailable;
            StartWithWindows = StartupState is StartupState.Enabled or StartupState.EnabledByPolicy;
        }
        finally
        {
            _syncing = syncing;
        }
        UpdateStartupTexts();
    }

    /// <summary>Texte d'état : verrou (Windows, stratégie) ou conseil « Keep in tray » quand le démarrage est actif.</summary>
    private void UpdateStartupTexts()
    {
        // Appelé depuis OnStayInTrayChanged, éventuellement avant la fin du constructeur.
        if (_texts is null) return;
        StartupStatusText = StartupState switch
        {
            StartupState.DisabledByUser => _texts.StartupDisabledByUser,
            StartupState.DisabledByPolicy or StartupState.EnabledByPolicy => _texts.StartupManagedByPolicy,
            StartupState.Enabled when !StayInTray => _texts.StartupStayInTrayHint,
            _ => string.Empty,
        };
    }
}
