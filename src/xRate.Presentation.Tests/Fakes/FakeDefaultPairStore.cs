using xRate.Core.Currencies;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Paire par défaut en mémoire (settings.json simulé) : lectures et écritures comptées, échec d'écriture simulable.</summary>
internal sealed class FakeDefaultPairStore : IDefaultPairStore
{
    /// <summary>Paire « sur le disque » (EUR → USD, comme un settings.json absent).</summary>
    public DefaultPair Stored { get; set; } = new(CurrencyCode.Parse("EUR"), CurrencyCode.Parse("USD"));

    public int LoadCount { get; private set; }

    /// <summary>Paires reçues par <see cref="SaveAsync"/>.</summary>
    public List<DefaultPair> Saved { get; } = [];

    /// <summary>Exception levée par <see cref="SaveAsync"/> ; null = succès.</summary>
    public Exception? SaveFailure { get; set; }

    public DefaultPair Load()
    {
        LoadCount++;
        return Stored;
    }

    public Task SaveAsync(DefaultPair pair)
    {
        if (SaveFailure is { } failure) return Task.FromException(failure);
        Saved.Add(pair);
        Stored = pair;
        return Task.CompletedTask;
    }
}
