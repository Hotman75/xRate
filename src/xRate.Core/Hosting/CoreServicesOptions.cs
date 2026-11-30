namespace xRate.Core.Hosting;

/// <summary>Options of <see cref="CoreServicesFactory.Create(CoreServicesOptions)"/>.</summary>
public sealed record CoreServicesOptions
{
    /// <summary>
    /// Demo mode (reproducible Store screenshots): frozen rates and clock (<see cref="Rates.DemoRateProvider"/>),
    /// no network for rates or history, the shared rates cache is never written. History, alerts and
    /// preferences go to a separate "demo" folder so the user's real files are never modified.
    /// </summary>
    public bool DemoMode { get; init; }

    /// <summary>
    /// Clock shared by the services; null = <see cref="TimeProvider.System"/>
    /// (<see cref="Rates.DemoRateProvider.Clock"/> in demo mode).
    /// </summary>
    public TimeProvider? TimeProvider { get; init; }
}
