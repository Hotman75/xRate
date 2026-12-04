using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Board;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Contrôleur de tableau de test : enregistre les appels, état piloté par le test.</summary>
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

    /// <summary>Valeur renvoyée par <see cref="SetRowText"/>.</summary>
    public bool RowTextResult { get; set; } = true;

    /// <summary>Valeur renvoyée par <see cref="AddFavorite"/>.</summary>
    public AddFavoriteResult AddFavoriteResult { get; set; } = AddFavoriteResult.Added;

    /// <summary>Valeur renvoyée par <see cref="RemoveFavorite"/>.</summary>
    public bool RemoveFavoriteResult { get; set; } = true;

    /// <summary>Valeur renvoyée par <see cref="MoveFavorite"/>.</summary>
    public bool MoveFavoriteResult { get; set; } = true;

    /// <summary>Valeur renvoyée par <see cref="RefreshIfStaleAsync"/> (taux périmés simulés).</summary>
    public bool RefreshIfStaleResult { get; set; }

    /// <summary>Remplace l'état et lève <see cref="StateChanged"/>.</summary>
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

    /// <summary>Valeur renvoyée par <see cref="ShowTemporary"/>.</summary>
    public ShowCurrencyResult ShowTemporaryResult { get; set; } = ShowCurrencyResult.Shown;

    /// <summary>Valeur renvoyée par <see cref="RemoveTemporary"/>.</summary>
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

    /// <summary>Exception levée par <see cref="RefreshIfStaleAsync"/> ; null = pas d'échec.</summary>
    public Exception? RefreshIfStaleFailure { get; set; }

    public Task<bool> RefreshIfStaleAsync(CancellationToken ct = default)
    {
        Calls.Add("RefreshIfStaleAsync");
        if (RefreshIfStaleFailure is { } failure) return Task.FromException<bool>(failure);
        return Task.FromResult(RefreshIfStaleResult);
    }

    public void SetAsOf(DateOnly? date) => Calls.Add($"SetAsOf:{date?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "null"}");
}
