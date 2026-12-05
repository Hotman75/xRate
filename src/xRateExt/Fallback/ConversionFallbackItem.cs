using System;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Parsing;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using xRateExt.Helpers;
using xRateExt.Hosting;
using xRateExt.Items;
using xRateExt.Search;

namespace xRateExt.Fallback;

/// <summary>
/// Conversion shown outside the xRate page, in the Command Palette root results: only a valid
/// conversion that names a currency itself ("100 usd", "1 btc to eur"), computed from the shared cache alone.
/// <see cref="UpdateQuery"/> runs on each keystroke of the root search: no network call, no write.
/// Enter copies the result (same text as "Copy Result").
/// Fee and custom rates of preferences.json applied (named in the subtitle); a dated query is shown only
/// when its dated rates are already in memory, never with today's rate. Those dated rates are fetched in the
/// background once typing pauses (<see cref="FallbackDatedPrefetch"/>), then the item shows the conversion.
/// An empty cache (just installed) triggers one silent background preload (<see cref="PaletteCacheWarmup"/>),
/// after which the current query is shown; the keystrokes themselves stay cache only.
/// Several targets ("100 usd to eur, gbp, jpy"): this item shows the first one, two extra items (slots 1 and 2,
/// stable ids) the 2nd and 3rd ones.
/// </summary>
internal sealed partial class ConversionFallbackItem : FallbackCommandItem
{
    private static readonly PaletteFavoritesState NoFavorites = new(false, default, [], 0);
    private const long CacheCheckIntervalMs = 2000;
    private const long ExtraSlotBudgetMs = 50;

    private readonly PaletteHost _host;
    private readonly int _slot; // 0: first target (v1 item); 1, 2: extra targets
    private readonly object _gate = new();
    private long? _lastCacheCheck; // Environment.TickCount64 of the last cache-file check (null: never); guarded by _gate
    private FallbackDatedPrefetch? _prefetch; // created on the first dated query; guarded by _gate
    private string _query = string.Empty; // current root search; guarded by _gate
    private bool _prefetchScheduled; // set by TryShow; guarded by _gate
    private PaletteCacheWarmup? _warmup; // created on the first conversion query (not in demo); guarded by _gate

    public ConversionFallbackItem(PaletteHost host)
        : this(host, 0, ExtensionIdentity.FallbackCommandId)
    {
    }

    /// <summary>
    /// Item of the target at <paramref name="slot"/> (0: first target, the v1 item; 1 and 2: 2nd and 3rd targets of
    /// "100 usd to eur, gbp, jpy"). An extra slot is hidden without that target, never warms the cache nor prefetches
    /// dated rates, and gives up when the query took more than <see cref="ExtraSlotBudgetMs"/>.
    /// </summary>
    public ConversionFallbackItem(PaletteHost host, int slot, string id)
        : base(new NoOpCommand(), slot == 0 ? host.Texts.FallbackSubtitle : host.Texts.FallbackExtraTarget(slot + 1), id)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        _host = host;
        _slot = slot;
        Title = string.Empty;
        Subtitle = string.Empty;
        Icon = IconHelpers.FromRelativePath("Assets\\icon.png");
    }

    public override void UpdateQuery(string query)
    {
        try
        {
            lock (_gate)
            {
                _query = query ?? string.Empty;
                _prefetchScheduled = false;
                if (!TryShow(query)) Hide();
                if (!_prefetchScheduled) _prefetch?.Cancel();
            }
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Fallback conversion failed: {ex.Message}");
            Hide();
        }
    }

    private bool TryShow(string? query)
    {
        // Most root searches are app or file names: rejected before any disk access.
        if (!PaletteFallbackGate.MayBeConversion(query)) return false;

        long started = Environment.TickCount64;
        PaletteContext context = _host.CreateContext();
        PaletteIntent intent = PaletteInterpreter.Interpret(query, context, _host.Today);
        if (intent.Kind != PaletteIntentKind.Convert || !PaletteInterpreter.HasExplicitCurrency(intent)) return false;
        if (_slot > 0) return TryShowExtraTarget(intent, context, started);

        // The app or the extension page may have refreshed rates_all.json since: re-read it (cache only, no network),
        // at most every CacheCheckIntervalMs to keep typing cheap.
        long now = Environment.TickCount64;
        if (_lastCacheCheck is not { } last || now - last >= CacheCheckIntervalMs)
        {
            _lastCacheCheck = now;
            _host.Rates.ReloadCacheIfFileChanged();

            // Empty cache (just installed, never synced): one silent preload in the background, then OnCacheWarmed.
            if (!_host.Services.IsDemo)
            {
                _warmup ??= new PaletteCacheWarmup(
                    () => _host.Rates.LastSyncUtc is null, ct => _host.Rates.RefreshIfStaleAsync(ct), OnCacheWarmed);
                _warmup.TryStart();
            }
        }

        // Dated query: rates already in memory only (fetched by the page), never today's rate; otherwise hidden.
        var rates = _host.Acquirer.FromCache(intent, context);
        if (rates.AsOf is not null && !rates.IsComplete)
        {
            // Fetched once typing pauses, then shown by OnDatedRatesLoaded.
            _prefetch ??= new FallbackDatedPrefetch(_host.Acquirer, OnDatedRatesLoaded);
            _prefetch.Schedule(query ?? string.Empty, intent, context);
            _prefetchScheduled = true;
            return false;
        }

        var result = AdjustedResult.Compute(intent, context, rates, _host.ReadAdjustment(), NoFavorites);
        if (result.Computation.Status != QueryEvaluationStatus.Success) return false;

        var rows = result.Rows;
        if (rows.Count == 0 || rows[0].Kind != PaletteRowKind.Result || rows[0].Primary.Text is not { } copy) return false;

        Show(rows[0], copy, rates, context);
        return true;
    }

    /// <summary>
    /// Extra slot: the target at <see cref="_slot"/> of a several-target conversion, from the rates already in memory
    /// (no cache reload, no warm-up, no dated prefetch); hidden without it or past <see cref="ExtraSlotBudgetMs"/>.
    /// </summary>
    private bool TryShowExtraTarget(PaletteIntent intent, PaletteContext context, long started)
    {
        if (intent.Query is not { ExtraTargets.Count: > 0 } query || query.ExtraTargets.Count < _slot) return false;

        var rates = _host.Acquirer.FromCache(intent, context);
        if (rates.AsOf is not null && !rates.IsComplete) return false;
        if (Environment.TickCount64 - started > ExtraSlotBudgetMs) return false;

        var result = AdjustedResult.Compute(intent, context, rates, _host.ReadAdjustment(), NoFavorites);
        if (result.Computation.Status != QueryEvaluationStatus.Success || result.TargetRows.Count <= _slot) return false;

        PaletteRow row = result.TargetRows[_slot];
        if (row.Kind != PaletteRowKind.Result || row.Primary.Text is not { } copy) return false;

        Show(row, copy, rates, context);
        return true;
    }

    /// <summary>Shows <paramref name="row"/>: Enter copies <paramref name="copy"/>.</summary>
    private void Show(PaletteRow row, string copy, PaletteRateSet rates, PaletteContext context)
    {
        var (icon, title) = CurrencyIconProvider.Resolve(row.Icon?.Value, row.Title, "\uE94E");
        string separator = context.Texts.Sync.Separator;

        Title = title;
        // Still stale after the reload: tell when the rates date from, as the extension page does.
        string subtitle = row.Subtitle;
        // A fallback item has no tags: fee, custom rate and rate date go to the subtitle.
        foreach (PaletteTag tag in row.Tags) subtitle = string.IsNullOrEmpty(subtitle) ? tag.Text : $"{subtitle}{separator}{tag.Text}";
        if (rates.Sync is { } sync && sync.IsStaleAt(DateTime.UtcNow))
        {
            subtitle = SyncInfoPresenter.AppendSuffix(subtitle, SyncInfoPresenter.BuildSuffix(sync, context.Texts.Sync), separator);
        }

        Subtitle = string.IsNullOrEmpty(subtitle) ? context.Texts.FallbackSubtitle : $"{subtitle}{separator}{context.Texts.FallbackSubtitle}";
        Icon = icon;
        Command = new CopyTextCommand(copy)
        {
            Name = row.Primary.Name,
            Result = CommandResult.ShowToast(new ToastArgs { Message = context.Texts.CopiedToClipboard, Result = CommandResult.Dismiss() }),
        };
    }

    /// <summary>Dated rates of <paramref name="query"/> now in memory; shown if it is still the root search.</summary>
    private void OnDatedRatesLoaded(string query)
    {
        try
        {
            lock (_gate)
            {
                if (!string.Equals(_query, query, StringComparison.Ordinal)) return;
                if (!TryShow(query)) Hide();
            }
        }
#pragma warning disable CA1031 // Background callback.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Fallback dated conversion failed: {ex.Message}");
        }
    }

    /// <summary>The empty cache was preloaded: the current root search is shown if it is a conversion.</summary>
    private void OnCacheWarmed()
    {
        try
        {
            lock (_gate)
            {
                _lastCacheCheck = null; // re-read rates_all.json on this pass
                if (!TryShow(_query)) Hide();
            }
        }
#pragma warning disable CA1031 // Background callback.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Fallback conversion after warm-up failed: {ex.Message}");
        }
    }

    /// <summary>An empty title hides the fallback item.</summary>
    private void Hide()
    {
        if (Title.Length == 0) return;
        Title = string.Empty;
        Subtitle = string.Empty;
        Command = new NoOpCommand();
    }
}
