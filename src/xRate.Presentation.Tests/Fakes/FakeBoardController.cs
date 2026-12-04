using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Board;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Test board controller: records the calls, state driven by the test.</summary>
internal sealed class FakeBoardController : IBoardController
{
    private BoardState _state;

    public FakeBoardController(BoardState? initial = null)
    {
        _state = initial ?? new BoardState(
            CurrencyCode.Parse("EUR"), "1", 1, AmountDriver.Source, [], null, null);
    }

    public BoardState State => _state;

    public event EventHandler? StateChanged;

    public List<string> Calls { get; } = [];

    /// <summary>Value returned by <see cref="SetRowText"/>.</summary>
    public bool RowTextResult { get; set; } = true;

    /// <summary>Value returned by <see cref="AddFavorite"/>.</summary>
    public AddFavoriteResult AddFavoriteResult { get; set; } = AddFavoriteResult.Added;

    /// <summary>Value returned by <see cref="RemoveFavorite"/>.</summary>
    public bool RemoveFavoriteResult { get; set; } = true;

    /// <summary>Value returned by <see cref="MoveFavorite"/>.</summary>
    public bool MoveFavoriteResult { get; set; } = true;

    /// <summary>Value returned by <see cref="RefreshIfStaleAsync"/> (simulated stale rates).</summary>
    public bool RefreshIfStaleResult { get; set; }

    /// <summary>Replaces the state and raises <see cref="StateChanged"/>.</summary>
    public void Publish(BoardState state)
    {
        _state = state;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetSourceText(string text) => Calls.Add($"SetSourceText:{text}");

    public bool SetRowText(CurrencyCode row, string text)
    {
        Calls.Add($"SetRowText:{row}:{text}");
        return RowTextResult;
    }

    public void SetSource(CurrencyCode code) => Calls.Add($"SetSource:{code}");

    public void Swap() => Calls.Add("Swap");

    public void Select(CurrencyCode code) => Calls.Add($"Select:{code}");

    public Task RefreshAsync(CancellationToken ct)
    {
        Calls.Add("RefreshAsync");
        return Task.CompletedTask;
    }

    public AddFavoriteResult AddFavorite(CurrencyCode code)
    {
        Calls.Add($"AddFavorite:{code}");
        return AddFavoriteResult;
    }

    public bool RemoveFavorite(CurrencyCode code)
    {
        Calls.Add($"RemoveFavorite:{code}");
        return RemoveFavoriteResult;
    }

    /// <summary>Value returned by <see cref="ShowTemporary"/>.</summary>
    public ShowCurrencyResult ShowTemporaryResult { get; set; } = ShowCurrencyResult.Shown;

    /// <summary>Value returned by <see cref="RemoveTemporary"/>.</summary>
    public bool RemoveTemporaryResult { get; set; } = true;

    public ShowCurrencyResult ShowTemporary(CurrencyCode code)
    {
        Calls.Add($"ShowTemporary:{code}");
        return ShowTemporaryResult;
    }

    public bool RemoveTemporary(CurrencyCode code)
    {
        Calls.Add($"RemoveTemporary:{code}");
        return RemoveTemporaryResult;
    }

    public bool MoveFavorite(int fromIndex, int toIndex)
    {
        Calls.Add($"MoveFavorite:{fromIndex}:{toIndex}");
        return MoveFavoriteResult;
    }

    /// <summary>Exception thrown by <see cref="RefreshIfStaleAsync"/>; null = no failure.</summary>
    public Exception? RefreshIfStaleFailure { get; set; }

    public Task<bool> RefreshIfStaleAsync(CancellationToken ct = default)
    {
        Calls.Add("RefreshIfStaleAsync");
        if (RefreshIfStaleFailure is { } failure) return Task.FromException<bool>(failure);
        return Task.FromResult(RefreshIfStaleResult);
    }

    public void SetAsOf(DateOnly? date) => Calls.Add($"SetAsOf:{date?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "null"}");
}
