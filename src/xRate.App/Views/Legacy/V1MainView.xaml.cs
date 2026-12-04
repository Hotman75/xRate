using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using xRate.App.Helpers;
using xRate.App.Hosting;
using xRate.App.Windowing;
using xRate.Core.Helpers;
using xRate.Core.Models;
using xRate.Core.Services;
using xRate.Presentation.Windowing;

namespace xRate.App.Views.Legacy;

/// <summary>
/// v1.1 interface (two combo boxes + result), moved unchanged from <c>MainWindow</c> in phase 3 (T19).
/// Compiled but never instantiated: the v2 screen is <see cref="MainView"/>. Removing it is part of
/// T20 (R1-R8) and needs approval. The window-bound parts (sizing, placement, theme, title bar,
/// Activated/Closed/AppWindow.Changed) now live in <see cref="AttachToWindow"/>.
/// </summary>
public sealed partial class V1MainView : UserControl
{
    private readonly AppHost _host;
    private Window? _window;
    private readonly IRatesService _currencyService;
    private WindowSizer? _windowSizer;
    private WindowPlacementTracker? _placementTracker;
    private readonly SettingsService _settingsService;
    private UserSettings _settings;

    private string _currentRawFrom = string.Empty;
    private string _currentRawTo = string.Empty;
    private string _currentRawRate = string.Empty;

    private bool _isSwapping = false;
    private bool _isInitializing = true;
    private bool _isUpdatingCombos = false;
    private bool _isUpdating = false;
    private bool _isFromActive = true;

    private CancellationTokenSource? _debounceTimer;

    // "Last sync" row state
    private static readonly TimeSpan SyncTextRefreshInterval = TimeSpan.FromSeconds(30);
    private readonly DispatcherQueue _dispatcherQueue;
    private readonly DispatcherQueueTimer _syncTextTimer;
    private ConversionResult? _currentResult;
    private bool _hasNoRates;
    private bool _isManualRefreshing;
    private DateTime? _lastKnownSyncUtc;
    private bool _isClosed;
    private string _lastAnnouncedSyncState = string.Empty;

    public V1MainView()
    {
        _host = AppHost.Current ?? throw new InvalidOperationException("AppHost.Create must run before V1MainView.");

        this.InitializeComponent();

        UIHelper.SetHandCursor(SwapButton);
        UIHelper.SetHandCursor(CopyFromButton);
        UIHelper.SetHandCursor(CopyToButton);
        UIHelper.SetHandCursor(CopyRateButton);
        UIHelper.SetHandCursor(SetDefaultButton);
        UIHelper.SetHandCursor(ResetDefaultButton);
        UIHelper.SetHandCursor(RefreshButton);

        // Single CurrencyService of the process (shared with the board controller).
        _currencyService = _host.Rates;
        _settingsService = new SettingsService();
        _settings = _settingsService.GetSettings(true);

        _dispatcherQueue = DispatcherQueue;
        _syncTextTimer = _dispatcherQueue.CreateTimer();
        _syncTextTimer.Interval = SyncTextRefreshInterval;
        _syncTextTimer.Tick += SyncTextTimer_Tick;
        _lastKnownSyncUtc = _currencyService.LastSyncUtc;

        LoadCurrencies();
        _isInitializing = false;

        TriggerConversion();
        _currencyService.SyncStateChanged += CurrencyService_SyncStateChanged;
    }

    /// <summary>
    /// Hosts this view as the content of <paramref name="window"/> with the v1.1 window behavior
    /// (sizing, placement, theme, custom title bar, activation refresh, cleanup on close).
    /// </summary>
    public void AttachToWindow(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        _window = window;
        window.Content = this;
        SetupWindow(window);

        window.Activated += MainWindow_Activated;
        window.AppWindow.Changed += AppWindow_Changed;
        window.Closed += MainWindow_Closed;
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        _syncTextTimer.Stop();
        _syncTextTimer.Tick -= SyncTextTimer_Tick;
        _currencyService.SyncStateChanged -= CurrencyService_SyncStateChanged;
        if (_window != null) _window.AppWindow.Changed -= AppWindow_Changed;
        _debounceTimer?.Cancel();
    }

    private void SetupWindow(Window window)
    {
        var prefs = _host.Core.Preferences.Current;

        // Minimum size + saved placement (or default size centered), then placement saved through the shared updater.
        _windowSizer = new WindowSizer(window, WindowSizeSpec.Main);
        _windowSizer.ApplyInitialPlacement(prefs.MainPlacement);

        var updater = _host.PreferencesUpdater;
        _placementTracker = new WindowPlacementTracker(window, placement => updater.UpdateAsync(p => p.MainPlacement = placement));
        _placementTracker.SetKnownPlacement(prefs.MainPlacement);

        // Theme + accent (caption buttons included), shared by every window.
        _host.Appearance.Register(window);
        _host.Appearance.Apply(prefs.Theme, prefs.UseWindowsAccent);

        window.ExtendsContentIntoTitleBar = true;
        window.SetTitleBar(AppTitleBar);
    }

    private void MainWindow_Activated(object sender, WindowActivatedEventArgs args)
    {
        _settings = _settingsService.GetSettings(true);
        CheckDefaultStatus();

        string cFrom = CurrencyMapper.Normalize(FromComboBox.SelectedItem?.ToString() ?? _settings.DefaultFrom);
        string cTo = CurrencyMapper.Normalize(ToComboBox.SelectedItem?.ToString() ?? _settings.DefaultTo);

        var cache = _currencyService.GetCachedConversion(cFrom, cTo);
        bool isStale = cache == null || cache.IsStale;

        if (isStale)
        {
            FetchLatestRate(cFrom, cTo);
        }
    }

    private void LoadCurrencies()
    {
        FromComboBox.ItemsSource = CurrencyMapper.SupportedCurrencies;
        ToComboBox.ItemsSource = CurrencyMapper.SupportedCurrencies;
        SelectCurrencyInCombo(FromComboBox, _settings.DefaultFrom);
        SelectCurrencyInCombo(ToComboBox, _settings.DefaultTo);
    }

    private static bool IsInCurrencyList(string? isoCode) =>
        !string.IsNullOrEmpty(isoCode) && CurrencyMapper.SupportedCurrencies.Any(c => c.IsoCode == isoCode);

    /// <param name="fallbackToFirst">
    /// True for saved defaults (historical behavior: first item when unknown); false for a code typed
    /// by the user, so that an unlisted code never replaces the current selection.
    /// </param>
    private void SelectCurrencyInCombo(ComboBox comboBox, string isoCode, bool fallbackToFirst = true)
    {
        var item = CurrencyMapper.SupportedCurrencies.FirstOrDefault(c => c.IsoCode == isoCode);
        if (item != null) comboBox.SelectedItem = item;
        else if (fallbackToFirst) comboBox.SelectedIndex = 0;
    }

    private void UpdateVisualOverlays()
    {
        if (FromComboBox?.SelectedItem is CurrencyItem fromItem)
        {
            FromClosedIso.Text = fromItem.IsoCode;
            if (fromItem.IsEmoji)
            {
                FromClosedFlag.Visibility = Visibility.Collapsed;
                FromClosedEmoji.Visibility = Visibility.Visible;
                FromClosedEmoji.Text = fromItem.Emoji;
                FromClosedFlag.Source = null;
            }
            else
            {
                FromClosedFlag.Visibility = Visibility.Visible;
                FromClosedEmoji.Visibility = Visibility.Collapsed;
                FromClosedEmoji.Text = string.Empty;
                FromClosedFlag.Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(fromItem.FlagPath));
            }
        }

        if (ToComboBox?.SelectedItem is CurrencyItem toItem)
        {
            ToClosedIso.Text = toItem.IsoCode;
            if (toItem.IsEmoji)
            {
                ToClosedFlag.Visibility = Visibility.Collapsed;
                ToClosedEmoji.Visibility = Visibility.Visible;
                ToClosedEmoji.Text = toItem.Emoji;
                ToClosedFlag.Source = null;
            }
            else
            {
                ToClosedFlag.Visibility = Visibility.Visible;
                ToClosedEmoji.Visibility = Visibility.Collapsed;
                ToClosedEmoji.Text = string.Empty;
                ToClosedFlag.Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(toItem.FlagPath));
            }
        }
    }

    private void FromAmountTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdating || _isInitializing) return;

        if (FromAmountTextBox.FocusState == FocusState.Unfocused) return;

        _isFromActive = true;
        TriggerConversion();
    }

    private void ToAmountTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isUpdating || _isInitializing) return;

        if (ToAmountTextBox.FocusState == FocusState.Unfocused) return;

        _isFromActive = false;
        TriggerConversion();
    }

    private void OnCurrencySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateVisualOverlays();

        if (_isUpdatingCombos || _isInitializing) return;

        _isFromActive = true;

        CheckDefaultStatus();
        TriggerConversion();
    }

    private void SwapButton_Click(object sender, RoutedEventArgs e)
    {
        _isSwapping = true;

        var tempCombo = FromComboBox.SelectedItem;
        FromComboBox.SelectedItem = ToComboBox.SelectedItem;
        ToComboBox.SelectedItem = tempCombo;

        _isFromActive = true;
        _isSwapping = false;

        UpdateVisualOverlays();
        CheckDefaultStatus();
        TriggerConversion();
    }

    private void TriggerConversion()
    {
        if (_isInitializing || _isSwapping || _isUpdating) return;

        TextBox activeBox = _isFromActive ? FromAmountTextBox : ToAmountTextBox;
        ComboBox activeCombo = _isFromActive ? FromComboBox : ToComboBox;

        string input = activeBox.Text;
        var parseStatus = InputParser.TryParse(input, out double amount, out string fromRaw, out string toRaw);

        if (parseStatus == ParseResult.InvalidAmount)
        {
            ShowErrorState(_host.Texts.AmountTooHigh);
            return;
        }

        // The parser also accepts catalog codes (KnownCodesProvider) that this window's lists do not
        // contain: those are ignored, as v1.1 did for any unknown code (selection left unchanged).
        string foundCurrency = IsInCurrencyList(fromRaw) ? fromRaw
            : IsInCurrencyList(toRaw) ? toRaw
            : string.Empty;
        bool hadOnlyUnlistedCodes = string.IsNullOrEmpty(foundCurrency)
            && (!string.IsNullOrEmpty(fromRaw) || !string.IsNullOrEmpty(toRaw));
        if (hadOnlyUnlistedCodes && !input.Any(char.IsDigit))
        {
            // v1.1: neither an amount nor a recognized code => incomplete input.
            parseStatus = ParseResult.Incomplete;
        }

        if (string.IsNullOrWhiteSpace(input) || parseStatus == ParseResult.Incomplete)
        {
            ShowEmptyState();
            string cFrom = CurrencyMapper.Normalize(FromComboBox.SelectedItem?.ToString() ?? _settings.DefaultFrom);
            string cTo = CurrencyMapper.Normalize(ToComboBox.SelectedItem?.ToString() ?? _settings.DefaultTo);

            var cacheEmpty = _currencyService.GetCachedConversion(cFrom, cTo);
            if (cacheEmpty?.Rates is { Length: > 0 } emptyRates)
            {
                SetCurrentResult(cacheEmpty);
                UpdateRateUI(cFrom, cTo, emptyRates[0].Rate);
            }
            else
            {
                SetCurrentResult(null);
                FetchLatestRate(cFrom, cTo);
            }
            return;
        }

        if (!string.IsNullOrEmpty(foundCurrency))
        {
            string currentComboCur = CurrencyMapper.Normalize(activeCombo.SelectedItem?.ToString() ?? string.Empty);
            if (currentComboCur != foundCurrency)
            {
                _isUpdatingCombos = true;
                SelectCurrencyInCombo(activeCombo, foundCurrency, fallbackToFirst: false);
                _isUpdatingCombos = false;
                CheckDefaultStatus();
            }
        }

        string finalFrom = CurrencyMapper.Normalize(FromComboBox.SelectedItem?.ToString() ?? _settings.DefaultFrom);
        string finalTo = CurrencyMapper.Normalize(ToComboBox.SelectedItem?.ToString() ?? _settings.DefaultTo);

        var cache = _currencyService.GetCachedConversion(finalFrom, finalTo);
        double? cachedRate = cache?.Rates is { Length: > 0 } cachedRates ? cachedRates[0].Rate : null;
        if (cachedRate == null) cache = null;
        bool isCacheFresh = cache is { IsStale: false };

        SetCurrentResult(cache);

        if (cachedRate is { } displayedRate)
        {
            UpdateRateUI(finalFrom, finalTo, displayedRate);
        }
        else
        {
            RateTextBlock.Text = "...";
        }

        if (isCacheFresh && cachedRate is { } freshRate)
        {
            _debounceTimer?.Cancel();
            DisplayFinalConversion(amount, finalFrom, finalTo, freshRate);
        }
        else
        {
            if (cache == null) SetResultText("...", isError: false);
            FetchLatestRate(finalFrom, finalTo, amount);
        }
    }

    private void UpdateRateUI(string from, string to, double rate)
    {
        if (rate <= 0) return;
        var displayFormat = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
        displayFormat.NumberGroupSeparator = " ";

        double reverseRate = rate > 0 ? 1.0 / rate : 0;
        _currentRawRate = RateFormatter.FormatRawTrimmed(rate, 4);

        RateTextBlock.Text = $"1 {from} = {RateFormatter.Format(rate, 4, displayFormat)} {to}";
        if (rate > 0)
        {
            RateSubtitleTextBlock.Text = $"1 {to} = {RateFormatter.Format(reverseRate, 4, displayFormat)} {from}";
            RateSubtitleTextBlock.Visibility = Visibility.Visible;
        }
        else RateSubtitleTextBlock.Visibility = Visibility.Collapsed;

        CopyRateButton.Visibility = Visibility.Visible;
    }

    private void DisplayFinalConversion(double inputAmount, string from, string to, double rate)
    {
        double fromAmount, toAmount;

        if (_isFromActive)
        {
            fromAmount = inputAmount;
            toAmount = inputAmount * rate;
        }
        else
        {
            toAmount = inputAmount;
            fromAmount = rate > 0 ? inputAmount / rate : 0;
        }

        var displayFormat = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
        displayFormat.NumberGroupSeparator = " ";

        string formattedFrom = RateFormatter.Format(fromAmount, 2, displayFormat);
        string formattedTo = RateFormatter.Format(toAmount, 2, displayFormat);

        _currentRawFrom = RateFormatter.FormatRaw(fromAmount, 2);
        _currentRawTo = RateFormatter.FormatRaw(toAmount, 2);

        _isUpdating = true;

        if (_isFromActive)
        {
            ToAmountTextBox.Text = RateFormatter.FormatRawTrimmed(toAmount, 4);
        }
        else
        {
            FromAmountTextBox.Text = RateFormatter.FormatRawTrimmed(fromAmount, 4);
        }

        _isUpdating = false;

        SetResultText($"{formattedFrom} {from} = {formattedTo} {to}", isError: false);

        EmptyStatePanel.Visibility = Visibility.Collapsed;
        CopyFromButton.IsEnabled = true;
        CopyToButton.IsEnabled = true;
    }

    private void SetResultText(string text, bool isError)
    {
        ResultTextBlock.Style = (Style)RootGrid.Resources[isError ? "ResultErrorTextStyle" : "ResultTextStyle"];
        bool hasChanged = ResultTextBlock.Text != text || ResultTextBlock.Visibility != Visibility.Visible;
        ResultTextBlock.Text = text;
        ResultTextBlock.Visibility = Visibility.Visible;
        if (hasChanged) AccessibilityHelper.AnnounceLiveRegion(ResultTextBlock);
    }

    private void FetchLatestRate(string from, string to, double? amount = null)
    {
        _debounceTimer?.Cancel();
        _debounceTimer = new CancellationTokenSource();
        var token = _debounceTimer.Token;

        _ = Task.Run(async () => {
            try
            {
                await Task.Delay(400, token);
                if (!token.IsCancellationRequested)
                {
                    var result = await _currencyService.GetConversionAsync(from, to);
                    _dispatcherQueue.TryEnqueue(() =>
                    {
                        if (token.IsCancellationRequested || _isClosed) return;

                        if (result?.Rates is { Length: > 0 } rates)
                        {
                            double rate = rates[0].Rate;
                            SetCurrentResult(result);
                            UpdateRateUI(from, to, rate);
                            // Never call TriggerConversion here: with a stale/missing cache it would
                            // fetch again, and again every ~400 ms.
                            if (amount.HasValue) DisplayFinalConversion(amount.Value, from, to, rate);
                            else ApplyRateToCurrentInput(from, to, rate);
                        }
                        else
                        {
                            SetCurrentResult(null, hasNoRates: true);
                        }
                    });
                }
            }
            catch (OperationCanceledException) { }
        }, token);
    }

    /// <summary>
    /// Applies a freshly received rate to the amount currently typed (if any) without fetching again.
    /// Empty / incomplete input: the rate card is already updated, nothing else to do.
    /// </summary>
    private void ApplyRateToCurrentInput(string from, string to, double rate)
    {
        string currentFrom = CurrencyMapper.Normalize(FromComboBox.SelectedItem?.ToString() ?? _settings.DefaultFrom);
        string currentTo = CurrencyMapper.Normalize(ToComboBox.SelectedItem?.ToString() ?? _settings.DefaultTo);
        if (currentFrom != from || currentTo != to) return;

        string input = (_isFromActive ? FromAmountTextBox : ToAmountTextBox).Text;
        if (string.IsNullOrWhiteSpace(input)) return;

        var parseStatus = InputParser.TryParse(input, out double amount, out _, out _);
        if (parseStatus is ParseResult.AmountOnly or ParseResult.Success)
        {
            DisplayFinalConversion(amount, from, to, rate);
        }
    }

    private void CheckDefaultStatus()
    {
        if (FromComboBox?.SelectedItem == null || ToComboBox?.SelectedItem == null) return;
        string currentFrom = CurrencyMapper.Normalize(FromComboBox.SelectedItem.ToString());
        string currentTo = CurrencyMapper.Normalize(ToComboBox.SelectedItem.ToString());
        bool isNotDefault = (currentFrom != _settings.DefaultFrom || currentTo != _settings.DefaultTo);

        ResetDefaultButton.Visibility = isNotDefault ? Visibility.Visible : Visibility.Collapsed;
        SetDefaultButton.Visibility = isNotDefault ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void SetDefaultButton_Click(object sender, RoutedEventArgs e)
    {
        if (FromComboBox.SelectedItem == null || ToComboBox.SelectedItem == null) return;
        _settings.DefaultFrom = CurrencyMapper.Normalize(FromComboBox.SelectedItem.ToString());
        _settings.DefaultTo = CurrencyMapper.Normalize(ToComboBox.SelectedItem.ToString());
        await _settingsService.SaveSettingsAsync(_settings);
        CheckDefaultStatus();
    }

    private void ResetDefaultButton_Click(object sender, RoutedEventArgs e)
    {
        _isUpdatingCombos = true;
        SelectCurrencyInCombo(FromComboBox, _settings.DefaultFrom);
        SelectCurrencyInCombo(ToComboBox, _settings.DefaultTo);
        _isUpdatingCombos = false;

        _isFromActive = true;
        CheckDefaultStatus();
        TriggerConversion();
    }

    private void CopyFromButton_Click(object sender, RoutedEventArgs e) => ClipboardHelper.Copy(_currentRawFrom);
    private void CopyToButton_Click(object sender, RoutedEventArgs e) => ClipboardHelper.Copy(_currentRawTo);
    private void CopyRateButton_Click(object sender, RoutedEventArgs e) => ClipboardHelper.Copy(_currentRawRate);

    private void ShowEmptyState()
    {
        EmptyStatePanel.Visibility = Visibility.Visible;
        ResultTextBlock.Visibility = Visibility.Collapsed;
        CopyFromButton.IsEnabled = false;
        CopyToButton.IsEnabled = false;

        _isUpdating = true;
        if (_isFromActive) ToAmountTextBox.Text = string.Empty;
        else FromAmountTextBox.Text = string.Empty;
        _isUpdating = false;

        _currentRawFrom = string.Empty;
        _currentRawTo = string.Empty;
    }

    private void ShowErrorState(string message)
    {
        EmptyStatePanel.Visibility = Visibility.Collapsed;
        SetResultText(message, isError: true);
        CopyFromButton.IsEnabled = false;
        CopyToButton.IsEnabled = false;
    }

    // ----- "Last sync" row -----

    private void SetCurrentResult(ConversionResult? result, bool hasNoRates = false)
    {
        _currentResult = result;
        _hasNoRates = result == null && hasNoRates;
        UpdateSyncStatusUI();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshRatesAsync();

    // F5 / Ctrl+R live on RootGrid so they work even when the sync row is hidden.
    private async void RefreshAccelerator_Invoked(Microsoft.UI.Xaml.Input.KeyboardAccelerator sender,
        Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await RefreshRatesAsync();
    }

    private async Task RefreshRatesAsync()
    {
        if (_isManualRefreshing || _isClosed) return;

        _isManualRefreshing = true;
        UpdateSyncStatusUI();
        try
        {
            await _currencyService.ForceRefreshAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Manual refresh failed: {ex.Message}");
        }
        finally
        {
            _isManualRefreshing = false;
        }

        if (_isClosed) return;
        TriggerConversion();
        UpdateSyncStatusUI();
    }

    private void CurrencyService_SyncStateChanged(object? sender, EventArgs e)
    {
        // Raised from any thread (often the thread pool).
        _dispatcherQueue.TryEnqueue(OnSyncStateChanged);
    }

    private void OnSyncStateChanged()
    {
        if (_isClosed) return;

        // A new LastSyncUtc means a refresh published newer rates (IsSyncing may already have
        // changed again by the time this runs, so it is not used to detect the end of a sync).
        DateTime? lastSyncUtc = _currencyService.LastSyncUtc;
        bool hasNewSync = lastSyncUtc != null && lastSyncUtc != _lastKnownSyncUtc;
        _lastKnownSyncUtc = lastSyncUtc;

        // The displayed cached rate is older than the shared cache: recompute from the (now fresh) cache.
        if (hasNewSync && !_isManualRefreshing && _currentResult?.Source == RateSource.Cache)
        {
            TriggerConversion();
        }

        UpdateSyncStatusUI();
    }

    private void SyncTextTimer_Tick(DispatcherQueueTimer sender, object args) => UpdateSyncStatusUI();

    private void AppWindow_Changed(AppWindow sender, AppWindowChangedEventArgs args)
    {
        bool wasRunning = _syncTextTimer.IsRunning;
        UpdateSyncTimerState();
        if (!wasRunning && _syncTextTimer.IsRunning) UpdateSyncStatusUI();
    }

    private void UpdateSyncStatusUI()
    {
        if (_isClosed) return;

        bool isVisible = _hasNoRates || _currentResult is { Source: not RateSource.Identity };
        SyncStatusRow.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;

        if (isVisible)
        {
            bool isSyncing = _isManualRefreshing || _currencyService.IsSyncing;

            // A live result is fresh by definition; cached results follow the latest sync attempt.
            SyncStatus status = _currentResult is { Source: RateSource.Live } live
                ? live.Status
                : _currencyService.LastSyncStatus;

            var view = SyncStatusPresenter.Build(
                hasRates: _currentResult != null,
                isSyncing,
                status,
                _currentResult?.RatesDate,
                _currentResult?.FetchedAtUtc,
                DateTime.UtcNow,
                CultureInfo.CurrentCulture);

            SyncStatusText.Text = view.Text;
            SyncStatusText.Style = (Style)RootGrid.Resources[view.IsVeryStale ? "SyncStatusStaleTextStyle" : "SyncStatusTextStyle"];

            OfflineBadgePanel.Visibility = view.Badge == SyncBadgeKind.None ? Visibility.Collapsed : Visibility.Visible;
            OfflineInfoBadge.Visibility = view.Badge == SyncBadgeKind.Offline ? Visibility.Visible : Visibility.Collapsed;
            ErrorInfoBadge.Visibility = view.Badge == SyncBadgeKind.UpdateFailed ? Visibility.Visible : Visibility.Collapsed;
            OfflineBadgeText.Text = view.Badge == SyncBadgeKind.UpdateFailed ? "Update failed" : "Offline";

            RefreshButton.IsEnabled = !isSyncing;
            SyncProgressRing.Visibility = isSyncing ? Visibility.Visible : Visibility.Collapsed;
            SyncProgressRing.IsActive = isSyncing;

            // Announce state changes only, not the relative time ticking every 30 s.
            string announcedState = $"{isSyncing}|{view.Badge}|{_currentResult != null}";
            if (announcedState != _lastAnnouncedSyncState)
            {
                _lastAnnouncedSyncState = announcedState;
                AccessibilityHelper.AnnounceLiveRegion(SyncStatusText);
            }
        }

        UpdateSyncTimerState();
    }

    private void UpdateSyncTimerState()
    {
        // Without a host window (not attached yet), the view counts as visible.
        var appWindow = _window?.AppWindow;
        bool isMinimized = appWindow?.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized };
        bool shouldRun = !_isClosed
            && SyncStatusRow.Visibility == Visibility.Visible
            && (appWindow?.IsVisible ?? true)
            && !isMinimized;

        if (shouldRun && !_syncTextTimer.IsRunning) _syncTextTimer.Start();
        else if (!shouldRun && _syncTextTimer.IsRunning) _syncTextTimer.Stop();
    }
}