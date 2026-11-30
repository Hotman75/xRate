using xRate.Core.Currencies;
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
}
