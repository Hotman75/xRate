using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Annonceur de test : mémorise les annonces.</summary>
internal sealed class FakeAnnouncer : IAnnouncer
{
    public List<string> Messages { get; } = [];

    public string? Last => Messages.Count == 0 ? null : Messages[^1];

    public void Announce(string message)
    {
        if (!string.IsNullOrEmpty(message)) Messages.Add(message);
    }
}
