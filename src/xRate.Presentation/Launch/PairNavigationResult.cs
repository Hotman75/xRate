namespace xRate.Presentation.Launch;

/// <summary>Outcome of opening a pair on the board (PairNavigator).</summary>
public enum PairNavigationResult
{
    /// <summary>No valid pair: the main window is only shown.</summary>
    MainOnly,

    /// <summary>Source set to the base and quote selected (added to the favorites when it was absent).</summary>
    Opened,

    /// <summary>Source set to the base, but the quote could not be added (favorites full).</summary>
    OpenedWithoutFavorite
}
