using System;
using System.Globalization;
using Microsoft.CommandPalette.Extensions;
using xRate.Core.Models;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Details;
using xRateExt.Hosting;
using xRateExt.Items;

namespace xRateExt.DetailsPane;

/// <summary>
/// Details pane of the conversion and favorite rows: <see cref="PaletteDetailsComposer"/> over the sync state and the
/// in-memory 30-day series (<see cref="PairSeriesCache"/>, fetched in the background then redrawn). Never blocks, never
/// throws: a failure gives no pane. Hero image: the given <see cref="IPairHeroProvider"/>, otherwise the 30-day chart
/// (or the banner while there is no series) rendered by <see cref="PairHeroCache"/> from the series in memory.
/// </summary>
internal sealed class PaletteDetailsProvider
{
    private readonly PaletteHost _host;
    private readonly PairSeriesCache _series;
    private readonly IPairHeroProvider _heroes;
    private readonly PairHeroCache? _ownHeroes;

    /// <param name="host">Context, clock and history service.</param>
    /// <param name="redraw">Redraw of the page once a series is loaded.</param>
    /// <param name="heroes">Hero images of the pairs; null: the built-in chart renderer (<see cref="PairHeroCache"/>).</param>
    public PaletteDetailsProvider(PaletteHost host, Action redraw, IPairHeroProvider? heroes = null)
    {
        _host = host;
        _series = new PairSeriesCache(() => host.Services.History, redraw);
        _ownHeroes = heroes is null ? new PairHeroCache(_series.Peek, () => host.Today, redraw) : null;
        _heroes = heroes ?? _ownHeroes!;
    }

    /// <summary>Pane of <paramref name="seed"/>; null when it cannot be built.</summary>
    public IDetails? Create(PaletteDetailsSeed seed, ConversionResult? sync)
    {
        try
        {
            // A dated conversion shows no 7 / 30-day window: no series needed.
            var series = seed.AsOf is null ? _series.TryGet(seed.From, seed.To) : null;
            var data = new PaletteDetailsData(sync, series, DateTime.UtcNow, _host.Today);
            // Culture and texts only: no default pair needed, so no settings file is checked per row.
            var context = new PaletteContext(CultureInfo.CurrentCulture, default, default, _host.Texts);
            PaletteDetails details = PaletteDetailsComposer.Build(seed, data, context);
            return DetailsMapper.Map(details, _heroes);
        }
#pragma warning disable CA1031 // The pane is optional: never let it break the list.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Details pane failed: {ex.Message}");
            return null;
        }
    }

    /// <summary>Forgets the series (after a successful "Refresh rates").</summary>
    public void Invalidate()
    {
        _series.Invalidate();
        _ownHeroes?.Invalidate();
    }
}
