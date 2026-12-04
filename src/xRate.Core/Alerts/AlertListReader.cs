using System.Text.Json;
using xRate.Core.Helpers;

namespace xRate.Core.Alerts;

/// <summary>
/// Reads alerts.json (written by the app's <see cref="AlertStore"/>) on every <see cref="Read"/>, with the same
/// validation (<see cref="AlertStore.Sanitize"/>). A corrupted file reads as empty and is left as is (the app backs it up
/// itself on its next load). No lock taken: AtomicFile writes are atomic, a read sees the old or the new file.
/// </summary>
public sealed class AlertListReader : IAlertListReader
{
    private readonly string _path;

    /// <param name="path">Path of alerts.json.</param>
    public AlertListReader(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _path = path;
    }

    public IReadOnlyList<RateAlert> Read()
    {
        try
        {
            if (!AtomicFile.TryReadAllText(_path, out var json)) return [];
            AlertsFile? file = JsonSerializer.Deserialize(json, AlertsJsonContext.Default.AlertsFile);
            return file is null ? [] : AlertStore.Sanitize(file.Alerts);
        }
#pragma warning disable CA1031 // Read-only view: any failure reads as no alert.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"AlertListReader: '{_path}' unreadable: {ex.Message}");
            return [];
        }
    }
}
