using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Default pair v1 (settings.json), "..." menu of the source card. Same semantics as v1.1
/// (MainWindow : SetDefaultButton / ResetDefaultButton / CheckDefaultStatus) :
/// <list type="bullet">
/// <item>Set: writes the current pair (source -> selected favorite, otherwise the first one) as the default pair;</item>
/// <item>Reset: goes back to the saved default pair (source, then selection) without writing settings.json.
/// The source change may swap the old source with a favorite (like Swap); a default currency
/// missing from the favorites is added there if the limit allows, otherwise a message explains it;
/// the source drives the amount again;</item>
/// <item>both commands are only active if the current pair is not already the default pair.</item>
/// </list>
/// The saved pair is reread on each activation (<see cref="Reload"/>): the v1 extension may have changed it.
/// </summary>
public sealed partial class DefaultPairViewModel : ObservableObject, IDisposable
{
    private readonly IBoardController _board;
    private readonly IDefaultPairStore _store;
    private readonly IAnnouncer _announcer;
    private readonly IAppTexts _texts;
    private bool _disposed;

    /// <param name="board">Board: current pair, source change and selection.</param>
    /// <param name="store">Reads / writes the default pair (settings.json v1).</param>
    /// <param name="announcer">Confirmation announcements to the screen reader.</param>
    /// <param name="texts">Localized texts of the confirmations.</param>
    public DefaultPairViewModel(IBoardController board, IDefaultPairStore store, IAnnouncer announcer, IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(announcer);
        ArgumentNullException.ThrowIfNull(texts);
        _board = board;
        _store = store;
        _announcer = announcer;
        _texts = texts;

        Default = _store.Load();
        UpdateStatus();
        _board.StateChanged += OnBoardStateChanged;
    }

    /// <summary>Saved default pair (last read or last successful Set).</summary>
    [ObservableProperty]
    public partial DefaultPair Default { get; private set; }

    /// <summary>Displayed pair: source -> selected favorite (otherwise the first one); null without a favorite.</summary>
    [ObservableProperty]
    public partial DefaultPair? CurrentPair { get; private set; }

    /// <summary>The displayed pair is the default pair (Set and Reset are then inactive, as in v1.1).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SetDefaultCommand), nameof(ResetDefaultCommand))]
    public partial bool IsCurrentPairDefault { get; private set; }

    /// <summary>Rereads the default pair from disk (window activation).</summary>
    public void Reload()
    {
        if (_disposed) return;
        Default = _store.Load();
        UpdateStatus();
    }

    /// <summary>"Set as default pair": saves the displayed pair, then announces it.</summary>
    [RelayCommand(CanExecute = nameof(CanSetDefault))]
    private async Task SetDefaultAsync()
    {
        if (CurrentPair is not { } pair) return;
        try
        {
            await _store.SaveAsync(pair);
        }
        catch (Exception ex)
        {
            // Not saved (whatever the cause: async command, nothing must bubble up):
            // we keep what is really on disk, without a misleading announcement.
            System.Diagnostics.Debug.WriteLine($"DefaultPairViewModel: default pair not saved: {ex.Message}");
            Reload();
            return;
        }

        if (_disposed) return;
        Default = pair;
        UpdateStatus();
        _announcer.Announce(_texts.DefaultPairSaved(pair.From.Value, pair.To.Value));
    }

    private bool CanSetDefault() => !IsCurrentPairDefault && CurrentPair is not null;

    /// <summary>
    /// "Reset to default pair": restores the default source (settings.json is not written; like Swap,
    /// <see cref="IBoardController.SetSource"/> may swap the old source with a favorite), then selects
    /// the default currency. If missing from the favorites, it is added there (<see cref="IBoardController.AddFavorite"/>)
    /// if the limit allows; otherwise <see cref="IAppTexts.DefaultPairFavoritesFull"/> is announced.
    /// Finally gives control back to the source (v1.1: <c>_isFromActive = true</c>).
    /// Announces the return only if the displayed pair really is the default pair.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanResetDefault))]
    private void ResetDefault()
    {
        var target = Default;

        if (_board.State.Source != target.From) _board.SetSource(target.From);

        bool favoritesFull = false;
        if (!ContainsFavorite(_board.State, target.To) && target.To != _board.State.Source)
        {
            favoritesFull = _board.AddFavorite(target.To) == AddFavoriteResult.LimitReached;
        }
        if (ContainsFavorite(_board.State, target.To)) _board.Select(target.To);

        // Source unchanged but a pinned row was driving: the source drives again.
        if (_board.State.Driver.PinnedRow is not null) _board.SetSourceText(_board.State.SourceText);

        UpdateStatus();
        if (IsCurrentPairDefault)
            _announcer.Announce(_texts.DefaultPairRestored(target.From.Value, target.To.Value));
        else if (favoritesFull)
            _announcer.Announce(_texts.DefaultPairFavoritesFull);
    }

    private bool CanResetDefault() => !IsCurrentPairDefault;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _board.StateChanged -= OnBoardStateChanged;
    }

    private void OnBoardStateChanged(object? sender, EventArgs e) => UpdateStatus();

    private void UpdateStatus()
    {
        CurrentPair = PairOf(_board.State);
        IsCurrentPairDefault = CurrentPair == Default;
        SetDefaultCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Same rule as the chart: selected favorite, otherwise the first one; null without a favorite.</summary>
    internal static DefaultPair? PairOf(BoardState state)
    {
        return BoardTarget.CodeOf(state) is { } q ? new DefaultPair(state.Source, q) : null;
    }

    private static bool ContainsFavorite(BoardState state, CurrencyCode code)
    {
        foreach (var quote in state.Quotes)
        {
            if (quote.Currency.Code == code) return true;
        }
        return false;
    }
}
