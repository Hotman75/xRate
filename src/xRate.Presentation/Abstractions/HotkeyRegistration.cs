namespace xRate.Presentation.Abstractions;

/// <summary>Result of registering a global hotkey.</summary>
public enum HotkeyRegistration
{
    /// <summary>Hotkey registered.</summary>
    Registered,

    /// <summary>Combination already taken by another application (Win32 ERROR_HOTKEY_ALREADY_REGISTERED, 1409).</summary>
    Conflict,

    /// <summary>Failed for another reason.</summary>
    Failed
}
