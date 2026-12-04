using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Parsing;
using xRate.Core.Rates.Adjustments;

namespace xRate.Presentation.Board;

/// <summary>
/// Board rates.
/// <list type="bullet">
/// <item>Market rates: current (shared cache), or dated (<see cref="DatedRatesSession"/>, never today's rate).</item>
/// <item>Fees and custom rates applied by <see cref="RateAdjuster.Wrap"/> to the row amounts, hence also to
/// the reverse edit (row amount / rate); not to the curves nor the 7-day change. In dated mode, custom rates
/// are ignored (only the dated market rate counts), fees remain.</item>
/// <item>Total of a multi-currency query in source currency, at market rates (without fees: they apply to rows).</item>
/// </list>
/// </summary>
public sealed partial class BoardController
{
    /// <summary>Row rates (adjusted market), for editing a row.</summary>
    private Func<string, string, double?> CreateRateLookup() => Adjust(CreateMarketLookup());

    private Func<string, string, double?> Adjust(Func<string, string, double?> market) =>
        _adjustment.ForDate(_asOf) is { IsNone: false } adjustment ? RateAdjuster.Wrap(market, adjustment) : market;

    /// <summary>
    /// Market rates from the source to the useful currencies (favorites and query currencies): current, or those of
    /// the requested date. An invalid date (future, too old) has no rates.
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
    /// Rows (temporary currencies, then favorites), then currencies of the multi-currency query terms (without the source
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
    /// Total of the multi-currency query in source currency (rate X -> source = 1 / rate source -> X): fixes the source
    /// amount and renders the summary. Missing rate (loading): no amount, no summary.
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

    /// <summary>Fee ("Fee 2.5%") and past date: loading, effective date (rate of an earlier day), error.</summary>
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

    /// <summary>Selected currency first (its error and effective date take precedence), then the other useful currencies.</summary>
    private List<CurrencyCode> OrderedForContext()
    {
        var quotes = NeededQuotes();
        if (_selected is { } selected && quotes.Remove(selected)) quotes.Insert(0, selected);
        return quotes;
    }

    /// <summary>
    /// Changes the requested date (today = current rates); only a date from Jan 4, 1999 to yesterday is loaded.
    /// False if unchanged.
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

    /// <summary>Rereads fees and custom rates; true if they changed.</summary>
    private bool RefreshAdjustment()
    {
        var next = RateAdjustmentFactory.FromPreferences(_preferences.Current);
        if (SameAdjustment(_adjustment, next)) return false;
        _adjustment = next;
        return true;
    }

    private static bool SameAdjustment(RateAdjustment a, RateAdjustment b) =>
        a.FeePercent.Equals(b.FeePercent) && a.CustomRates.SequenceEqual(b.CustomRates);

    /// <summary>A dated rate has just arrived (UI thread).</summary>
    private void OnDatedRateLoaded()
    {
        if (!_disposed) Publish();
    }

    /// <summary>Today's date, local, according to the options clock.</summary>
    private DateOnly Today() => DateOnly.FromDateTime((_options.TimeProvider ?? TimeProvider.System).GetLocalNow().DateTime);
}
