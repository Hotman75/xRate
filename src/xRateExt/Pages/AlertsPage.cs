using System;
using System.Collections.Generic;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;
using xRateExt.Helpers;
using xRateExt.Hosting;
using xRateExt.Items;

namespace xRateExt.Pages;

/// <summary>
/// Rate alerts of the app (alerts.json), read only, re-read each time the page shows its items
/// (<see cref="xRate.Core.Alerts.IAlertListReader"/>: never written, a corrupted file is left to the app), with the
/// current rate from the shared cache; last row "Create an alert in xRate" opens the app.
/// </summary>
internal sealed partial class AlertsPage : ListPage
{
    private readonly PaletteHost _host;
    private readonly PaletteComposition _composition;
    private readonly object _gate = new();
    private ListItemFactory? _factory;

    public AlertsPage(PaletteHost host, PaletteComposition composition)
    {
        _host = host;
        _composition = composition;

        this.Id = ExtensionIdentity.AlertsCommandId;
        this.Name = host.Texts.RateAlerts;
        this.Title = host.Texts.RateAlerts;
        this.Icon = new IconInfo("\uEA8F");
        this.AccentColor = BrandAccent.Color;
        // Empty list or no search match: sentence, hint and "Create an alert in xRate".
        this.EmptyContent = EmptyContentFactory.Create(
            PaletteEmptyStates.Alerts(host.Texts), new LaunchAppCommand(host.Texts) { Name = host.Texts.CreateAlertInXRate });
    }

    public override IListItem[] GetItems()
    {
        try
        {
            lock (_gate)
            {
                _factory ??= _composition.CreateItemFactory(() => RaiseItemsChanged());
                PaletteContext context = _host.CreateContext();
                IReadOnlyList<PaletteRow> rows = AlertsRowComposer.Build(_host.Services.AlertsReader.Read(), context, CachedRate);

                var items = new IListItem[rows.Count];
                for (int i = 0; i < rows.Count; i++) items[i] = _factory.Create(rows[i]);
                return items;
            }
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Rate alerts failed: {ex.Message}");
            return [];
        }
    }

    /// <summary>Rate from the shared cache only (no network).</summary>
    private double? CachedRate(string from, string to) =>
        _host.Rates.GetCachedConversion(from, to)?.Rates is { Length: > 0 } rates ? rates[0].Rate : null;
}
