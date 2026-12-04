namespace xRate.Core.Alerts;

/// <summary>
/// Read-only access to the rate alerts for the Command Palette extension. Re-reads its source on every call.
/// Unlike <see cref="IAlertStore.LoadAsync"/>, never moves a corrupted alerts.json aside (no .bak), never writes, never throws.
/// </summary>
public interface IAlertListReader
{
    /// <summary>Valid alerts as of now, in their order; empty when the file is missing, unreadable or corrupted.</summary>
    IReadOnlyList<RateAlert> Read();
}
