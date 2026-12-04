namespace xRate.Presentation.Abstractions;

/// <summary><see cref="IBackgroundAlertTask"/> that never registers anything (demo mode, tests).</summary>
public sealed class NullBackgroundAlertTask : IBackgroundAlertTask
{
    public static NullBackgroundAlertTask Instance { get; } = new();

    public bool IsRegistered => false;

    public Task<BackgroundAccess> RegisterAsync(CancellationToken ct) => Task.FromResult(BackgroundAccess.Unavailable);

    public void Unregister()
    {
    }
}
