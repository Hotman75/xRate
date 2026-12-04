using xRate.Core.Currencies;
using xRate.Core.Settings;

namespace xRate.Presentation.Board;

/// <summary>Drives the conversion board (source, amount, favorites, selection).</summary>
public interface IBoardController
{
    /// <summary>Current state.</summary>
    BoardState State { get; }

    /// <summary>Raised when <see cref="State"/> changes, always on the UI thread.</summary>
    event EventHandler? StateChanged;

    /// <summary>Replaces the source amount text (the source drives again).</summary>
    void SetSourceText(string text);

    /// <summary>
    /// Input in a row: pins <paramref name="row"/> as the driver.
    /// Returns false if the text is invalid; the state then stays unchanged.
    /// </summary>
    bool SetRowText(CurrencyCode row, string text);

    /// <summary>Changes the source currency.</summary>
    void SetSource(CurrencyCode code);

    /// <summary>Swaps the source and the selected currency.</summary>
    void Swap();

    /// <summary>Selects a currency (favorite or temporary; only a favorite selection is persisted).</summary>
    void Select(CurrencyCode code);

    /// <summary>Refreshes the rates then recomputes the state.</summary>
    Task RefreshAsync(CancellationToken ct);

    /// <summary>
    /// Adds a favorite at the end of the list (at most <see cref="AppPreferences.MaxFavorites"/>, no duplicate,
    /// never the source). The state only changes if the result is <see cref="AddFavoriteResult.Added"/>.
    /// A temporary currency is promoted: it leaves the temporary currencies and joins the end of the favorites.
    /// After <c>Dispose</c>, returns <see cref="AddFavoriteResult.InvalidCode"/> and does nothing.
    /// </summary>
    AddFavoriteResult AddFavorite(CurrencyCode code);

    /// <summary>
    /// Removes a favorite. The pin is dropped if it was the pinned row; if it was the selected row,
    /// the selection moves to the next one (or the previous one if it was the last). Returns false if absent.
    /// </summary>
    bool RemoveFavorite(CurrencyCode code);

    /// <summary>
    /// Shows <paramref name="code"/> as a temporary currency: added at the head of the
    /// list and selected, never written to the preferences, at most <see cref="TemporaryList.MaxTemporaries"/>.
    /// <see cref="ShowCurrencyResult.AlreadyTemporary"/> and <see cref="ShowCurrencyResult.AlreadyFavorite"/> only select it.
    /// </summary>
    ShowCurrencyResult ShowTemporary(CurrencyCode code);

    /// <summary>
    /// Closes a temporary currency. The pin drops when it was the pinned row; when it was selected, the selection goes
    /// back to the last selected favorite, otherwise to the first row. False when absent.
    /// </summary>
    bool RemoveTemporary(CurrencyCode code);

    /// <summary>Moves the favorite at index <paramref name="fromIndex"/> to <paramref name="toIndex"/>. False if an index is out of range.</summary>
    bool MoveFavorite(int fromIndex, int toIndex);

    /// <summary>
    /// Refreshes the rates only if they are stale (same rule as <c>ConversionResult.IsStaleAt</c>:
    /// last sync unknown, older than <c>ConversionResult.StaleAfter</c> or too far in the future).
    /// Starts nothing if a refresh is already running (service sync or <see cref="RefreshAsync"/>).
    /// Returns true if a refresh was started.
    /// </summary>
    Task<bool> RefreshIfStaleAsync(CancellationToken ct = default);

    /// <summary>
    /// Converts at the rates of a past date (<paramref name="date"/>) or goes back to current rates (null).
    /// Session mode, never persisted; never a silent fallback to today's rates. Visible in <see cref="BoardState.Context"/>.
    /// </summary>
    void SetAsOf(DateOnly? date);
}
