using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Core.Currencies;
using xRate.Presentation.Palette;
using xRateExt.Helpers;
using xRateExt.Hosting;
using xRateExt.Items;

namespace xRateExt.Pages;

/// <summary>
/// "Supported Currencies" page on the currency catalog (v1 N9 kept: "Code" / "Name · Symbol" header, one row per
/// currency with "Copy ISO Code"; Fiat / Metals / Crypto sections, Favorite / Source tags, Copy name,
/// Add/Remove favorite, Open in xRate). All / Fiat / Crypto / Metals / Favorites filters (<see cref="CatalogFilters"/>). The catalog is refreshed in the background when the page opens.
/// </summary>
internal sealed partial class ListCurrenciesPage : ListPage
{
    /// <summary>Minimum delay between two refresh attempts started by the page.</summary>
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);

    private readonly PaletteHost _host;
    private readonly PaletteComposition _composition;
    private readonly CatalogFilters _filters;
    private readonly object _gate = new();
    private ListItemFactory? _factory;
    private IListItem[]? _items;
    private IReadOnlyList<CurrencyInfo>? _builtFrom;
    private DateTime _lastRefreshUtc = DateTime.MinValue;
    private int _refreshing;
    private bool _subscribed;

    public ListCurrenciesPage(PaletteHost host, PaletteComposition composition)
    {
        _host = host;
        _composition = composition;

        this.Id = ExtensionIdentity.CurrenciesCommandId;
        this.Name = host.Texts.SupportedCurrencies;
        this.Icon = new IconInfo("\uE825");
        this.AccentColor = BrandAccent.Color;
        _filters = new CatalogFilters(host.Texts, Invalidate);
        this.Filters = _filters;
    }

    public override IListItem[] GetItems()
    {
        try
        {
            StartRefresh();
            lock (_gate)
            {
                if (!_subscribed)
                {
                    _factory = _composition.CreateItemFactory(Invalidate);
                    // Page and services share the process lifetime: this subscription cannot outlive the page.
                    _host.FavoritesChanged += OnPreferencesChanged; // favorite tags only (not every app write)
                    _subscribed = true;
                }

                var currencies = _host.Catalog.All;
                if (_items is null || !ReferenceEquals(_builtFrom, currencies))
                {
                    _items = Build(currencies);
                    _builtFrom = currencies;
                }
                return _items;
            }
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Currencies page failed: {ex.Message}");
            return _items ?? [];
        }
    }

    private IListItem[] Build(IReadOnlyList<CurrencyInfo> currencies)
    {
        // "Open in xRate" opens the pair from the source of the app, as the favorites do.
        PaletteFavoritesState favorites = _host.ReadFavorites();
        IReadOnlyList<PaletteRow> rows = CatalogRowComposer.Build(CatalogFilter.Apply(currencies, _filters.CurrentFilterId, favorites), favorites, _host.CreateContext(), favorites.Source);
        // One header per kind of currency (fiat, crypto, metals).
        ListItemFactory factory = _factory!;
        return SectionHeaders.Build(rows, row => factory.Create(row));
    }

    private void OnPreferencesChanged(object? sender, EventArgs e) => Invalidate();

    /// <summary>Drops the built items (favorite tags or catalog changed) and asks the host to read them again.</summary>
    private void Invalidate()
    {
        lock (_gate)
        {
            _items = null;
        }
        RaiseItemsChanged();
    }

    /// <summary><see cref="ICurrencyCatalog.RefreshAsync"/> in the background at most every 5 minutes; redraw if the list changed.</summary>
    private void StartRefresh()
    {
        DateTime now = DateTime.UtcNow;
        lock (_gate)
        {
            if (now - _lastRefreshUtc < RefreshInterval) return;
            _lastRefreshUtc = now;
        }
        if (Interlocked.Exchange(ref _refreshing, 1) != 0) return;

        _ = Task.Run(async () =>
        {
            try
            {
                var before = _host.Catalog.All;
                await _host.Catalog.RefreshAsync(CancellationToken.None).ConfigureAwait(false);
                if (!ReferenceEquals(before, _host.Catalog.All)) Invalidate();
            }
#pragma warning disable CA1031 // Background task: the current list stays.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                System.Diagnostics.Debug.WriteLine($"Catalog refresh failed: {ex.Message}");
            }
            finally
            {
                Volatile.Write(ref _refreshing, 0);
            }
        });
    }
}
