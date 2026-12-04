using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Background task recording registrations.</summary>
internal sealed class FakeBackgroundAlertTask : IBackgroundAlertTask
{
    public bool IsRegistered { get; private set; }

    /// <summary>Access returned by RegisterAsync.</summary>
    public BackgroundAccess Access { get; set; } = BackgroundAccess.Granted;

    public int RegisterCount { get; private set; }

    public int UnregisterCount { get; private set; }

    public Task<BackgroundAccess> RegisterAsync(CancellationToken ct)
    {
        RegisterCount++;
        IsRegistered = Access == BackgroundAccess.Granted;
        return Task.FromResult(Access);
    }

    public void Unregister()
    {
        UnregisterCount++;
        IsRegistered = false;
    }
}
