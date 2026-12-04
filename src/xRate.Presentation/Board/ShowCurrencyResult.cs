namespace xRate.Presentation.Board;

/// <summary>Outcome of <see cref="IBoardController.ShowTemporary"/> (docs/v2/RETOURS-TESTS.md §1.3).</summary>
public enum ShowCurrencyResult
{
    /// <summary>Added at the head of the list as a temporary currency, and selected.</summary>
    Shown,

    /// <summary>Already shown as a temporary currency: selected, nothing added.</summary>
    AlreadyTemporary,

    /// <summary>Already a favorite: selected, nothing added.</summary>
    AlreadyFavorite,

    /// <summary>The currency is the source: nothing changes.</summary>
    IsSource,

    /// <summary>Invalid code (or controller disposed): nothing changes.</summary>
    InvalidCode,

    /// <summary>Temporary currencies full (<see cref="TemporaryList.MaxTemporaries"/>): nothing changes.</summary>
    LimitReached,
}
