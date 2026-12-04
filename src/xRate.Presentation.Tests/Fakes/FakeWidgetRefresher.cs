using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Widget refresher counting the pushes.</summary>
internal sealed class FakeWidgetRefresher : IWidgetRefresher
{
    public int RefreshCount { get; private set; }

    public Exception? Failure { get; set; }

    public Task RefreshAllAsync(CancellationToken ct)
    {
        RefreshCount++;
        return Failure is { } failure ? Task.FromException(failure) : Task.CompletedTask;
    }
}
