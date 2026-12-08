using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Conversions;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Conversions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// "History" flyout: conversions, newest first. Click = reload the conversion on the board
/// (date, source, amount typed, target favorite); item menu "Copy result" / "Remove"; "Clear history";
/// empty state "No conversions yet". Follows <see cref="IConversionHistory.Changed"/> (any thread -> UI thread).
/// </summary>
public sealed partial class ConversionHistoryViewModel : ObservableObject, IDisposable
{
    private readonly IConversionHistory _history;
    private readonly IBoardController _board;
    private readonly CopyFeedbackViewModel _copy;
    private readonly IAppTexts _texts;
    private readonly IUiDispatcher _dispatcher;
    private readonly Func<CultureInfo> _culture;
    private readonly TimeZoneInfo _zone;
    private bool _disposed;

    /// <param name="history">Conversion history (not owned).</param>
    /// <param name="board">Board on which a conversion is reloaded.</param>
    /// <param name="copy">Copy feedback ("Copied"), not owned.</param>
    /// <param name="texts">App texts.</param>
    /// <param name="dispatcher">UI thread.</param>
    /// <param name="culture">Culture of the numbers and dates; null = <see cref="UserCulture.Current"/>.</param>
    /// <param name="zone">Time zone of the times shown; null = local.</param>
    public ConversionHistoryViewModel(
        IConversionHistory history,
        IBoardController board,
        CopyFeedbackViewModel copy,
        IAppTexts texts,
        IUiDispatcher dispatcher,
        Func<CultureInfo>? culture = null,
        TimeZoneInfo? zone = null)
    {
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(copy);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(dispatcher);
        _history = history;
        _board = board;
        _copy = copy;
        _texts = texts;
        _dispatcher = dispatcher;
        _culture = culture ?? (() => UserCulture.Current);
        _zone = zone ?? TimeZoneInfo.Local;

        Refresh();
        _history.Changed += OnHistoryChanged;
    }

    /// <summary>Raised after a conversion was reloaded on the board (the flyout closes).</summary>
    public event EventHandler? ReloadDone;

    /// <summary>Entries, newest first.</summary>
    public ObservableCollection<ConversionHistoryItemViewModel> Items { get; } = [];

    /// <summary>No entry: "No conversions yet".</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ClearCommand))]
    public partial bool IsEmpty { get; private set; } = true;

    /// <summary>Copy feedback of "Copy result".</summary>
    public CopyFeedbackViewModel CopyFeedback => _copy;

    /// <summary>"History".</summary>
    public string HeaderText => _texts.HistoryHeader;

    /// <summary>"No conversions yet".</summary>
    public string EmptyText => _texts.NoConversionsYet;

    /// <summary>"Copy result".</summary>
    public string CopyResultText => _texts.CopyResult;

    /// <summary>"Copy receipt".</summary>
    public string CopyReceiptText => _texts.CopyReceipt;

    /// <summary>"Remove".</summary>
    public string RemoveText => _texts.Remove;

    /// <summary>"Clear history".</summary>
    public string ClearText => _texts.ClearHistory;

    /// <summary>Last write started (tests).</summary>
    internal Task LastWrite { get; private set; } = Task.CompletedTask;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _history.Changed -= OnHistoryChanged;
    }

    /// <summary>Reloads <paramref name="item"/> on the board: date of the rates, source, amount typed, target favorite.</summary>
    [RelayCommand]
    private void Reload(ConversionHistoryItemViewModel? item)
    {
        if (_disposed || item is null) return;
        ConversionRecord r = item.Record;
        _board.SetAsOf(r.AsOf);
        bool mixed = ConversionHistoryItemViewModel.IsMixed(r);
        if (!mixed && CurrencyCode.TryParse(r.From, out var from)) _board.SetSource(from);
        _board.SetSourceText(r.Expression);
        // Ignored by the board when the target is not a favorite.
        if (!mixed && CurrencyCode.TryParse(r.To, out var to)) _board.Select(to);
        ReloadDone?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>"Copy result": the result alone ("92.41"), like "Copy amount".</summary>
    [RelayCommand]
    private void CopyResult(ConversionHistoryItemViewModel? item)
    {
        if (_disposed || item is null) return;
        _copy.Copy(item.ResultText);
    }

    /// <summary>"Copy receipt": dated receipt of the entry (amounts, rate, fee, date of dated rates).</summary>
    [RelayCommand]
    private void CopyReceipt(ConversionHistoryItemViewModel? item)
    {
        if (_disposed || item is null) return;
        ConversionReceipt receipt = ConversionReceipts.FromRecord(item.Record, _zone);
        _copy.Copy(ConversionReceiptFormatter.Format(receipt, new AppConversionReceiptTexts(_texts), _culture()));
    }

    /// <summary>"Remove".</summary>
    [RelayCommand]
    private Task RemoveAsync(ConversionHistoryItemViewModel? item)
    {
        if (_disposed || item is null) return Task.CompletedTask;
        return LastWrite = SafeAsync(_history.RemoveAsync(item.Record));
    }

    /// <summary>"Clear history".</summary>
    [RelayCommand(CanExecute = nameof(CanClear))]
    private Task ClearAsync()
    {
        if (_disposed) return Task.CompletedTask;
        return LastWrite = SafeAsync(_history.ClearAsync());
    }

    private bool CanClear() => !IsEmpty;

    private static async Task SafeAsync(Task write)
    {
        try
        {
            await write;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // conversions.json not written: the list in memory stays as it is (the history reports the change).
            System.Diagnostics.Debug.WriteLine($"ConversionHistoryViewModel: write failed: {ex.Message}");
        }
    }

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.HasThreadAccess) Refresh();
        else _dispatcher.Post(Refresh);
    }

    private void Refresh()
    {
        if (_disposed) return;
        CultureInfo culture = _culture();
        Items.Clear();
        foreach (var record in _history.Items)
        {
            Items.Add(new ConversionHistoryItemViewModel(record, _texts, culture, _zone));
        }
        IsEmpty = Items.Count == 0;
    }
}
