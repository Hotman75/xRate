using System.Threading;
using System.Threading.Tasks;
using xRate.Core.Currencies;
using xRate.Presentation.Abstractions;

namespace xRate.App.Services;

/// <summary>
/// <see cref="IDefaultPairStore"/> en mémoire pour le mode démo : même contrat que <see cref="DefaultPairStore"/>
/// (EUR → USD par défaut), mais settings.json n'est ni lu ni écrit.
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
