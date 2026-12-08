using xRate.Core.Conversions;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Conversions;
using xRate.Presentation.Formatting;
using xRate.Presentation.Launch;

namespace xRate.Presentation.Clipboard;

/// <summary>
/// "Convert clipboard shortcut": reads the clipboard text (one line, at most
/// <see cref="MaxTextLength"/> characters), converts it with the <see cref="ConversionEngine"/> (board defaults, fee,
/// date) and shows a notification "100 USD = 92.41 EUR" / "Rate 0.9241 · Dec 1" whose click opens the pair.
/// <list type="bullet">
/// <item>Failure: "Nothing to convert" / "The clipboard doesn't contain an amount." (or the date / rate error).</item>
/// <item>Options (<see cref="ClipboardHotkeyPreferences"/>): copy the result to the clipboard; convert the selected
/// text first (simulated Ctrl+C, <see cref="SelectionTimeout"/>).</item>
/// <item>A success is recorded in the history (origin Clipboard).</item>
/// </list>
/// The clipboard text is never logged. Call on the UI thread (clipboard writes); a press during a conversion is ignored.
/// </summary>
public sealed class ClipboardConversionController
{
    /// <summary>Longest clipboard text converted (longer = nothing to convert).</summary>
    public const int MaxTextLength = 200;

    /// <summary>Wait of the simulated Ctrl+C for the selection.</summary>
    public static readonly TimeSpan SelectionTimeout = TimeSpan.FromMilliseconds(300);

    private readonly IClipboardReader _reader;
    private readonly IConversionNotifier _notifier;
    private readonly ConversionEngine _engine;
    private readonly IClipboardService _clipboard;
    private readonly IPreferencesService _preferences;
    private readonly IAppTexts _texts;
    private readonly ConversionHistoryRecorder? _recorder;
    private int _busy;

    /// <param name="reader">Clipboard text and selection copy (Win32).</param>
    /// <param name="notifier">Notification of the result.</param>
    /// <param name="engine">Palette engine with the board defaults.</param>
    /// <param name="clipboard">Copy of the result ("Copy the result to the clipboard").</param>
    /// <param name="preferences">Options of the shortcut (read at each press).</param>
    /// <param name="texts">Localized texts.</param>
    /// <param name="recorder">Conversion history; null = not recorded.</param>
    public ClipboardConversionController(
        IClipboardReader reader,
        IConversionNotifier notifier,
        ConversionEngine engine,
        IClipboardService clipboard,
        IPreferencesService preferences,
        IAppTexts texts,
        ConversionHistoryRecorder? recorder = null)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(notifier);
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(texts);
        _reader = reader;
        _notifier = notifier;
        _engine = engine;
        _clipboard = clipboard;
        _preferences = preferences;
        _texts = texts;
        _recorder = recorder;
    }

    /// <summary>Handler for <c>HotkeyController.Pressed</c> of the clipboard slot: starts <see cref="ConvertAsync"/>.</summary>
    public void OnHotkeyPressed(object? sender, EventArgs e) => _ = SafeConvertAsync();

    /// <summary>
    /// Converts the clipboard text and notifies; null when a conversion was already running (press ignored).
    /// Never throws for a bad text, a missing rate or an unavailable clipboard.
    /// </summary>
    public Task<ConversionOutcome?> ConvertAsync(CancellationToken ct = default) => ConvertCoreAsync(allowSelection: true, ct);

    /// <summary>
    /// Same as <see cref="ConvertAsync"/>, reading the clipboard only: the selection is never copied, whatever
    /// <see cref="ClipboardHotkeyPreferences.UseSelection"/> says (Jump List task "Convert clipboard": the selection
    /// of the window under the Jump List is not what the user asked for).
    /// </summary>
    public Task<ConversionOutcome?> ConvertClipboardAsync(CancellationToken ct = default) => ConvertCoreAsync(allowSelection: false, ct);

    private async Task<ConversionOutcome?> ConvertCoreAsync(bool allowSelection, CancellationToken ct)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return null;
        try
        {
            var options = _preferences.Current?.ClipboardHotkey ?? new ClipboardHotkeyPreferences();
            if (allowSelection && options.UseSelection)
            {
                // Simulated Ctrl+C off the UI thread (waits for the clipboard sequence number).
                await Task.Run(() => SafeCopySelection(), ct);
            }

            string? text = Normalize(SafeGetText());
            if (text is null)
            {
                NotifyFailure(null);
                return ConversionOutcome.Empty;
            }

            ConversionOutcome outcome = await _engine.ConvertAsync(text, ct);
            if (!outcome.IsSuccess)
            {
                NotifyFailure(outcome);
                return outcome;
            }

            var culture = _engine.Culture;
            string from = outcome.Source?.Value ?? outcome.Lines[0].Currency.Value;
            _notifier.Show(new ConversionNotification(
                ConversionTexts.Equation(outcome, culture),
                ConversionTexts.Details(outcome, _texts, culture),
                new ActivationRequest(from, outcome.Target!.Value.Value)));

            if (options.CopyResult && CopyTextBuilder.Amount(outcome.Total, CopyCulture.Resolve(culture, _preferences.Current?.CopyDecimalSeparator ?? CopyDecimalSeparator.Automatic)) is { } copy)
            {
                _clipboard.SetText(copy);
            }
            if (_recorder is not null) await _recorder.RecordAsync(outcome, ConversionOrigin.Clipboard);
            return outcome;
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    /// <summary>Text to convert: trimmed, one line, at most <see cref="MaxTextLength"/> characters; null otherwise.</summary>
    internal static string? Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        string trimmed = text.Trim();
        if (trimmed.Length > MaxTextLength || trimmed.AsSpan().IndexOfAny('\r', '\n') >= 0) return null;
        return trimmed;
    }

    private void NotifyFailure(ConversionOutcome? outcome)
    {
        // A dated query or a missing rate has a precise message; anything else "doesn't contain an amount".
        string? body = outcome?.Error is { } error && IsSpecific(error)
            ? ConversionTexts.Error(outcome, _texts, _engine.Culture, _engine.Today)
            : null;
        _notifier.Show(new ConversionNotification(_texts.NothingToConvert, body ?? _texts.ClipboardNoAmount, null));
    }

    private static bool IsSpecific(Palette.PaletteErrorKind error) => error is
        Palette.PaletteErrorKind.InvalidDate or Palette.PaletteErrorKind.DateInFuture or Palette.PaletteErrorKind.DateTooOld
        or Palette.PaletteErrorKind.MissingDatedRate or Palette.PaletteErrorKind.MissingRate
        or Palette.PaletteErrorKind.AmountTooHigh or Palette.PaletteErrorKind.DivisionByZero;

    private async Task SafeConvertAsync()
    {
        try
        {
            await ConvertAsync();
        }
#pragma warning disable CA1031 // Fire-and-forget from the hotkey: a failure must never bring the app down.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"ClipboardConversionController: conversion failed: {ex.GetType().Name}");
        }
    }

    private string? SafeGetText()
    {
        try
        {
            return _reader.TryGetText();
        }
#pragma warning disable CA1031 // Clipboard held by another app: nothing to convert.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"ClipboardConversionController: clipboard unavailable: {ex.GetType().Name}");
            return null;
        }
    }

    private void SafeCopySelection()
    {
        try
        {
            _reader.TryCopySelection(SelectionTimeout);
        }
#pragma warning disable CA1031 // No selection copied: the current clipboard text is converted.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"ClipboardConversionController: selection copy failed: {ex.GetType().Name}");
        }
    }
}
