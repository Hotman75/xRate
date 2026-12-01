using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRateExt.Hosting;
using xRateExt.Search;

namespace xRateExt.Pages;

/// <summary>
/// Main "xRate" page (v1 class, name and empty Id kept for the in-place upgrade). Thin shell: the query pipeline
/// lives in <see cref="ConversionSearchController"/>, built on first use so that activating the extension does not
/// read any file.
/// </summary>
internal sealed partial class xRateExtPage : DynamicListPage
{
    private readonly Lazy<ConversionSearchController> _controller;

    // Replaced as a whole on each publication: writers come from several threads (search, fetch tasks, sync events).
    private volatile IListItem[] _items = [];

    public xRateExtPage(PaletteHost host, PaletteComposition composition)
    {
        this.Name = "xRate";
        this.Id = ExtensionIdentity.MainCommandId;
        this.Icon = IconHelpers.FromRelativePath("Assets\\icon.png");
        this.PlaceholderText = host.Texts.Placeholder;

        _controller = new Lazy<ConversionSearchController>(() => new ConversionSearchController(
            host,
            composition,
            items => _items = items,
            count => RaiseItemsChanged(count),
            SetLoading));
    }

    public override void UpdateSearchText(string oldSearch, string newSearch)
    {
        try
        {
            Started().Search(newSearch ?? string.Empty);
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"xRate search failed: {ex.Message}");
        }
    }

    public override IListItem[] GetItems()
    {
        try
        {
            Started();
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"xRate start failed: {ex.Message}");
        }
        return _items;
    }

    private ConversionSearchController Started()
    {
        var controller = _controller.Value;
        controller.Start();
        return controller;
    }

    private void SetLoading(bool loading)
    {
        if (IsLoading != loading) IsLoading = loading;
    }
}
