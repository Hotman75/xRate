namespace xRate.Presentation.Formatting;

/// <summary>What a copy command puts on the clipboard (row context menu).</summary>
public enum CopyKind
{
    /// <summary>Amount only ("1371,13").</summary>
    Amount,

    /// <summary>Amount followed by the currency code ("1371,13 USD").</summary>
    AmountWithCode,

    /// <summary>Rate only ("1,0969").</summary>
    Rate
}
