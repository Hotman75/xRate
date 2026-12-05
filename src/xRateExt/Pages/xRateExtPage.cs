using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRateExt.Helpers;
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

    // Last text searched through UpdateSearchText (SetQuery: search directly if the host did not call it back).
    private volatile string _lastSearch = string.Empty;

    public xRateExtPage(PaletteHost host, PaletteComposition composition)
    {
        this.Name = "xRate";
        this.Id = ExtensionIdentity.MainCommandId;
        this.Icon = IconHelpers.FromRelativePath("Assets\\icon.png");
        this.AccentColor = BrandAccent.Color;
        this.PlaceholderText = host.Texts.Placeholder;
        this.ShowDetails = true; // Details pane of the conversion rows (rate, inverse, 7 / 30 days, amounts table)

        _controller = new Lazy<ConversionSearchController>(() => new ConversionSearchController(
            host,
            composition,
            items => _items = items,
            count => RaiseItemsChanged(count),
            SetLoading,
            replaceQuery: SetQuery));
    }

    public override void UpdateSearchText(string oldSearch, string newSearch)
    {
        try
        {
            _lastSearch = newSearch ?? string.Empty;
            Started().Search(_lastSearch);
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

    /// <summary>
    /// Replaces the search box text ("Swap currencies") and searches it. Setting <see cref="DynamicListPage.SearchText"/>
    /// updates the host box; the search runs here if that did not call <see cref="UpdateSearchText"/> back.
    /// </summary>
    private void SetQuery(string query)
    {
        try
        {
            SearchText = query;
            if (!string.Equals(_lastSearch, query, StringComparison.Ordinal))
            {
                _lastSearch = query;
                Started().Search(query);
            }
        }
#pragma warning disable CA1031 // Called from a command (COM thread).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"xRate query replace failed: {ex.Message}");
        }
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
