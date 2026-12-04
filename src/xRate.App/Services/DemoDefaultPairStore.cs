using System.Threading;
using System.Threading.Tasks;
using xRate.Core.Currencies;
using xRate.Presentation.Abstractions;

namespace xRate.App.Services;

/// <summary>
/// In-memory <see cref="IDefaultPairStore"/> for demo mode: same contract as <see cref="DefaultPairStore"/>
/// (EUR → USD by default), but settings.json is neither read nor written.
/// </summary>
public sealed class DemoDefaultPairStore : IDefaultPairStore
{
    private readonly Lock _gate = new();
    private DefaultPair _pair;

    public DemoDefaultPairStore()
        : this(new DefaultPair(CurrencyCode.Parse("EUR"), CurrencyCode.Parse("USD")))
    {
    }

    public DemoDefaultPairStore(DefaultPair initial)
    {
        _pair = initial;
    }

    public DefaultPair Load()
    {
        lock (_gate) return _pair;
    }

    public Task SaveAsync(DefaultPair pair)
    {
        lock (_gate) _pair = pair;
        return Task.CompletedTask;
    }
}
