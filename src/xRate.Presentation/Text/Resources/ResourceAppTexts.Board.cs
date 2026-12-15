namespace xRate.Presentation.Text.Resources;

/// <summary>Source card, input errors, row edit, copy and default pair.</summary>
public sealed partial class ResourceAppTexts
{
    public string Copied => Text.Get(nameof(Copied), _english.Copied);

    public string AmountIn(string code) => Text.Format(nameof(AmountIn), () => _english.AmountIn(code), code);

    public string ComputedAmount(string amount, string code) =>
        Text.Format(nameof(ComputedAmount), () => _english.ComputedAmount(amount, code), amount, code);

    public string AmountEquals(string fromAmount, string fromCode, string toAmount, string toCode) =>
        Text.Format(nameof(AmountEquals), () => _english.AmountEquals(fromAmount, fromCode, toAmount, toCode),
            fromAmount, fromCode, toAmount, toCode);

    public string InvalidAmount => Text.Get(nameof(InvalidAmount), _english.InvalidAmount);

    public string DivisionByZero => Text.Get(nameof(DivisionByZero), _english.DivisionByZero);

    public string InvalidExpression => Text.Get(nameof(InvalidExpression), _english.InvalidExpression);

    public string AmountTooHigh => Text.Get(nameof(AmountTooHigh), _english.AmountTooHigh);

    public string EditAmount => Text.Get(nameof(EditAmount), _english.EditAmount);

    public string CopyAmount => Text.Get(nameof(CopyAmount), _english.CopyAmount);

    public string CopyAmountWithCode => Text.Get(nameof(CopyAmountWithCode), _english.CopyAmountWithCode);

    public string CopyRate => Text.Get(nameof(CopyRate), _english.CopyRate);

    public string FromCode(string code) => Text.Format(nameof(FromCode), () => _english.FromCode(code), code);

    public string ClickToEditAmount => Text.Get(nameof(ClickToEditAmount), _english.ClickToEditAmount);

    public string SetDefaultPair => Text.Get(nameof(SetDefaultPair), _english.SetDefaultPair);

    public string ResetDefaultPair => Text.Get(nameof(ResetDefaultPair), _english.ResetDefaultPair);

    public string DefaultPairSaved(string fromCode, string toCode) =>
        Text.Format(nameof(DefaultPairSaved), () => _english.DefaultPairSaved(fromCode, toCode), fromCode, toCode);

    public string DefaultPairRestored(string fromCode, string toCode) =>
        Text.Format(nameof(DefaultPairRestored), () => _english.DefaultPairRestored(fromCode, toCode), fromCode, toCode);

    public string DefaultPairFavoritesFull => Text.Get(nameof(DefaultPairFavoritesFull), _english.DefaultPairFavoritesFull);
}
