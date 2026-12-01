using System;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Parsing;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using xRateExt.Helpers;
using xRateExt.Hosting;
using xRateExt.Items;

namespace xRateExt.Fallback;

/// <summary>
/// Conversion shown outside the xRate page, in the Command Palette root results (§2 "Autres"): only a valid
/// conversion that names a currency itself ("100 usd", "1 btc to eur"), computed from the shared cache alone.
/// <see cref="UpdateQuery"/> runs on each keystroke of the root search: no network call, no write.
/// Enter copies the result (same text as "Copy Result").
/// </summary>
internal sealed partial class ConversionFallbackItem : FallbackCommandItem
{
    private static readonly PaletteFavoritesState NoFavorites = new(false, default, [], 0);
    private const long CacheCheckIntervalMs = 2000;

    private readonly PaletteHost _host;
    private readonly object _gate = new();
    private long? _lastCacheCheck; // Environment.TickCount64 of the last cache-file check (null: never); guarded by _gate

    public ConversionFallbackItem(PaletteHost host)
        : base(new NoOpCommand(), host.Texts.FallbackSubtitle, ExtensionIdentity.FallbackCommandId)
    {
        _host = host;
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
                if (!TryShow(query)) Hide();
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

        PaletteContext context = _host.CreateContext();
        PaletteIntent intent = PaletteInterpreter.Interpret(query, context);
        if (intent.Kind != PaletteIntentKind.Convert || !PaletteInterpreter.HasExplicitCurrency(intent)) return false;

        // The app or the extension page may have refreshed rates_all.json since: re-read it (cache only, no network),
        // at most every CacheCheckIntervalMs to keep typing cheap.
        long now = Environment.TickCount64;
        if (_lastCacheCheck is not { } last || now - last >= CacheCheckIntervalMs)
        {
            _lastCacheCheck = now;
            _host.Rates.ReloadCacheIfFileChanged();
        }

        var rates = _host.Acquirer.FromCache(intent, context);
        PaletteComputation computation = PaletteCalculator.Compute(intent, context, rates.Lookup);
        if (computation.Status != QueryEvaluationStatus.Success) return false;

        var rows = ConversionRowComposer.Result(intent, computation, context, NoFavorites);
        if (rows.Count == 0 || rows[0].Kind != PaletteRowKind.Result || rows[0].Primary.Text is not { } copy) return false;

        PaletteRow row = rows[0];
        var (icon, title) = CurrencyIconProvider.Resolve(row.Icon?.Value, row.Title, "\uE94E");
        string separator = context.Texts.Sync.Separator;

        Title = title;
        // Still stale after the reload: tell when the rates date from, as the extension page does.
        string subtitle = row.Subtitle;
        if (rates.Sync is { } sync && sync.IsStaleAt(DateTime.UtcNow))
        {
            subtitle = SyncInfoPresenter.AppendSuffix(subtitle, SyncInfoPresenter.BuildSuffix(sync, context.Texts.Sync), separator);
        }

        Subtitle = string.IsNullOrEmpty(subtitle) ? context.Texts.FallbackSubtitle : $"{subtitle}{separator}{context.Texts.FallbackSubtitle}";
        Icon = icon;
        Command = new CopyTextCommand(copy) { Name = row.Primary.Name };
        return true;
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
