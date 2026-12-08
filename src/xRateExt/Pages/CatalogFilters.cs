using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;

namespace xRateExt.Pages;

/// <summary>
/// Filter drop-down of the "Supported Currencies" page (<see cref="CatalogFilter"/>: All / Fiat / Crypto / Metals /
/// Favorites). The changed callback runs when the host selects another filter.
/// </summary>
internal sealed partial class CatalogFilters : Filters
{
    private readonly IFilterItem[] _filters;
    private readonly Action _changed;

    public CatalogFilters(IPaletteTexts texts, Action changed)
    {
        _changed = changed;
        var options = CatalogFilter.Options(texts);
        _filters = new IFilterItem[options.Count];
        for (int i = 0; i < options.Count; i++)
        {
            _filters[i] = new Filter { Id = options[i].Id, Name = options[i].Name };
        }
        CurrentFilterId = CatalogFilter.AllId;
        PropChanged += OnPropChanged;
    }

    public override IFilterItem[] GetFilters() => _filters;

    private void OnPropChanged(object sender, IPropChangedEventArgs args)
    {
        try
        {
            if (args.PropertyName == nameof(CurrentFilterId)) _changed();
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Catalog filter change failed: {ex.Message}");
        }
    }
}
