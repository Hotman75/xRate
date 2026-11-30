using System.Globalization;
using xRate.Core.Parsing;

namespace xRate.Core.Helpers;

/// <summary>
/// Home-made arithmetic evaluator (recursive descent, no reflection: trim/AOT safe), replacing DataTable.Compute.
/// </summary>
/// <remarks>
/// <para>Grammar, by increasing precedence:</para>
/// <code>
/// expression := term (('+' | '-') term)*
/// term       := unary (('*' | '/') unary)*
/// unary      := ('+' | '-') unary | power
/// power      := primary ('^' unary)?          right-associative; -2^2 = -4
/// primary    := number | '(' expression ')'   missing closing parentheses are added at the end
/// </code>
/// <para>Percentages are resolved first (see <see cref="PercentResolver"/>): "10+5%" = 10.5, "50%" = 0.5.</para>
/// <para>Arithmetic is done in <see cref="decimal"/> (0.1 + 0.2 = 0.3, like DataTable); '^' goes through double.
/// Division by zero and any NaN, infinite or out-of-range value (final or intermediate) are failures.</para>
/// </remarks>
public static class ExpressionEvaluator
{
    /// <summary>Maximum parenthesis/unary nesting depth (protects the stack against hostile input).</summary>
    public const int MaxDepth = 64;

    /// <summary>Evaluates <paramref name="expression"/>, reading numbers in <paramref name="culture"/>.</summary>
    public static EvaluationResult Evaluate(string? expression, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (string.IsNullOrWhiteSpace(expression)) return EvaluationResult.Failure(EvaluationStatus.Empty);

        var tokens = new List<ExpressionToken>();
        try
        {
            EvaluationStatus tokenStatus = ExpressionTokenizer.Tokenize(expression, culture, tokens);
            if (tokenStatus != EvaluationStatus.Success) return EvaluationResult.Failure(tokenStatus);
            if (tokens.Count == 0) return EvaluationResult.Failure(EvaluationStatus.Empty);

            PercentResolver.Resolve(tokens);

            var parser = new Parser(tokens);
            decimal value = parser.ParseAll();
            if (parser.Status != EvaluationStatus.Success) return EvaluationResult.Failure(parser.Status);

            double result = (double)value;
            return double.IsFinite(result)
                ? new EvaluationResult(EvaluationStatus.Success, result)
                : EvaluationResult.Failure(EvaluationStatus.NotFinite);
        }
        catch (OverflowException)
        {
            return EvaluationResult.Failure(EvaluationStatus.NotFinite);
        }
    }

    /// <summary>Recursive descent parser over resolved tokens. Stops at the first error (<see cref="Status"/>).</summary>
    private sealed class Parser(List<ExpressionToken> tokens)
    {
        private int _position;
        private int _depth;

        public EvaluationStatus Status { get; private set; } = EvaluationStatus.Success;

        private bool Failed => Status != EvaluationStatus.Success;

        private ExpressionToken? Current => _position < tokens.Count ? tokens[_position] : null;

        public decimal ParseAll()
        {
            decimal value = ParseExpression();
            if (!Failed && _position < tokens.Count) Fail(EvaluationStatus.SyntaxError);
            return value;
        }

        private decimal ParseExpression()
        {
            decimal value = ParseTerm();
            while (!Failed && Current is { IsAdditive: true } op)
            {
                _position++;
                decimal right = ParseTerm();
                if (Failed) break;
                value = op.Kind == ExpressionTokenKind.Plus ? value + right : value - right;
            }
            return value;
        }

        private decimal ParseTerm()
        {
            decimal value = ParseUnary();
            while (!Failed && Current is { Kind: ExpressionTokenKind.Star or ExpressionTokenKind.Slash } op)
            {
                _position++;
                decimal right = ParseUnary();
                if (Failed) break;
                if (op.Kind == ExpressionTokenKind.Star)
                {
                    value *= right;
                }
                else if (right == 0)
                {
                    return Fail(EvaluationStatus.DivisionByZero);
                }
                else
                {
                    value /= right;
                }
            }
            return value;
        }

        private decimal ParseUnary()
        {
            if (Current is { IsAdditive: true } sign)
            {
                if (!Enter()) return 0;
                _position++;
                decimal operand = ParseUnary();
                _depth--;
                return sign.Kind == ExpressionTokenKind.Minus ? -operand : operand;
            }
            return ParsePower();
        }

        private decimal ParsePower()
        {
            decimal baseValue = ParsePrimary();
            if (Failed || Current is not { Kind: ExpressionTokenKind.Caret }) return baseValue;

            _position++;
            if (!Enter()) return 0;
            decimal exponent = ParseUnary();
            _depth--;
            if (Failed) return 0;

            double power = Math.Pow((double)baseValue, (double)exponent);
            if (!double.IsFinite(power) || Math.Abs(power) > (double)decimal.MaxValue) return Fail(EvaluationStatus.NotFinite);
            return (decimal)power;
        }

        private decimal ParsePrimary()
        {
            switch (Current)
            {
                case { Kind: ExpressionTokenKind.Number } number:
                    _position++;
                    return number.Value;

                case { Kind: ExpressionTokenKind.OpenParen }:
                    if (!Enter()) return 0;
                    _position++;
                    decimal inner = ParseExpression();
                    _depth--;
                    if (Failed) return 0;
                    if (Current is { Kind: ExpressionTokenKind.CloseParen }) _position++;
                    else if (Current is not null) return Fail(EvaluationStatus.SyntaxError);
                    // End of input: missing ')' is implied ("(1+2" = 3).
                    return inner;

                default:
                    return Fail(EvaluationStatus.SyntaxError);
            }
        }

        private bool Enter()
        {
            if (++_depth <= MaxDepth) return true;
            Fail(EvaluationStatus.SyntaxError);
            return false;
        }

        private decimal Fail(EvaluationStatus status)
        {
            if (!Failed) Status = status;
            return 0;
        }
    }
}
