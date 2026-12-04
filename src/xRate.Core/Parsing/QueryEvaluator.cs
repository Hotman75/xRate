using xRate.Core.Currencies;
using xRate.Core.Services;

namespace xRate.Core.Parsing;

/// <summary>
/// Computes the total of a <see cref="ConversionQuery"/> in its target currency:
/// each term is converted with <c>rateLookup</c>, then the converted amounts are added.
/// </summary>
public static class QueryEvaluator
{
    /// <summary>
    /// Evaluates <paramref name="query"/>. Every term must have a currency and the query must have a target.
    /// </summary>
    /// <param name="query">Parsed query.</param>
    /// <param name="rateLookup">Rate from → to (amount of "to" for 1 "from"); null when unknown. Not called when from = to.</param>
    public static QueryEvaluation Evaluate(ConversionQuery query, Func<string, string, double?> rateLookup) =>
        Evaluate(query, rateLookup, defaultSource: null, defaultTarget: null);

    /// <summary>
    /// Same as <see cref="Evaluate(ConversionQuery, Func{string, string, double?})"/>; a term without currency uses
    /// <paramref name="defaultSource"/> and a query without target uses <paramref name="defaultTarget"/>.
    /// </summary>
    public static QueryEvaluation Evaluate(
        ConversionQuery query,
        Func<string, string, double?> rateLookup,
        CurrencyCode? defaultSource,
        CurrencyCode? defaultTarget)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(rateLookup);
        if (query.Terms.Count == 0) return QueryEvaluation.Failure(QueryEvaluationStatus.NoTerms);

        CurrencyCode? target = query.Target ?? defaultTarget;
        if (target is not { IsEmpty: false } to) return QueryEvaluation.Failure(QueryEvaluationStatus.MissingCurrency);
        if (!CurrencyService.IsValidCurrencyCode(to.Value))
        {
            return QueryEvaluation.Failure(QueryEvaluationStatus.UnknownCurrency, to, from: to.Value);
        }

        double total = 0;
        foreach (ConversionTerm term in query.Terms)
        {
            CurrencyCode? source = term.Currency ?? defaultSource;
            if (source is not { IsEmpty: false } from) return QueryEvaluation.Failure(QueryEvaluationStatus.MissingCurrency, to);
            if (!CurrencyService.IsValidCurrencyCode(from.Value))
            {
                return QueryEvaluation.Failure(QueryEvaluationStatus.UnknownCurrency, to, from: from.Value);
            }

            double rate = 1;
            if (from != to)
            {
                double? found = rateLookup(from.Value, to.Value);
                if (found is not double value || !double.IsFinite(value) || value <= 0)
                {
                    return QueryEvaluation.Failure(QueryEvaluationStatus.MissingRate, to, from.Value, to.Value);
                }
                rate = value;
            }
            total += term.Amount * rate;
        }

        return double.IsFinite(total)
            ? new QueryEvaluation(QueryEvaluationStatus.Success, total, to)
            : QueryEvaluation.Failure(QueryEvaluationStatus.NotFinite, to);
    }
}
