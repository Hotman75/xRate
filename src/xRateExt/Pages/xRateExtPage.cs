using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using xRate.Core.Helpers;
using xRate.Core.Models;
using xRate.Core.Services;
using xRateExt.Helpers;

namespace xRateExt.Pages;

internal sealed partial class xRateExtPage : DynamicListPage
{
    // Replaced as a whole on each redraw: writers come from several threads (search, fetch tasks, sync events).
    private volatile List<ListItem> _items = [];
    private readonly CurrencyService _apiService = new();
    private readonly SettingsService _settingsService = new();
    private UserSettings _settings;
    private CancellationTokenSource? _debounceTimer;
    private volatile bool _isFetching;

    // View state, guarded by _viewLock. The generation changes on each new search: a computation
    // only publishes its items if its generation is still the current one.
    private readonly object _viewLock = new();
    private int _generation;
    private string _currentSearch = string.Empty;
    private FinalLayoutState? _lastLayout;

    private readonly LaunchAppCommand _launchCommand = new();
    private readonly ListCurrenciesPage _currenciesPage = new();
    private readonly SettingsPage _settingsPage = new();
    private readonly RefreshRatesCommand _refreshCommand;

    /// <summary>Last conversion shown, kept to redraw it when the sync state changes.</summary>
    private sealed record FinalLayoutState(int Generation, double Amount, string From, string To, ConversionResult Result);

    public xRateExtPage()
    {
        this.Name = "xRate";
        this.Icon = IconHelpers.FromRelativePath("Assets\\icon.png");
        this.PlaceholderText = "Amount <From> <To> (e.g. 100 USD EUR)";

        _refreshCommand = new RefreshRatesCommand(_apiService, RefreshView);

        // The page and its CurrencyService share the same lifetime (single instance held by the provider),
        // so this subscription cannot outlive the page.
        _apiService.SyncStateChanged += OnSyncStateChanged;

        _settings = _settingsService.GetSettings(true);
        UpdateDisplay(string.Empty, CurrentGeneration());
    }

    public override void UpdateSearchText(string oldSearch, string newSearch)
    {
        _settings = _settingsService.GetSettings(true);

        int generation;
        lock (_viewLock)
        {
            _currentSearch = newSearch ?? string.Empty;
            generation = ++_generation;
        }

        if (string.IsNullOrWhiteSpace(newSearch))
        {
            CancelPendingFetch();
            UpdateDisplay(string.Empty, generation);
            return;
        }

        var parseStatus = InputParser.TryParse(newSearch, out double amount, out string fromRaw, out string toRaw);

        if (parseStatus == ParseResult.InvalidAmount)
        {
            CancelPendingFetch();
            var items = new List<ListItem>();
            AddSingleItem(items, "Amount too high", new NoOpCommand(), "\uE783");
            PublishItems(items, generation, layout: null);
            return;
        }

        if (parseStatus == ParseResult.Success || parseStatus == ParseResult.AmountOnly || parseStatus == ParseResult.CurrencyOnly)
        {
            string from = string.IsNullOrEmpty(fromRaw) ? _settings.DefaultFrom : CurrencyMapper.Normalize(fromRaw);
            string to = string.IsNullOrWhiteSpace(toRaw) ? _settings.DefaultTo : CurrencyMapper.Normalize(toRaw);

            var cache = _apiService.GetCachedConversion(from, to);
            bool isCacheFresh = cache != null && !cache.IsStale;

            if (isCacheFresh)
            {
                CancelPendingFetch();
                DisplayFinalLayout(amount, from, to, cache!, generation);
                return;
            }

            UpdateDisplay(newSearch, generation, isFetching: true);

            _debounceTimer?.Cancel();
            _debounceTimer = new CancellationTokenSource();
            var token = _debounceTimer.Token;
            SetFetching(true);

            _ = Task.Run(async () => {
                try
                {
                    await Task.Delay(400, token);
                    if (!token.IsCancellationRequested)
                    {
                        var result = await _apiService.GetConversionAsync(from, to);
                        if (!token.IsCancellationRequested && result != null)
                        {
                            DisplayFinalLayout(amount, from, to, result, generation);
                        }
                    }
                }
                catch (OperationCanceledException) { }
                finally
                {
                    if (!token.IsCancellationRequested) SetFetching(false);
                }
            }, token);
        }
        else
        {
            CancelPendingFetch();
            UpdateDisplay(string.Empty, generation);
        }
    }

    private void UpdateDisplay(string search, int generation, bool isFetching = false, bool allowFetch = true, bool reloadSettings = true)
    {
        var items = new List<ListItem>();
        if (reloadSettings)
        {
            _settings = _settingsService.GetSettings(true);
        }

        if (string.IsNullOrWhiteSpace(search))
        {
            AddSingleItem(items, "Enter Amount...", new NoOpCommand(), "\uE8EF");

            string from = _settings.DefaultFrom;
            string to = _settings.DefaultTo;

            var cache = _apiService.GetCachedConversion(from, to);
            bool isCacheFresh = cache != null && !cache.IsStale;

            if (cache != null && cache.Rates != null && cache.Rates.Any())
            {
                double rate = cache.Rates[0].Rate;
                double reverseRate = rate > 0 ? 1.0 / rate : 0;

                var displayFormat = CreateDisplayFormat();

                string formattedRate = RateFormatter.Format(rate, 4, displayFormat);
                string formattedReverseRate = RateFormatter.Format(reverseRate, 4, displayFormat);

                string reverseSubtitle = rate > 0 ? $"1 {to} = {formattedReverseRate} {from}" : "";

                AddSingleItem(
                    items,
                    $"1 {from} = {formattedRate} {to}",
                    new CopyTextCommand(RateFormatter.FormatRaw(rate, 4)) { Name = "Copy Rate" },
                    "\uE825",
                    SyncInfoPresenter.AppendSuffix(reverseSubtitle, SyncInfoPresenter.BuildSuffix(cache)),
                    targetIso: from,
                    tags: SyncInfoPresenter.BuildTags(cache),
                    withRefresh: true
                );
            }
            else
            {
                AddSingleItem(items, $"1 {from} = ... {to}", new NoOpCommand(), "\uE94E", targetIso: from, withRefresh: true);
            }

            if (!isCacheFresh && allowFetch)
            {
                FetchLatestRateSilently(from, to, generation);
            }
        }
        else
        {
            var parseStatus = InputParser.TryParse(search, out double amount, out string fromRaw, out string toRaw);

            if (parseStatus == ParseResult.Success || parseStatus == ParseResult.AmountOnly || parseStatus == ParseResult.CurrencyOnly)
            {
                string from = string.IsNullOrEmpty(fromRaw) ? _settings.DefaultFrom : CurrencyMapper.Normalize(fromRaw);
                string to = string.IsNullOrWhiteSpace(toRaw) ? _settings.DefaultTo : CurrencyMapper.Normalize(toRaw);

                // While fetching, progress is shown through the page's IsLoading indicator.
                string title = $"{amount} {from} to {to}";
                AddSingleItem(items, title, new NoOpCommand(), "\uE94E", targetIso: to);
            }
            else
            {
                AddSingleItem(items, "Amount Error", new NoOpCommand(), "\uE783");
            }
        }

        PublishItems(items, generation, layout: null);
    }

    private void DisplayFinalLayout(double amount, string from, string to, ConversionResult result, int generation)
    {
        var rateInfo = result.Rates?.FirstOrDefault();
        if (rateInfo == null) return;

        double rate = rateInfo.Rate;
        double finalValue = amount * rate;
        double reverseRate = rate > 0 ? 1.0 / rate : 0;

        var displayFormat = CreateDisplayFormat();

        string formattedAmount = RateFormatter.Format(amount, 2, displayFormat);
        string formattedResult = RateFormatter.Format(finalValue, 2, displayFormat);
        string formattedRate = RateFormatter.Format(rate, 4, displayFormat);
        string formattedReverseRate = RateFormatter.Format(reverseRate, 4, displayFormat);

        var items = new List<ListItem>();

        AddSingleItem(
            items,
            $"{formattedResult} {to}",
            new CopyTextCommand(RateFormatter.FormatRaw(finalValue, 2)) { Name = "Copy Result" },
            "\uE94E",
            $"{formattedAmount} {from} = {formattedResult} {to}",
            targetIso: to,
            withRefresh: true
        );

        string reverseSubtitle = rate > 0 ? $"1 {to} = {formattedReverseRate} {from}" : "";

        AddSingleItem(
            items,
            $"1 {from} = {formattedRate} {to}",
            new CopyTextCommand(RateFormatter.FormatRaw(rate, 4)) { Name = "Copy Rate" },
            "\uE825",
            SyncInfoPresenter.AppendSuffix(reverseSubtitle, SyncInfoPresenter.BuildSuffix(result)),
            targetIso: from,
            tags: SyncInfoPresenter.BuildTags(result),
            withRefresh: true
        );

        PublishItems(items, generation, new FinalLayoutState(generation, amount, from, to, result));
    }

    private void AddSingleItem(
        List<ListItem> items,
        string title,
        ICommand cmd,
        string fallbackGlyph,
        string subtitle = "",
        string targetIso = "",
        ITag[]? tags = null,
        bool withRefresh = false)
    {
        IconInfo finalIcon = new IconInfo(fallbackGlyph);
        string finalTitle = title;

        if (!string.IsNullOrEmpty(targetIso))
        {
            var item = CurrencyMapper.SupportedCurrencies.FirstOrDefault(c =>
                string.Equals(c.IsoCode, targetIso, StringComparison.OrdinalIgnoreCase));

            if (item != null)
            {
                if (item.IsEmoji)
                {
                    finalTitle = $"{item.Emoji} {title}";
                }
                else
                {
                    string fileName = item.FlagPath.Split('/').Last();
                    string relativePath = $"Assets\\Flags\\{fileName}";
                    string fullPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relativePath);

                    if (System.IO.File.Exists(fullPath))
                    {
                        finalIcon = IconHelpers.FromRelativePath(relativePath);
                    }
                }
            }
        }

        var moreCommands = new List<IContextItem> {
            new CommandContextItem(_currenciesPage),
            new CommandContextItem(_settingsPage),
            new CommandContextItem(_launchCommand)
        };

        if (withRefresh)
        {
            moreCommands.Add(new CommandContextItem(_refreshCommand));
        }

        items.Add(new ListItem(cmd)
        {
            Title = finalTitle,
            Subtitle = subtitle,
            Icon = finalIcon,
            Tags = tags ?? [],
            MoreCommands = moreCommands.ToArray()
        });
    }

    private void FetchLatestRateSilently(string from, string to, int generation)
    {
        _debounceTimer?.Cancel();
        _debounceTimer = new CancellationTokenSource();
        var token = _debounceTimer.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                var result = await _apiService.GetConversionAsync(from, to);

                if (!token.IsCancellationRequested && result != null)
                {
                    // No new fetch from here: a still-stale cache (offline) would otherwise loop.
                    UpdateDisplay(string.Empty, generation, allowFetch: false);
                }
            }
            catch (OperationCanceledException) { }
        }, token);
    }

    /// <summary>
    /// Redraws the current view from the latest known data, without triggering any network call
    /// nor re-reading the settings file. Called on sync state changes (any thread) and after a manual refresh.
    /// </summary>
    private void RefreshView()
    {
        try
        {
            int generation;
            string search;
            FinalLayoutState? layout;
            lock (_viewLock)
            {
                generation = _generation;
                search = _currentSearch;
                layout = _lastLayout;
            }

            if (string.IsNullOrWhiteSpace(search))
            {
                UpdateDisplay(string.Empty, generation, allowFetch: false, reloadSettings: false);
            }
            else if (layout is not null && layout.Generation == generation)
            {
                // Prefer the shared cache when it is at least as recent as the result shown.
                var cached = _apiService.GetCachedConversion(layout.From, layout.To);
                bool cacheIsNewer = cached?.FetchedAtUtc is { } cachedAt
                    && (layout.Result.FetchedAtUtc is not { } shownAt || cachedAt >= shownAt);

                DisplayFinalLayout(layout.Amount, layout.From, layout.To, cacheIsNewer ? cached! : layout.Result, generation);
            }
            // Otherwise the current search is still being computed and will publish its own items.
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"View refresh failed: {ex.Message}");
        }

        UpdateLoading();
    }

    private void OnSyncStateChanged(object? sender, EventArgs e) => RefreshView();

    private int CurrentGeneration()
    {
        lock (_viewLock)
        {
            return _generation;
        }
    }

    private void CancelPendingFetch()
    {
        _debounceTimer?.Cancel();
        SetFetching(false);
    }

    private void SetFetching(bool value)
    {
        _isFetching = value;
        UpdateLoading();
    }

    private void UpdateLoading()
    {
        bool loading = _isFetching || _apiService.IsSyncing;
        if (IsLoading != loading) IsLoading = loading;
    }

    /// <summary>
    /// Publishes the items only if <paramref name="generation"/> is still the current one,
    /// so that a late computation never overwrites the result of a newer search.
    /// </summary>
    private void PublishItems(List<ListItem> items, int generation, FinalLayoutState? layout)
    {
        lock (_viewLock)
        {
            if (generation != _generation) return;
            _items = items;
            _lastLayout = layout;
        }

        // Raised outside the lock: the host may call GetItems back synchronously.
        RaiseItemsChanged(items.Count);
    }

    private static NumberFormatInfo CreateDisplayFormat()
    {
        var displayFormat = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
        displayFormat.NumberGroupSeparator = " ";
        return displayFormat;
    }

    public override IListItem[] GetItems() => _items.ToArray();
}
