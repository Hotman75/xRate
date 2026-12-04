using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Localization;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// "Language" setting (docs/v2/PHASE8.md T9, §2.1 and §2.3): "System default" followed by the 7 languages under their
/// native name (<see cref="LanguageCatalog"/>). A choice writes <see cref="AppPreferences.LanguageOverride"/> through
/// the single preferences write point (nothing in demo); it applies at the next launch, hence
/// <see cref="IsRestartRequired"/> while the choice differs from the language in use. A change made elsewhere
/// (backup import, other window) is re-read without rewriting.
/// </summary>
public sealed partial class LanguageViewModel : ObservableObject, IDisposable
{
    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task> _updatePreferences;
    private readonly IUiDispatcher _dispatcher;
    private readonly bool _isDemo;
    private readonly string? _languageInUse;
    private bool _syncing;
    private int _pendingWrites; // writes in progress (Interlocked: Changed may be raised on another thread)
    private bool _disposed;

    /// <summary>Language in use = <c>LanguageOverride</c> of the preferences at construction (read at launch).</summary>
    public LanguageViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        IAppTexts texts,
        bool isDemo)
        : this(preferences, updatePreferences, dispatcher, texts, isDemo, preferences?.Current.LanguageOverride)
    {
    }

    /// <param name="preferences">Preferences read and change notification.</param>
    /// <param name="updatePreferences">Single preferences write point (PreferencesUpdater.UpdateAsync app-side).</param>
    /// <param name="dispatcher">UI thread (preference changes may come from elsewhere).</param>
    /// <param name="texts">"System default" and the restart message.</param>
    /// <param name="isDemo">Demo: the choice is shown but never written.</param>
    /// <param name="languageInUse">Override applied at launch (preferences, or demo <c>--lang</c>); null = system
    /// default. In demo it is also the initial choice (demo preferences do not carry <c>--lang</c>).</param>
    public LanguageViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        IAppTexts texts,
        bool isDemo,
        string? languageInUse)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(updatePreferences);
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(texts);
        _preferences = preferences;
        _updatePreferences = updatePreferences;
        _dispatcher = dispatcher;
        _isDemo = isDemo;
        _languageInUse = Normalize(languageInUse);

        RestartText = texts.LanguageRestartRequired;
        Options = [new LanguageOption(null, texts.LanguageSystemDefault), .. LanguageCatalog.All.Select(l => new LanguageOption(l.Tag, l.NativeName))];
        _syncing = true;
        SelectedOption = Options[0];
        _syncing = false;

        if (_isDemo) Apply(_languageInUse);
        else LoadFrom(_preferences.Current);
        _preferences.Changed += OnPreferencesChanged;
    }

    /// <summary>"System default" then the 7 languages (native names), in display order.</summary>
    public IReadOnlyList<LanguageOption> Options { get; }

    /// <summary>Current choice (one of <see cref="Options"/>); setting it writes the preference.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRestartRequired), nameof(SelectedIndex))]
    public partial LanguageOption SelectedOption { get; set; }

    /// <summary>Index of <see cref="SelectedOption"/> in <see cref="Options"/>; setting it selects that option
    /// (ignored when out of range).</summary>
    public int SelectedIndex
    {
        get => IndexOf(SelectedOption);
        set
        {
            if (value >= 0 && value < Options.Count) SelectedOption = Options[value];
        }
    }

    /// <summary>The choice differs from the language in use: <see cref="RestartText"/> is shown.</summary>
    public bool IsRestartRequired => !string.Equals(SelectedOption.Tag, _languageInUse, StringComparison.Ordinal);

    /// <summary>"Restart xRate to apply the language."</summary>
    public string RestartText { get; }

    /// <summary>Task of the last write started (tests, wait before closing).</summary>
    internal Task LastWrite { get; private set; } = Task.CompletedTask;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _preferences.Changed -= OnPreferencesChanged;
    }

    partial void OnSelectedOptionChanged(LanguageOption value)
    {
        if (_syncing || _isDemo || _disposed) return;
        string? tag = value.Tag;
        LastWrite = WriteAsync(p => p.LanguageOverride = tag);
    }

    private async Task WriteAsync(Action<AppPreferences> mutate)
    {
        Interlocked.Increment(ref _pendingWrites);
        bool failed = false;
        try
        {
            await _updatePreferences(mutate);
        }
#pragma warning disable CA1031 // A failed write must never reach the UI thread: the saved value is shown again.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"LanguageViewModel: language not saved ({ex.GetType().Name}: {ex.Message}).");
            failed = true;
        }
        finally
        {
            Interlocked.Decrement(ref _pendingWrites);
        }

        // Changes seen during the writes were ignored (they would bring back an older choice): resync once at the
        // end of the last write, or after a failure to show what is really saved.
        if (failed || Volatile.Read(ref _pendingWrites) == 0) Reload();
    }

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        if (_isDemo || Volatile.Read(ref _pendingWrites) > 0) return;
        if (_dispatcher.HasThreadAccess) Reload();
        else _dispatcher.Post(Reload);
    }

    private void Reload()
    {
        if (!_disposed && !_isDemo) LoadFrom(_preferences.Current);
    }

    private void LoadFrom(AppPreferences p) => Apply(Normalize(p.LanguageOverride));

    /// <summary>Selects the option of <paramref name="tag"/> (catalog tag or null) without writing.</summary>
    private void Apply(string? tag)
    {
        _syncing = true;
        try
        {
            SelectedOption = Options.FirstOrDefault(o => string.Equals(o.Tag, tag, StringComparison.Ordinal)) ?? Options[0];
        }
        finally
        {
            _syncing = false;
        }
    }

    private int IndexOf(LanguageOption option)
    {
        for (int i = 0; i < Options.Count; i++)
        {
            if (ReferenceEquals(Options[i], option) || Options[i] == option) return i;
        }
        return -1;
    }

    /// <summary>Catalog tag of <paramref name="languageOverride"/> ("fr" → "fr-FR"); null when blank or not offered
    /// (Windows then falls back on the default language, as for "System default").</summary>
    private static string? Normalize(string? languageOverride) => LanguageCatalog.Find(languageOverride)?.Tag;
}
