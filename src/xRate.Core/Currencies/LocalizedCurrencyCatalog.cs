namespace xRate.Core.Currencies;

/// <summary>
/// Read-time view of a catalog with names in the interface language (docs/v2/PHASE8.md T10): every
/// <see cref="CurrencyInfo"/> read through it carries the localized <see cref="CurrencyInfo.Name"/> and, when it
/// differs, the catalog's English name in <see cref="CurrencyInfo.EnglishName"/> (still searchable). The inner catalog
/// and currencies.json are never changed. The localized list is rebuilt only when the inner list changes (refresh).
/// Thread-safe.
/// </summary>
public sealed class LocalizedCurrencyCatalog : ICurrencyCatalog
{
    private readonly ICurrencyCatalog _inner;
    private readonly ICurrencyNameLocalizer _localizer;
    private volatile Snapshot? _snapshot;

    /// <param name="inner">Catalog read (English names).</param>
    /// <param name="languageTag">Language of the interface texts ("fr-FR"); null or English: names unchanged.</param>
    /// <param name="localizer">Name source; null: <see cref="IcuCurrencyNameLocalizer.Shared"/>.</param>
    public LocalizedCurrencyCatalog(ICurrencyCatalog inner, string? languageTag, ICurrencyNameLocalizer? localizer = null)
    {
        ArgumentNullException.ThrowIfNull(inner);
        _inner = inner;
        LanguageTag = string.IsNullOrWhiteSpace(languageTag) ? null : languageTag.Trim();
        _localizer = localizer ?? IcuCurrencyNameLocalizer.Shared;
    }

    /// <summary>Catalog behind this view.</summary>
    public ICurrencyCatalog Inner => _inner;

    /// <summary>Language of the names; null = English (catalog names).</summary>
    public string? LanguageTag { get; }

    /// <inheritdoc />
    public IReadOnlyList<CurrencyInfo> All => Current().Currencies;

    /// <inheritdoc />
    public bool TryGet(string code, out CurrencyInfo info)
    {
        if (!_inner.TryGet(code, out var source))
        {
            info = null!;
            return false;
        }

        info = Current().ByCode.TryGetValue(source.Code.Value, out var entry) && ReferenceEquals(entry.Source, source)
            ? entry.Localized
            : Localize(source);
        return true;
    }

    /// <inheritdoc />
    public Task RefreshAsync(CancellationToken ct) => _inner.RefreshAsync(ct);

    private Snapshot Current()
    {
        var all = _inner.All;
        var snapshot = _snapshot;
        if (snapshot is not null && ReferenceEquals(snapshot.Source, all)) return snapshot;

        snapshot = new Snapshot(all, this);
        _snapshot = snapshot;
        return snapshot;
    }

    private CurrencyInfo Localize(CurrencyInfo source)
    {
        if (LanguageTag is null) return source;
        string name = _localizer.GetName(source, LanguageTag);
        return string.Equals(name, source.Name, StringComparison.Ordinal)
            ? source
            : source with { Name = name, EnglishName = source.EnglishName ?? source.Name };
    }

    /// <summary>Localized copy of one inner list, indexed by code.</summary>
    private sealed class Snapshot
    {
        public Snapshot(IReadOnlyList<CurrencyInfo> source, LocalizedCurrencyCatalog owner)
        {
            Source = source;
            var currencies = new CurrencyInfo[source.Count];
            var byCode = new Dictionary<string, (CurrencyInfo Source, CurrencyInfo Localized)>(source.Count, StringComparer.Ordinal);
            for (int i = 0; i < source.Count; i++)
            {
                var info = source[i];
                currencies[i] = owner.Localize(info);
                byCode.TryAdd(info.Code.Value, (info, currencies[i]));
            }
            Currencies = currencies;
            ByCode = byCode;
        }

        public IReadOnlyList<CurrencyInfo> Source { get; }

        public IReadOnlyList<CurrencyInfo> Currencies { get; }

        public Dictionary<string, (CurrencyInfo Source, CurrencyInfo Localized)> ByCode { get; }
    }
}
