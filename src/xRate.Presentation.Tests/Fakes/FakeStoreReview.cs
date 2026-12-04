using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Demande de note de test : compte les appels.</summary>
internal sealed class FakeStoreReview : IStoreReview
{
    public int RequestCount { get; private set; }

    /// <summary>Exception levée par <see cref="RequestAsync"/> (Store indisponible) ; null = succès.</summary>
    public Exception? Failure { get; set; }

    public Task<bool> RequestAsync()
    {
        RequestCount++;
        return Failure is { } failure ? Task.FromException<bool>(failure) : Task.FromResult(true);
    }
}
