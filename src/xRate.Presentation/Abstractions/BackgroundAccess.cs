namespace xRate.Presentation.Abstractions;

/// <summary>Outcome of the registration of the hourly background alert check.</summary>
public enum BackgroundAccess
{
    /// <summary>Registered: alerts are checked even while xRate is closed.</summary>
    Granted,

    /// <summary>Background activity refused (Windows settings or policy): alerts checked only while xRate is open.</summary>
    Denied,

    /// <summary>Background tasks not available (demo, unsupported system, registration error).</summary>
    Unavailable
}
