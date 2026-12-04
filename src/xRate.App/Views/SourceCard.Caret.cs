namespace xRate.App.Views;

/// <summary>Caret behaviour of the amount input.</summary>
public sealed partial class SourceCard
{
    /// <summary>Pointer focus on the amount puts the caret at the end (see <see cref="CaretToEndOnPointerFocus"/>).</summary>
    private void InitializeCaretBehavior() => CaretToEndOnPointerFocus.Attach(AmountBox);
}
