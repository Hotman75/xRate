using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// « Set custom rate… » of a favorite (phase 7b §2.1): NumberBox « 1 EUR = … USD », « Use market rate ».
/// A pair is stored once whatever its direction (the inverse uses 1 / rate); at most
/// <see cref="AppPreferences.MaxCustomRates"/> pairs. Written through the preferences updater.
/// </summary>
public sealed partial class CustomRateViewModel : ObservableObject
{
    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task> _updatePreferences;
    private readonly IAppTexts _texts;
    private readonly CultureInfo _culture;

    /// <param name="preferences">Reading of the preferences.</param>
    /// <param name="updatePreferences">Single write point (PreferencesUpdater.UpdateAsync).</param>
    /// <param name="texts">App texts.</param>
    /// <param name="base">Base currency (« 1 EUR = »).</param>
    /// <param name="quote">Quote currency (« … USD »).</param>
    /// <param name="marketRate">Market rate of the pair (placeholder of the NumberBox); null when unknown.</param>
    /// <param name="culture">Culture of the rate texts; null = <see cref="UserCulture.Current"/>.</param>
    public CustomRateViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        IAppTexts texts,
        CurrencyCode @base,
        CurrencyCode quote,
        double? marketRate,
        CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(updatePreferences);
        ArgumentNullException.ThrowIfNull(texts);
        if (@base == quote) throw new ArgumentException("A custom rate needs two different currencies.", nameof(quote));
        _preferences = preferences;
        _updatePreferences = updatePreferences;
        _texts = texts;
        _culture = culture ?? UserCulture.Current;
        Base = @base;
        Quote = quote;
        MarketRate = marketRate is { } m && double.IsFinite(m) && m > 0 ? m : null;

        double? current = Find(preferences.Current, @base, quote);
        HasCustomRate = current is not null;
        Rate = current ?? double.NaN;
    }

    /// <summary>Base currency.</summary>
    public CurrencyCode Base { get; }

    /// <summary>Quote currency.</summary>
    public CurrencyCode Quote { get; }

    /// <summary>Market rate (1 base = … quote); null when unknown.</summary>
    public double? MarketRate { get; }

    /// <summary>« 1 EUR = ».</summary>
    public string PrefixText => $"1 {Base.Value} =";

    /// <summary>« USD ».</summary>
    public string SuffixText => Quote.Value;

    /// <summary>Market rate as placeholder (« 1.0842 »); empty when unknown.</summary>
    public string MarketRateText => MarketRate is { } m ? AmountFormatter.FormatRate(m, _culture) : string.Empty;

    /// <summary>« Set custom rate… ».</summary>
    public string TitleText => _texts.SetCustomRate;

    /// <summary>« Use market rate ».</summary>
    public string UseMarketRateText => _texts.UseMarketRate;

    /// <summary>Rate typed (NaN = empty NumberBox).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSave))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial double Rate { get; set; }

    /// <summary>The pair has a custom rate (« Use market rate » enabled).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLimitReached), nameof(CanSave))]
    [NotifyCanExecuteChangedFor(nameof(UseMarketRateCommand), nameof(SaveCommand))]
    public partial bool HasCustomRate { get; private set; }

    /// <summary>24 pairs already have a custom rate and this one has none: a new one can't be added.</summary>
    public bool IsLimitReached =>
        !HasCustomRate && (_preferences.Current.CustomRates?.Count ?? 0) >= AppPreferences.MaxCustomRates;

    /// <summary>The rate typed can be saved (finite, &gt; 0, limit not reached).</summary>
    public bool CanSave => double.IsFinite(Rate) && Rate > 0 && !IsLimitReached;

    /// <summary>Custom rate of the pair in <paramref name="p"/> (1 <paramref name="base"/> = … <paramref name="quote"/>); null when none.</summary>
    public static double? Find(AppPreferences p, CurrencyCode @base, CurrencyCode quote)
    {
        ArgumentNullException.ThrowIfNull(p);
        foreach (var r in p.CustomRates ?? [])
        {
            if (r is null || !double.IsFinite(r.Rate) || r.Rate <= 0) continue;
            if (Same(r.Base, @base) && Same(r.Quote, quote)) return r.Rate;
            if (Same(r.Base, quote) && Same(r.Quote, @base)) return 1 / r.Rate;
        }
        return null;
    }

    /// <summary>Saves the rate typed (replaces the pair in either direction); false when refused or not written.</summary>
    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task<bool> SaveAsync()
    {
        if (!CanSave) return false;
        double rate = Rate;
        bool added = false;
        bool written = await WriteAsync(p =>
        {
            var list = p.CustomRates ?? [];
            list.RemoveAll(r => IsPair(r));
            if (list.Count >= AppPreferences.MaxCustomRates)
            {
                p.CustomRates = list;
                return;
            }
            list.Add(new CustomRatePreference { Base = Base.Value, Quote = Quote.Value, Rate = rate });
            p.CustomRates = list;
            added = true;
        });
        if (written && added) HasCustomRate = true;
        return written && added;
    }

    /// <summary>« Use market rate »: removes the custom rate of the pair.</summary>
    [RelayCommand(CanExecute = nameof(HasCustomRate))]
    private async Task<bool> UseMarketRateAsync()
    {
        bool written = await WriteAsync(p => p.CustomRates?.RemoveAll(r => IsPair(r)));
        if (!written) return false;
        HasCustomRate = false;
        Rate = double.NaN;
        return true;
    }

    private bool IsPair(CustomRatePreference? r) =>
        r is null
        || (Same(r.Base, Base) && Same(r.Quote, Quote))
        || (Same(r.Base, Quote) && Same(r.Quote, Base));

    private static bool Same(string? code, CurrencyCode expected) =>
        string.Equals(code, expected.Value, StringComparison.OrdinalIgnoreCase);

    private async Task<bool> WriteAsync(Action<AppPreferences> mutate)
    {
        try
        {
            await _updatePreferences(mutate);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"CustomRateViewModel: not written: {ex.Message}");
            return false;
        }
    }
}
