namespace xRate.Core.Models;

/// <summary>Outcome of the last attempt to reach the rates API.</summary>
public enum SyncStatus
{
    /// <summary>Last attempt succeeded (or nothing has failed yet).</summary>
    Ok,

    /// <summary>No internet connection: no request was sent.</summary>
    Offline,

    /// <summary>HTTP error, timeout or unusable response.</summary>
    Error
}
