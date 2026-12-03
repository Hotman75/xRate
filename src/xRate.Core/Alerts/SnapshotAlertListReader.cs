namespace xRate.Core.Alerts;

/// <summary>Alerts of an in-memory <see cref="IAlertStore"/> (demo <c>--samples</c>): nothing read from the user's files.</summary>
public sealed class SnapshotAlertListReader : IAlertListReader
{
    private readonly IAlertStore _store;

    public SnapshotAlertListReader(IAlertStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    public IReadOnlyList<RateAlert> Read()
    {
        try
        {
            return _store.LoadAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
#pragma warning disable CA1031 // Read-only view: any failure reads as no alert.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"SnapshotAlertListReader: {ex.Message}");
            return [];
        }
    }
}
