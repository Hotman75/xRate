namespace xRate.Core.Parsing;

/// <summary>Result of <c>ExpressionEvaluator.Evaluate</c>.</summary>
/// <param name="Status">Outcome of the evaluation.</param>
/// <param name="Value">Evaluated value; 0 unless <paramref name="Status"/> is <see cref="EvaluationStatus.Success"/>.</param>
public readonly record struct EvaluationResult(EvaluationStatus Status, double Value)
{
    public bool IsSuccess => Status == EvaluationStatus.Success;

    public static EvaluationResult Failure(EvaluationStatus status) => new(status, 0);
}
