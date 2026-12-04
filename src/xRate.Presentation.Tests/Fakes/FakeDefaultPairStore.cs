using xRate.Core.Currencies;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>In-memory default pair (simulated settings.json): reads and writes counted, write failure can be simulated.</summary>
internal sealed class FakeDefaultPairStore : IDefaultPairStore
{
    /// <summary>Pair "on disk" (EUR -> USD, like a missing settings.json).</summary>
    public DefaultPair Stored { get; set; } = new(CurrencyCode.Parse("EUR"), CurrencyCode.Parse("USD"));

    public int LoadCount { get; private set; }

    /// <summary>Pairs received by <see cref="SaveAsync"/>.</summary>
    public List<DefaultPair> Saved { get; } = [];

    /// <summary>Exception thrown by <see cref="SaveAsync"/>; null = success.</summary>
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
