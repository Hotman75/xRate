using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// "Start with Windows" part of the settings. The system state is the only source of truth
/// (nothing in preferences.json): reread at construction and each time the panel opens (<see cref="RefreshStartupAsync"/>).
/// <list type="table">
/// <item>Disabled / Enabled: editable switch, no text (except the "Keep in tray" hint).</item>
/// <item>DisabledByUser: off, locked, "Turned off in Windows settings" + ms-settings:startupapps link.</item>
/// <item>DisabledByPolicy / EnabledByPolicy: locked, "Managed by your organization".</item>
/// <item>Unavailable (demo, no identity, no registration): setting hidden.</item>
/// </list>
/// Activation refused: the switch goes back to the real state. "Keep in tray" off while startup is
/// on: hint in the status line, no setting changed in place of the user.
/// </summary>
public sealed partial class SettingsViewModel
{
    private IStartupRegistration? _startup;
    private int _startupVersion;

    /// <summary>System state of start with Windows (<see cref="StartupState.Unavailable"/> without registration).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStartupAvailable), nameof(IsStartupToggleEnabled), nameof(ShowStartupSettingsLink))]
    public partial StartupState StartupState { get; private set; }

    /// <summary>"Start with Windows" switch (on = Enabled or EnabledByPolicy).</summary>
    [ObservableProperty]
    public partial bool StartWithWindows { get; set; }

    /// <summary>Status line under the switch; empty: hidden.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStartupStatus))]
    public partial string StartupStatusText { get; private set; } = string.Empty;

    /// <summary>Setting displayed (registration present and state read).</summary>
    public bool IsStartupAvailable => StartupState != StartupState.Unavailable;

    /// <summary>Editable switch (Disabled, Enabled); otherwise locked by Windows or a policy.</summary>
    public bool IsStartupToggleEnabled => StartupState is StartupState.Disabled or StartupState.Enabled;

    /// <summary>"Open Windows settings" link (ms-settings:startupapps): only after a deactivation in Windows.</summary>
    public bool ShowStartupSettingsLink => StartupState == StartupState.DisabledByUser;

    /// <summary>Status line not empty.</summary>
    public bool HasStartupStatus => StartupStatusText.Length > 0;

    /// <summary>"Start with Windows" (header and accessible name of the switch).</summary>
    public string StartWithWindowsLabel => _texts.StartWithWindows;

    /// <summary>"Open Windows settings" (link to ms-settings:startupapps).</summary>
    public string OpenWindowsSettingsLabel => _texts.OpenWindowsSettings;

    /// <summary>Last startup operation started (tests).</summary>
    internal Task LastStartupOperation { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Rereads the system state (each time the panel opens: the user may have changed it in Windows). Without registration:
    /// nothing (setting hidden).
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

    /// <summary>Runs <paramref name="operation"/> then applies the returned state, unless a more recent operation followed.</summary>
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
            // Contract: does not throw; to be safe, the real state is reread (unavailable if it still fails).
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

    /// <summary>Copies the system state into the switch (without starting an operation again) and the status line.</summary>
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

    /// <summary>Status text: lock (Windows, policy) or "Keep in tray" hint when startup is on.</summary>
    private void UpdateStartupTexts()
    {
        // Called from OnStayInTrayChanged, possibly before the constructor ends.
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
