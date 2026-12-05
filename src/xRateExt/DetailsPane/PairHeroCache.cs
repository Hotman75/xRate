using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Palette.Details;
using xRateExt.Items;

namespace xRateExt.DetailsPane;

/// <summary>
/// Hero images of the Details pane (<see cref="IPairHeroProvider"/>): the 30-day chart of the pair rendered by
/// <see cref="HeroImageStore"/> from the series already in memory (<see cref="PairSeriesCache"/>), or the static banner
/// while there is none. Answers from memory at once; a missing or outdated hero (<see cref="PairHeroStamp"/>) is rendered
/// in the background, then <c>rendered</c> runs so the page redraws. Each stamp is rendered once, even when it fails
/// (no redraw loop). The previous image stays shown while a newer one renders. Bounded; thread-safe; never throws.
/// </summary>
internal sealed class PairHeroCache : IPairHeroProvider
{
    private const int MaxPairs = 64;

    private readonly Func<CurrencyCode, CurrencyCode, RateSeries?> _seriesOf;
    private readonly Func<DateOnly> _today;
    private readonly Action _rendered;
    private readonly object _gate = new();
    private readonly Dictionary<(CurrencyCode, CurrencyCode), Entry> _entries = [];

    /// <param name="seriesOf">Series of a pair already in memory (never starts a fetch); null: none yet.</param>
    /// <param name="today">Local date, naming the banner file.</param>
    /// <param name="rendered">Runs after a hero was written (redraw of the page); may run on any thread.</param>
    public PairHeroCache(Func<CurrencyCode, CurrencyCode, RateSeries?> seriesOf, Func<DateOnly> today, Action rendered)
    {
        _seriesOf = seriesOf;
        _today = today;
        _rendered = rendered;
    }

    public string? TryGetHero(CurrencyCode source, CurrencyCode target) => TryGetHeroImage(source, target)?.Light;

    public PairHeroImage? TryGetHeroImage(CurrencyCode source, CurrencyCode target)
    {
        try
        {
            if (source.IsEmpty || target.IsEmpty || source == target) return null;

            RateSeries? series = _seriesOf(source, target);
            if (series is not null && (series.Base != source || series.Quote != target)) series = null;
            string stamp = PairHeroStamp.Of(series);

            lock (_gate)
            {
                if (_entries.TryGetValue((source, target), out Entry? entry) && entry.Stamp == stamp) return entry.Image;
                if (_entries.Count >= MaxPairs) _entries.Clear();
                PairHeroImage? previous = entry?.Image;
                _entries[(source, target)] = new Entry(stamp, previous);
                _ = Task.Run(() => Render(source, target, stamp, series));
                return previous;
            }
        }
#pragma warning disable CA1031 // The hero is decoration: never let it break the Details pane.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Hero of {source}/{target} failed: {ex.Message}");
            return null;
        }
    }

    /// <summary>Forgets every hero (the files stay; a new stamp names a new file).</summary>
    public void Invalidate()
    {
        lock (_gate) _entries.Clear();
    }

    private void Render(CurrencyCode source, CurrencyCode target, string stamp, RateSeries? series)
    {
        PairHeroImage? image = null;
        try
        {
            IReadOnlyList<RatePoint> points = series?.Points ?? [];
            if (HeroImageStore.Write(source.Value, target.Value, PairHeroStamp.DateOf(series, _today()), points) is { } paths)
            {
                image = new PairHeroImage(paths.Light, paths.Dark);
            }
        }
#pragma warning disable CA1031 // Background render: a failure leaves the previous image (or none).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Hero render of {source}/{target} failed: {ex.Message}");
        }

        lock (_gate)
        {
            // A newer stamp started meanwhile, or the cache was cleared: drop this result.
            if (!_entries.TryGetValue((source, target), out Entry? entry) || entry.Stamp != stamp) return;
            if (image is null) return; // keep the previous image; this stamp is not tried again
            _entries[(source, target)] = new Entry(stamp, image);
        }

        try
        {
            _rendered();
        }
#pragma warning disable CA1031 // Background callback.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Hero redraw failed: {ex.Message}");
        }
    }

    private sealed record Entry(string Stamp, PairHeroImage? Image);
}
