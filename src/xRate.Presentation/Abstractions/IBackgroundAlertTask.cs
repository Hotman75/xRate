namespace xRate.Presentation.Abstractions;

/// <summary>Hourly background alert check task (xRate.RateCheck), implemented by the app.</summary>
public interface IBackgroundAlertTask
{
    /// <summary>True when the task is currently registered.</summary>
    bool IsRegistered { get; }

    /// <summary>Registers the task (no-op when already registered); never throws.</summary>
    Task<BackgroundAccess> RegisterAsync(CancellationToken ct);

    /// <summary>Unregisters the task (no-op when not registered); never throws.</summary>
    void Unregister();
}
