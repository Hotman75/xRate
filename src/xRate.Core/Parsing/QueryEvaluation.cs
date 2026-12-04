using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>Result of <see cref="QueryEvaluator"/>.</summary>
/// <param name="Status">Outcome of the evaluation.</param>
/// <param name="Amount">Total in <paramref name="Target"/>; 0 unless <paramref name="Status"/> is <see cref="QueryEvaluationStatus.Success"/>.</param>
/// <param name="Target">Target currency used (query target or default); empty when unknown.</param>
/// <param name="From">Offending source currency (unknown code, missing rate); null otherwise.</param>
/// <param name="To">Target of the missing rate; null otherwise.</param>
public readonly record struct QueryEvaluation(
    QueryEvaluationStatus Status,
    double Amount,
    CurrencyCode Target,
    string? From = null,
    string? To = null)
{
    public bool IsSuccess => Status == QueryEvaluationStatus.Success;

    public static QueryEvaluation Failure(QueryEvaluationStatus status, CurrencyCode target = default, string? from = null, string? to = null) =>
        new(status, 0, target, from, to);
}
