using System;
using System.Diagnostics;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;
using xRateExt.Helpers;
using xRateExt.Hosting;
using xRateExt.Search;

namespace xRateExt.Pages;

/// <summary>
/// "Convert clipboard" page. With an empty search box, the clipboard text (<see cref="ClipboardHelper"/>, noise
/// tolerated: first line, label, amount found in a sentence, <see cref="ClipboardQuery"/>) is read by the shared parser and converted like a typed query (same
/// pipeline as the main page, <see cref="ConversionSearchController"/>); re-read when the page shows its items (at most
/// once a second). A typed search replaces it. Nothing in the clipboard: "Nothing to convert".
/// </summary>
internal sealed partial class ClipboardPage : DynamicListPage
{
    private static readonly TimeSpan ClipboardThrottle = TimeSpan.FromSeconds(1);

    private readonly PaletteHost _host;
    private readonly Lazy<ConversionSearchController> _controller;
    private readonly object _gate = new();
    private readonly Stopwatch _sinceRead = new();

    private volatile IListItem[] _items = [];
    private volatile string _typed = string.Empty;
    private string? _searched; // query last handed to the controller (under _gate)

    public ClipboardPage(PaletteHost host, PaletteComposition composition)
    {
        _host = host;
        this.Id = ExtensionIdentity.ClipboardCommandId;
        this.Name = host.Texts.ConvertClipboard;
        this.Title = host.Texts.ConvertClipboard;
        this.Icon = new IconInfo("\uE77F");
        this.AccentColor = BrandAccent.Color;
        this.PlaceholderText = host.Texts.Placeholder;

        _controller = new Lazy<ConversionSearchController>(() => new ConversionSearchController(
            host,
            composition,
            items => _items = items,
            count => RaiseItemsChanged(count),
            SetLoading,
            replaceQuery: null,
            emptyView: ClipboardRowComposer.Empty));
    }

    public override void UpdateSearchText(string oldSearch, string newSearch)
    {
        try
        {
            _typed = newSearch ?? string.Empty;
            SearchCurrent(forceClipboard: true);
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"Clipboard search failed: {ex.Message}");
        }
    }

    public override IListItem[] GetItems()
    {
        try
        {
            SearchCurrent(forceClipboard: false);
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"Clipboard page failed: {ex.Message}");
        }
        return _items;
    }

    /// <summary>Searches the typed text, or the clipboard query when the box is empty (re-read at most once a second).</summary>
    private void SearchCurrent(bool forceClipboard)
    {
        ConversionSearchController controller = _controller.Value;
        string query;
        lock (_gate)
        {
            if (_typed.Length > 0)
            {
                query = _typed;
            }
            else
            {
                if (!forceClipboard && _searched is not null && _sinceRead.IsRunning && _sinceRead.Elapsed < ClipboardThrottle) return;
                query = ClipboardQuery.Resolve(ReadClipboard(), _host.CreateContext(), _host.Today) ?? string.Empty;
                _sinceRead.Restart();
            }

            if (string.Equals(_searched, query, StringComparison.Ordinal)) return;
            _searched = query;
        }

        // Start() runs the first (empty) search only once; the clipboard query follows.
        controller.Start();
        controller.Search(query);
    }

    private static string? ReadClipboard()
    {
        try
        {
            return ClipboardHelper.GetText();
        }
#pragma warning disable CA1031 // Clipboard busy or holding no text: nothing to convert.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"Clipboard read failed: {ex.Message}");
            return null;
        }
    }

    private void SetLoading(bool loading)
    {
        if (IsLoading != loading) IsLoading = loading;
    }
}
