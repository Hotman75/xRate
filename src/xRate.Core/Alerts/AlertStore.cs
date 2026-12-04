using System.Text.Json;
using xRate.Core.Helpers;

namespace xRate.Core.Alerts;

/// <summary>
/// alerts.json store shared by the app and the background task.
/// <list type="bullet">
/// <item>Atomic writes (<see cref="AtomicFile"/>), source-generated JSON (<see cref="AlertsJsonContext"/>).</item>
/// <item>Tolerant reads: missing or unreadable file = empty list; corrupted file = empty list and the file is
/// renamed to <c>alerts.json.bak</c> (never overwritten in place; left in place, without backup, when built with
/// <c>backUpCorruptFile: false</c>, Command Palette extension); invalid or duplicate entries are skipped
/// and at most <see cref="AlertValidator.MaxAlerts"/> alerts are kept.</item>
/// <item><see cref="WithLockAsync{T}"/>: named mutex (<see cref="DefaultLockName"/>) around a
/// load-evaluate-save cycle. <see cref="LoadAsync"/> and <see cref="SaveAsync"/> do not take it themselves.</item>
/// </list>
/// </summary>
public sealed class AlertStore : IAlertStore
{
    /// <summary>Named mutex shared by every process of the package (same session).</summary>
    public const string DefaultLockName = @"Local\xRate.Alerts";

    /// <summary>Maximum wait for the lock before <see cref="TimeoutException"/>.</summary>
    public static readonly TimeSpan DefaultLockTimeout = TimeSpan.FromSeconds(10);

    private const string BackupExtension = ".bak";

    private readonly string _path;
    private readonly string _lockName;
    private readonly TimeSpan _lockTimeout;
    private readonly bool _backUpCorruptFile;

    public AlertStore() : this(PathHelper.GetAlertsPath())
    {
    }

    /// <summary>Explicit file, lock name and timeout (unit tests).</summary>
    /// <param name="backUpCorruptFile">
    /// False: a corrupted file is read as an empty list but left in place, never moved to <see cref="BackupPath"/>
    /// (Command Palette extension: the backup belongs to the app).
    /// </param>
    internal AlertStore(string path, string lockName = DefaultLockName, TimeSpan? lockTimeout = null, bool backUpCorruptFile = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentException.ThrowIfNullOrEmpty(lockName);

        _path = path;
        _lockName = lockName;
        _lockTimeout = lockTimeout ?? DefaultLockTimeout;
        _backUpCorruptFile = backUpCorruptFile;
    }

    /// <summary>Path of the backup of a corrupted file.</summary>
    internal string BackupPath => _path + BackupExtension;

    /// <summary>True when a corrupted file is moved to <see cref="BackupPath"/> (app); false for the extension.</summary>
    internal bool BacksUpCorruptFile => _backUpCorruptFile;

    public Task<IReadOnlyList<RateAlert>> LoadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (!AtomicFile.TryReadAllText(_path, out var json))
            return Task.FromResult<IReadOnlyList<RateAlert>>([]);

        AlertsFile? file;
        try
        {
            file = JsonSerializer.Deserialize(json, AlertsJsonContext.Default.AlertsFile);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
        {
            file = null;
        }

        if (file is null)
        {
            if (_backUpCorruptFile) BackupCorruptedFile();
            return Task.FromResult<IReadOnlyList<RateAlert>>([]);
        }

        return Task.FromResult(Sanitize(file.Alerts));
    }

    public async Task SaveAsync(IReadOnlyList<RateAlert> alerts, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(alerts);
        ct.ThrowIfCancellationRequested();

        var error = AlertValidator.ValidateList(alerts);
        if (error != AlertValidationError.None)
            throw new ArgumentException($"Invalid alerts: {error}.", nameof(alerts));

        var file = new AlertsFile { Alerts = alerts.Select(AlertValidator.Normalize).ToList() };
        string json = JsonSerializer.Serialize(file, AlertsJsonContext.Default.AlertsFile);

        string? directory = Path.GetDirectoryName(Path.GetFullPath(_path));
        if (directory != null) Directory.CreateDirectory(directory);

        if (await AtomicFile.WriteAllTextAsync(_path, json).ConfigureAwait(false) is null)
            throw new IOException($"Unable to write '{_path}'.");
    }

    public async Task<T> WithLockAsync<T>(Func<CancellationToken, Task<T>> action, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(action);

        using var _ = await NamedMutexLock.AcquireAsync(_lockName, _lockTimeout, ct).ConfigureAwait(false);
        return await action(ct).ConfigureAwait(false);
    }

    /// <summary>Keeps valid entries only, normalized, without duplicate ids, at most MaxAlerts.</summary>
    internal static IReadOnlyList<RateAlert> Sanitize(List<RateAlert>? loaded)
    {
        if (loaded is null) return [];

        var result = new List<RateAlert>(Math.Min(loaded.Count, AlertValidator.MaxAlerts));
        var ids = new HashSet<Guid>();
        foreach (var alert in loaded)
        {
            if (result.Count == AlertValidator.MaxAlerts) break;
            if (alert is null || AlertValidator.Validate(alert) != AlertValidationError.None) continue;
            if (!ids.Add(alert.Id)) continue;
            result.Add(AlertValidator.Normalize(alert));
        }
        return result;
    }

    /// <summary>Moves the corrupted file aside so the next save does not destroy it.</summary>
    private void BackupCorruptedFile()
    {
        try
        {
            File.Move(_path, BackupPath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"AlertStore: unable to back up '{_path}': {ex.Message}");
        }
    }
}
