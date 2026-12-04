using System;
using System.Collections.Generic;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;
using xRateExt.Hosting;
using xRateExt.Items;

namespace xRateExt.Pages;

/// <summary>
/// Lot E (E3): conversions recorded by the app (conversions.json), read only, re-read each time the page shows its
/// items (<see cref="xRate.Core.Conversions.IConversionHistoryReader"/>; the extension never records nor clears them).
/// </summary>
internal sealed partial class RecentConversionsPage : ListPage
{
    private readonly PaletteHost _host;
    private readonly PaletteComposition _composition;
    private readonly object _gate = new();
    private ListItemFactory? _factory;

    public RecentConversionsPage(PaletteHost host, PaletteComposition composition)
    {
        _host = host;
        _composition = composition;

        this.Id = ExtensionIdentity.RecentConversionsCommandId;
        this.Name = host.Texts.RecentConversions;
        this.Title = host.Texts.RecentConversions;
        this.Icon = new IconInfo("\uE81C");
    }

    public override IListItem[] GetItems()
    {
        try
        {
            lock (_gate)
            {
                _factory ??= _composition.CreateItemFactory(() => RaiseItemsChanged());
                PaletteContext context = _host.CreateContext();
                IReadOnlyList<PaletteRow> rows = RecentConversionsRowComposer.Build(_host.Services.ConversionHistoryReader.Read(), context);

                var items = new IListItem[rows.Count];
                for (int i = 0; i < rows.Count; i++) items[i] = _factory.Create(rows[i]);
                return items;
            }
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Recent conversions failed: {ex.Message}");
            return [];
        }
    }
}
