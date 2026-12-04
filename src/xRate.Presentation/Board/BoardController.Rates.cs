using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Parsing;
using xRate.Core.Rates.Adjustments;

namespace xRate.Presentation.Board;

/// <summary>
/// Phase 7b : taux du tableau (docs/v2/PHASE7B.md §2.1, §2.2, §2.7).
/// <list type="bullet">
/// <item>Taux de marché : courants (cache partagé), ou datés (<see cref="DatedRatesSession"/>, jamais le taux du jour).</item>
/// <item>Frais et taux personnalisés appliqués par <see cref="RateAdjuster.Wrap"/> aux montants des lignes, donc aussi à
/// l'édition inverse (montant de ligne / taux) ; ni aux courbes ni à la variation 7 j. En mode daté, les taux personnalisés
/// sont ignorés (seul le taux de marché daté compte), les frais restent.</item>
/// <item>Total d'une requête multi-devises en devise source, aux taux de marché (sans frais : ils s'appliquent aux lignes).</item>
/// </list>
/// </summary>
public sealed partial class BoardController
{
    /// <summary>Taux des lignes (marché ajusté), pour l'édition d'une ligne.</summary>
    private Func<string, string, double?> CreateRateLookup() => Adjust(CreateMarketLookup());

    private Func<string, string, double?> Adjust(Func<string, string, double?> market) =>
        _adjustment.ForDate(_asOf) is { IsNone: false } adjustment ? RateAdjuster.Wrap(market, adjustment) : market;

    /// <summary>
    /// Taux de marché de la source vers les devises utiles (favorites et devises de la requête) : courants, ou ceux de
    /// la date demandée. Une date invalide (future, trop ancienne) n'a aucun taux.
    /// </summary>
    private Func<string, string, double?> CreateMarketLookup()
    {
        var quotes = NeededQuotes();
        if (_asOf is not null)
        {
            if (_dated.Date is null) return static (_, _) => null;
            _dated.Ensure(_source, quotes);
            return _dated.Lookup(_source);
        }

        string source = _source.Value;
        var codes = new string[quotes.Count];
        for (int i = 0; i < codes.Length; i++) codes[i] = quotes[i].Value;
        var rates = _rates.GetCachedRates(source, codes);

        return (from, to) =>
            string.Equals(from, source, StringComparison.OrdinalIgnoreCase) && rates.TryGetValue(to, out double rate) ? rate : null;
    }

    /// <summary>
    /// Rows (temporary currencies, then favorites), puis devises des termes de la requête multi-devises (sans la source
    /// ni doublon).
    /// </summary>
    private List<CurrencyCode> NeededQuotes()
    {
        var quotes = new List<CurrencyCode>(_temporaries.Count + _favorites.Count + 2);
        foreach (var temporary in _temporaries.Items) quotes.Add(temporary.Code);
        foreach (var favorite in _favorites) quotes.Add(favorite.Code);
        if (_query is not null)
        {
            foreach (var term in _query.Terms)
            {
                if (term.Currency is { IsEmpty: false } code && code != _source && !quotes.Contains(code)) quotes.Add(code);
            }
        }
        return quotes;
    }

    /// <summary>
    /// Total de la requête multi-devises en devise source (taux X → source = 1 / taux source → X) : fixe le montant
    /// source et rend le résumé. Taux manquant (chargement) : pas de montant, pas de résumé.
    /// </summary>
    private BoardQuerySummary? ComputeQueryTotal(Func<string, string, double?> market)
    {
        var query = _query!;
        string source = _source.Value;
        Func<string, string, double?> toSource = (from, to) =>
            string.Equals(to, source, StringComparison.OrdinalIgnoreCase) && market(source, from) is { } r && r > 0 ? 1 / r : null;

        var evaluation = QueryEvaluator.Evaluate(query with { Target = _source }, toSource, _source, _source);
        if (!evaluation.IsSuccess)
        {
            _sourceAmount = null;
            return null;
        }
        if (!AmountLimits.IsWithinLimit(evaluation.Amount))
        {
            _sourceAmount = null;
            _errorKind = BoardInputError.AmountTooHigh;
            _error = _options.AmountTooHighText;
            return null;
        }

        _sourceAmount = evaluation.Amount;
        _errorKind = BoardInputError.None;
        _error = null;
        CurrencyCode? target = query.Target is { } t && t != _source ? t : null;
        return new BoardQuerySummary(query.Terms, evaluation.Amount, _source, target);
    }

    /// <summary>Frais (« Fee 2.5% ») et date passée : chargement, date effective (taux d'un jour antérieur), erreur.</summary>
    private BoardRateContext ComputeContext()
    {
        double? fee = _adjustment.FeePercent != 0 ? _adjustment.FeePercent : null;
        if (_asOf is not { } date) return fee is null ? BoardRateContext.None : new BoardRateContext(fee, null, null, false, null);

        if (_dated.Date is null)
        {
            string error = date > Today() ? _options.DateInFutureText : _options.NoRatesBeforeText;
            return new BoardRateContext(fee, date, null, false, error);
        }

        bool loading = false;
        CurrencyCode? missing = null;
        DateOnly? effective = null;
        foreach (var quote in OrderedForContext())
        {
            switch (_dated.StateOf(_source, quote))
            {
                case DatedEntryState.Loading:
                    loading = true;
                    break;
                case DatedEntryState.Missing:
                    missing ??= quote;
                    break;
                default:
                    if (effective is null && _dated.RateOf(_source, quote) is { IsEarlier: true } rate) effective = rate.Effective;
                    break;
            }
        }

        string? datedError = missing is { } code
            ? (_options.NoRateForOnText ?? BoardControllerOptions.DefaultNoRateForOn)(code.Value, (_options.FormatDate ?? BoardControllerOptions.DefaultFormatDate)(date))
            : null;
        return new BoardRateContext(fee, date, effective, loading, datedError);
    }

    /// <summary>Devise sélectionnée d'abord (son erreur et sa date effective priment), puis les autres devises utiles.</summary>
    private List<CurrencyCode> OrderedForContext()
    {
        var quotes = NeededQuotes();
        if (_selected is { } selected && quotes.Remove(selected)) quotes.Insert(0, selected);
        return quotes;
    }

    /// <summary>
    /// Change la date demandée (aujourd'hui = taux courants) ; seule une date du 4 janvier 1999 à hier est chargée.
    /// False si elle est inchangée.
    /// </summary>
    private bool SetAsOfCore(DateOnly? date)
    {
        DateOnly today = Today();
        if (date == today) date = null;
        if (_asOf == date) return false;

        _asOf = date;
        bool loadable = date is { } d && d < today && d >= QueryDateParser.MinDate;
        _dated.SetDate(loadable ? date : null);
        return true;
    }

    /// <summary>Relit les frais et taux personnalisés ; true s'ils ont changé.</summary>
    private bool RefreshAdjustment()
    {
        var next = RateAdjustmentFactory.FromPreferences(_preferences.Current);
        if (SameAdjustment(_adjustment, next)) return false;
        _adjustment = next;
        return true;
    }

    private static bool SameAdjustment(RateAdjustment a, RateAdjustment b) =>
        a.FeePercent.Equals(b.FeePercent) && a.CustomRates.SequenceEqual(b.CustomRates);

    /// <summary>Un taux daté vient d'arriver (thread UI).</summary>
    private void OnDatedRateLoaded()
    {
        if (!_disposed) Publish();
    }

    /// <summary>Date du jour, locale, selon l'horloge des options.</summary>
    private DateOnly Today() => DateOnly.FromDateTime((_options.TimeProvider ?? TimeProvider.System).GetLocalNow().DateTime);
}
