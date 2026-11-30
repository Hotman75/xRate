using xRate.Core.Text;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Text;

/// <summary>English interface texts (reference for the resw files, used by tests and as fallback).</summary>
public sealed class EnglishAppTexts : IAppTexts
{
    public static EnglishAppTexts Instance { get; } = new();

    public ISyncTexts Sync => EnglishSyncTexts.Instance;

    public string Copied => "Copied";

    public string AmountIn(string code) => $"Amount in {code}";

    public string AmountEquals(string fromAmount, string fromCode, string toAmount, string toCode) =>
        $"{fromAmount} {fromCode} equals {toAmount} {toCode}";

    public string InvalidAmount => "Invalid amount";

    public string EditAmount => "Edit amount";

    public string CopyAmount => "Copy amount";

    public string CopyAmountWithCode => "Copy amount and code";

    public string CopyRate => "Copy rate";
}
