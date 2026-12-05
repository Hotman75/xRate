using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Helpers;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Single copy point of the main screen: puts the text on the clipboard, then shows and announces
/// "Copied" for <see cref="VisibleFor"/>.
/// </summary>
public sealed partial class CopyFeedbackViewModel : ObservableObject, IDisposable
{
    /// <summary>How long the "Copied" confirmation stays visible.</summary>
    public static readonly TimeSpan VisibleFor = TimeSpan.FromSeconds(2);

    private readonly IClipboardService _clipboard;
    private readonly IAppTexts _texts;
    private readonly IAnnouncer _announcer;
    private readonly IUiDispatcher _dispatcher;
    private readonly TimeProvider _time;
    private readonly IPreferencesService? _preferences;
    private ITimer? _hideTimer;
    private int _generation;

    public CopyFeedbackViewModel(
        IClipboardService clipboard,
        IAppTexts texts,
        IAnnouncer announcer,
        IUiDispatcher dispatcher,
        TimeProvider time)
    {
        _clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _announcer = announcer ?? throw new ArgumentNullException(nameof(announcer));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    /// <summary>
    /// Same, with the preferences whose <see cref="AppPreferences.CopyDecimalSeparator"/> sets the decimal separator of
    /// the formatted copies (<see cref="Culture"/>, <see cref="CultureFor"/>); null: the display culture's separator.
    /// </summary>
    public CopyFeedbackViewModel(
        IClipboardService clipboard,
        IAppTexts texts,
        IAnnouncer announcer,
        IUiDispatcher dispatcher,
        TimeProvider time,
        IPreferencesService? preferences)
        : this(clipboard, texts, announcer, dispatcher, time)
    {
        _preferences = preferences;
    }

    /// <summary>
    /// Culture of the formatted copies of the main screen: <see cref="UserCulture.Current"/> with the decimal separator
    /// of the preferences.
    /// </summary>
    public CultureInfo Culture => CultureFor(UserCulture.Current);

    /// <summary>
    /// Culture of a formatted copy whose display culture is <paramref name="display"/>: the decimal separator of the
    /// preferences applied (<see cref="CopyCulture.Resolve"/>), read at each copy so that a change applies at once.
    /// </summary>
    public CultureInfo CultureFor(CultureInfo display) =>
        CopyCulture.Resolve(display, _preferences?.Current?.CopyDecimalSeparator ?? CopyDecimalSeparator.Automatic);

    /// <summary>Raised after each copy, with the copied text.</summary>
    public event EventHandler<string>? Copied;

    /// <summary>True while "Copied" is shown.</summary>
    [ObservableProperty]
    public partial bool IsVisible { get; private set; }

    /// <summary>Confirmation text ("Copied").</summary>
    [ObservableProperty]
    public partial string Message { get; private set; } = string.Empty;

    /// <summary>Copies <paramref name="text"/>; false (nothing copied) when it is null or empty.</summary>
    public bool Copy(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;

        _clipboard.SetText(text);
        Message = _texts.Copied;
        IsVisible = true;
        _announcer.Announce(_texts.Copied);
        Copied?.Invoke(this, text);
        RestartHideTimer();
        return true;
    }

    public void Dispose()
    {
        _hideTimer?.Dispose();
        _hideTimer = null;
    }

    private void RestartHideTimer()
    {
        int generation = ++_generation;
        _hideTimer?.Dispose();
        _hideTimer = _time.CreateTimer(
            _ => _dispatcher.Post(() => Hide(generation)),
            null,
            VisibleFor,
            Timeout.InfiniteTimeSpan);
    }

    private void Hide(int generation)
    {
        // A newer copy restarted the delay.
        if (generation != _generation) return;
        IsVisible = false;
    }
}
