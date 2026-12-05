using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Conversions;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Conversions;
using xRate.Presentation.Formatting;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Quick;

/// <summary>
/// Quick convert window of the tray icon: a field ("100 usd to eur"), the result "92.41 EUR",
/// the line "Rate 0.9241 · Dec 1" (and fee / custom rate / date mentions), Copy; Enter copies and closes, Escape
/// closes. Same engine as the palette (<see cref="ConversionEngine"/>: board defaults, fee, date clause).
/// <list type="bullet">
/// <item>Each change of <see cref="Text"/> converts again; the previous conversion is cancelled, a late result ignored.</item>
/// <item>A copied result is recorded in the history (origin QuickConvert).</item>
/// </list>
/// Call on the UI thread.
/// </summary>
public sealed partial class QuickConvertViewModel : ObservableObject, IDisposable
{
    /// <summary>Placeholder of the field (example query, kept in English like the palette examples).</summary>
    public const string Placeholder = "100 usd to eur";

    private readonly ConversionEngine _engine;
    private readonly CopyFeedbackViewModel _copy;
    private readonly IAppTexts _texts;
    private readonly ConversionHistoryRecorder? _recorder;
    private CancellationTokenSource? _pending;
    private ConversionOutcome _outcome = ConversionOutcome.Empty;
    private int _version;
    private bool _disposed;

    /// <param name="engine">Conversion engine (board defaults, fee, date).</param>
    /// <param name="copy">Clipboard and "Copied" feedback (not owned).</param>
    /// <param name="texts">Localized texts.</param>
    /// <param name="recorder">Conversion history; null = not recorded.</param>
    public QuickConvertViewModel(
        ConversionEngine engine,
        CopyFeedbackViewModel copy,
        IAppTexts texts,
        ConversionHistoryRecorder? recorder = null)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _copy = copy ?? throw new ArgumentNullException(nameof(copy));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _recorder = recorder;
        Title = texts.QuickConvert;
    }

    /// <summary>Raised when the window must close (Enter after a copy, Escape).</summary>
    public event EventHandler? CloseRequested;

    /// <summary>"Quick convert" (accessible name of the window).</summary>
    public string Title { get; }

    /// <summary>"Copy" feedback ("Copied").</summary>
    public CopyFeedbackViewModel CopyFeedback => _copy;

    /// <summary>Text typed.</summary>
    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    /// <summary>"92.41 EUR"; empty without result.</summary>
    [ObservableProperty]
    public partial string ResultText { get; private set; } = string.Empty;

    /// <summary>"Rate 0.9241 · Dec 1 · incl. 2.5% fee"; empty without result.</summary>
    [ObservableProperty]
    public partial string DetailsText { get; private set; } = string.Empty;

    /// <summary>Error of a text that can't be converted ("Invalid expression", "Date is in the future"); empty otherwise.</summary>
    [ObservableProperty]
    public partial string ErrorText { get; private set; } = string.Empty;

    /// <summary>True when <see cref="ResultText"/> holds a result.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyCommand))]
    public partial bool HasResult { get; private set; }

    /// <summary>True when <see cref="ErrorText"/> is shown.</summary>
    [ObservableProperty]
    public partial bool HasError { get; private set; }

    /// <summary>True while rates are loading.</summary>
    [ObservableProperty]
    public partial bool IsBusy { get; private set; }

    /// <summary>Last conversion (tests).</summary>
    internal Task Conversion { get; private set; } = Task.CompletedTask;

    /// <summary>Empties the field (window shown again).</summary>
    public void Reset()
    {
        Text = string.Empty;
        Show(ConversionOutcome.Empty);
    }

    /// <summary>Copies the result and records it; false without result.</summary>
    [RelayCommand(CanExecute = nameof(HasResult))]
    private async Task<bool> CopyAsync()
    {
        if (_disposed || !_outcome.IsSuccess) return false;
        var outcome = _outcome;
        if (!_copy.Copy(CopyTextBuilder.Amount(outcome.Total, _copy.CultureFor(_engine.Culture)))) return false;
        if (_recorder is not null) await _recorder.RecordAsync(outcome, ConversionOrigin.QuickConvert);
        return true;
    }

    /// <summary>Enter: waits for the conversion in progress, copies the result and closes; nothing without result.</summary>
    [RelayCommand]
    private async Task SubmitAsync()
    {
        await Conversion;
        if (await CopyAsync()) CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Escape: closes without copying.</summary>
    [RelayCommand]
    private void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _pending?.Cancel();
        _pending?.Dispose();
        _pending = null;
    }

    partial void OnTextChanged(string value)
    {
        if (_disposed) return;
        _pending?.Cancel();
        _pending?.Dispose();
        _pending = null;
        int version = ++_version;

        if (string.IsNullOrWhiteSpace(value))
        {
            Show(ConversionOutcome.Empty);
            Conversion = Task.CompletedTask;
            return;
        }

        var cts = new CancellationTokenSource();
        _pending = cts;
        Conversion = ConvertAsync(value, version, cts.Token);
    }

    private async Task ConvertAsync(string text, int version, CancellationToken ct)
    {
        IsBusy = true;
        try
        {
            ConversionOutcome outcome = await _engine.ConvertAsync(text, ct);
            if (version == _version && !_disposed) Show(outcome);
        }
        catch (OperationCanceledException)
        {
            // Replaced by a newer text.
        }
        finally
        {
            if (version == _version) IsBusy = false;
        }
    }

    private void Show(ConversionOutcome outcome)
    {
        _outcome = outcome;
        var culture = _engine.Culture;
        bool success = outcome.IsSuccess;
        ResultText = success ? ConversionTexts.Result(outcome, culture) : string.Empty;
        DetailsText = success ? ConversionTexts.Details(outcome, _texts, culture) : string.Empty;
        ErrorText = ConversionTexts.Error(outcome, _texts, culture, _engine.Today) ?? string.Empty;
        HasResult = success;
        HasError = ErrorText.Length > 0;
    }
}
