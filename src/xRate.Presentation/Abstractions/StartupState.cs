namespace xRate.Presentation.Abstractions;

/// <summary>
/// Phase 11: state of the "start with Windows" task (<c>windows.startupTask</c>, <see cref="Shell.StartupTaskId"/>), as
/// reported by Windows. The system state is the only source of truth: nothing is stored in preferences.json.
/// </summary>
public enum StartupState
{
    /// <summary>No startup task (demo, unpackaged app, unsupported system, error): the setting is hidden.</summary>
    Unavailable,

    /// <summary>Off (default after installation); the user may turn it on.</summary>
    Disabled,

    /// <summary>On; the user may turn it off.</summary>
    Enabled,

    /// <summary>Turned off by the user in Windows settings (Startup apps): only Windows settings can turn it on again.</summary>
    DisabledByUser,

    /// <summary>Off by a policy (organization): locked.</summary>
    DisabledByPolicy,

    /// <summary>On by a policy (organization): locked.</summary>
    EnabledByPolicy,
}
