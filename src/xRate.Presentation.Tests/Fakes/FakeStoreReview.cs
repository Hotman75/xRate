using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Test rating prompt: counts the calls.</summary>
internal sealed class FakeStoreReview : IStoreReview
{
    public int RequestCount { get; private set; }

    /// <summary>Exception thrown by <see cref="RequestAsync"/> (Store unavailable); null = success.</summary>
    public Exception? Failure { get; set; }

    public Task<bool> RequestAsync()
    {
        RequestCount++;
        return Failure is { } failure ? Task.FromException<bool>(failure) : Task.FromResult(true);
    }
}
