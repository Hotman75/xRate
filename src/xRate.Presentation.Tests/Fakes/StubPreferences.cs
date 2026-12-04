using xRate.Core.Settings;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>
/// In-memory preferences: <see cref="UpdateAsync"/> plays the role of the single write point
/// (mutate, raise <see cref="Changed"/>) and records the calls.
/// </summary>
internal sealed class StubPreferences : IPreferencesService
{
    /// <summary>
    /// Current preferences. Chart expanded: the chart tests were written with this default, which became "collapsed" for
    /// a new installation; the collapse tests set it themselves.
    /// </summary>
    public AppPreferences Current { get; private set; } = new() { IsChartExpanded = true };

    public event EventHandler? Changed;

    /// <summary>Number of writes received via <see cref="UpdateAsync"/>.</summary>
    public int UpdateCount { get; private set; }

    /// <summary>Exception thrown by <see cref="UpdateAsync"/> (write impossible); null = success.</summary>
    public Exception? UpdateFailure { get; set; }

    public Task SaveAsync(AppPreferences p, CancellationToken ct = default)
    {
        Current = p;
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    /// <summary>Write delegate to pass to the view models.</summary>
    public Task UpdateAsync(Action<AppPreferences> mutate)
    {
        UpdateCount++;
        if (UpdateFailure is { } failure) return Task.FromException(failure);
        mutate(Current);
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    /// <summary>Change coming from elsewhere (other window, file): mutates then raises <see cref="Changed"/>.</summary>
    public void ChangeExternally(Action<AppPreferences> mutate)
    {
        mutate(Current);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
