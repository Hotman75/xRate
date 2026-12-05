using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Rates.Adjustments;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// "Fees" (menu "..." of the source card and settings section). "Fee" in % (-25 to +25) and
/// "Preset" None / Visa 0.4 / Mastercard 0.3 / Bank 2.5 / Custom, hint "Typical values. Check your bank's terms.".
/// Choosing a preset sets its percent; typing a percent selects the matching preset (Custom otherwise); 0 or None
/// turns the fee off. Each change is written through the preferences updater; a change made elsewhere is read
/// back without being written again.
/// </summary>
public sealed partial class FeesViewModel : ObservableObject, IDisposable
{
    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task> _updatePreferences;
    private readonly IUiDispatcher _dispatcher;
    private readonly IAppTexts _texts;
    private bool _syncing;
    private bool _disposed;

    /// <param name="preferences">Reading of the preferences and change notifications.</param>
    /// <param name="updatePreferences">Single write point (PreferencesUpdater.UpdateAsync).</param>
    /// <param name="dispatcher">UI thread.</param>
    /// <param name="texts">App texts.</param>
    public FeesViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IUiDispatcher dispatcher,
        IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(updatePreferences);
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(texts);
        _preferences = preferences;
        _updatePreferences = updatePreferences;
        _dispatcher = dispatcher;
        _texts = texts;

        LoadFrom(_preferences.Current);
        _preferences.Changed += OnPreferencesChanged;
    }

    /// <summary>Presets in display order.</summary>
    public static IReadOnlyList<FeePreset> Presets { get; } =
        [FeePreset.None, FeePreset.Visa, FeePreset.Mastercard, FeePreset.Bank, FeePreset.Custom];

    /// <summary>Lowest fee of the NumberBox.</summary>
    public static double MinPercent => FeePreferences.MinPercent;

    /// <summary>Highest fee of the NumberBox.</summary>
    public static double MaxPercent => FeePreferences.MaxPercent;

    /// <summary>Fee in percent (NaN from an empty NumberBox reads as 0; clamped to −25..+25).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEnabled))]
    [NotifyCanExecuteChangedFor(nameof(ClearCommand))]
    public partial double FeePercent { get; set; }

    /// <summary>Preset selected.</summary>
    [ObservableProperty]
    public partial FeePreset Preset { get; set; }

    /// <summary>A fee applies to the amounts.</summary>
    public bool IsEnabled => FeePercent != 0;

    /// <summary>"Fees".</summary>
    public string HeaderText => _texts.FeesHeader;

    /// <summary>"Fee".</summary>
    public string FeeText => _texts.Fee;

    /// <summary>"Preset".</summary>
    public string PresetLabelText => _texts.FeePresetLabel;

    /// <summary>"Typical values. Check your bank's terms.".</summary>
    public string HintText => _texts.FeeHint;

    /// <summary>Name of a preset in the list ("Visa", "None"...).</summary>
    public string PresetName(FeePreset preset) => _texts.FeePresetName(preset);

    /// <summary>"Check your bank's fee" block shown under the fees (null: hidden). Disposed with this ViewModel.</summary>
    [ObservableProperty]
    public partial BankMarkupViewModel? BankCheck { get; set; }

    /// <summary>
    /// Sets a fee in percent as "Custom" ("Use as my fee" of the bank check): clamped to −25..+25, 0 turns the fee
    /// off. Written once.
    /// </summary>
    public void ApplyCustomPercent(double percent)
    {
        double value = Normalize(percent);
        FeePreset preset = value == 0 ? FeePreset.None : FeePreset.Custom;
        Sync(() =>
        {
            FeePercent = value;
            Preset = preset;
        });
        Write(value, preset);
    }

    /// <summary>Last write started (tests).</summary>
    internal Task LastWrite { get; private set; } = Task.CompletedTask;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _preferences.Changed -= OnPreferencesChanged;
        BankCheck?.Dispose();
    }

    /// <summary>Removes the fee ("×" of the "Fee 2.5%" pill).</summary>
    [RelayCommand(CanExecute = nameof(IsEnabled))]
    private void Clear()
    {
        Preset = FeePreset.None;
        FeePercent = 0;
    }

    partial void OnFeePercentChanged(double value)
    {
        if (_syncing) return;
        double percent = Normalize(value);
        if (percent != value)
        {
            // Clamped or NaN: shows the value written (re-enters with _syncing set).
            Sync(() => FeePercent = percent);
        }
        FeePreset preset = FeePresets.PresetOf(percent);
        // "Custom" chosen then a percent typed: stays Custom unless the value is exactly a known preset.
        if (!(preset == FeePreset.Custom && Preset == FeePreset.Custom)) Sync(() => Preset = preset);
        Write(percent, preset);
    }

    partial void OnPresetChanged(FeePreset value)
    {
        if (_syncing) return;
        double percent = value switch
        {
            FeePreset.None => 0,
            FeePreset.Custom => FeePercent,
            _ => FeePresets.PercentOf(value) ?? 0,
        };
        Sync(() => FeePercent = percent);
        Write(percent, value);
    }

    private static double Normalize(double value) =>
        double.IsFinite(value) ? Math.Clamp(value, FeePreferences.MinPercent, FeePreferences.MaxPercent) : 0;

    private void Write(double percent, FeePreset preset)
    {
        if (_disposed) return;
        LastWrite = WriteAsync(p =>
        {
            p.Fees ??= new FeePreferences();
            p.Fees.Percent = percent;
            p.Fees.Preset = preset;
            p.Fees.Enabled = percent != 0;
        });
    }

    private async Task WriteAsync(Action<AppPreferences> mutate)
    {
        try
        {
            await _updatePreferences(mutate);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not written: shows the values really saved.
            Reload();
        }
    }

    private void Sync(Action set)
    {
        bool previous = _syncing;
        _syncing = true;
        try
        {
            set();
        }
        finally
        {
            _syncing = previous;
        }
    }

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.HasThreadAccess) Reload();
        else _dispatcher.Post(Reload);
    }

    private void Reload()
    {
        if (!_disposed) LoadFrom(_preferences.Current);
    }

    private void LoadFrom(AppPreferences p)
    {
        FeePreferences fees = p.Fees ?? new FeePreferences();
        double percent = FeePresets.EffectivePercent(fees);
        FeePreset preset = Enum.IsDefined(fees.Preset) ? fees.Preset : FeePreset.Custom;
        // Disabled: no fee, but "Custom" chosen before typing a percent stays selected.
        if (!fees.Enabled && preset != FeePreset.Custom) preset = FeePreset.None;
        else if (preset == FeePreset.None && percent != 0) preset = FeePresets.PresetOf(percent);
        Sync(() =>
        {
            FeePercent = percent;
            Preset = preset;
        });
    }
}
