using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Imaging;
using xRate.Presentation.Imaging.Text;
using xRate.Presentation.Palette.Details;
using xRateExt.Items;

namespace xRateExt.DetailsPane;

/// <summary>
/// Hero images of the Details pane (<see cref="IPairHeroProvider"/>): the 30-day chart of the pair rendered by
/// <see cref="HeroImageStore"/> from the series already in memory (<see cref="PairSeriesCache"/>), or the static banner
/// while there is none. Answers from memory at once; a missing or outdated hero (<see cref="PairHeroStamp"/>) is rendered
/// in the background, then <c>rendered</c> runs so the page redraws. The previous image stays shown while a newer one
/// renders. A remembered image whose file disappeared (pruned) is rendered again. A failed render is retried after
/// <see cref="RetryDelay"/>, on a later request (no redraw loop: a failure never redraws). At most
/// <see cref="MaxConcurrentRenders"/> renders run at once in the process (a list builds many rows); least recently used pairs are
/// forgotten beyond <see cref="MaxPairs"/>. Thread-safe; never throws.
/// <para>
/// Caption (<see cref="HeroCaption"/>: pair and period, rate, 7-day badge, drawn by the text rasterizer): part of what an
/// entry was rendered for, like the stamp. While an image with a new caption renders, the previous image is shown only
/// when its caption is a subset of the new one (<see cref="HeroCaption.CanStandIn"/>, e.g. the banner shown before the
/// series loads); otherwise nothing is shown, so a stale rate or change never appears.
/// </para>
/// </summary>
internal sealed class PairHeroCache : IPairHeroProvider
{
    private const int MaxPairs = 64;
    private const int MaxConcurrentRenders = 2;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    private readonly Func<CurrencyCode, CurrencyCode, RateSeries?> _seriesOf;
    private readonly Func<DateOnly> _today;
    private readonly Action _rendered;
    private readonly ITextRasterizer? _text;
    private readonly object _gate = new();
    private readonly LruMap<(CurrencyCode, CurrencyCode), Entry> _entries = new(MaxPairs);
    // Shared by every page of the process: one list or several, the renders stay bounded.
    private static readonly SemaphoreSlim Renders = new(MaxConcurrentRenders, MaxConcurrentRenders);

    /// <param name="seriesOf">Series of a pair already in memory (never starts a fetch); null: none yet.</param>
    /// <param name="today">Local date, naming the banner file.</param>
    /// <param name="rendered">Runs after a hero was written (redraw of the page); may run on any thread.</param>
    public PairHeroCache(Func<CurrencyCode, CurrencyCode, RateSeries?> seriesOf, Func<DateOnly> today, Action rendered)
        : this(seriesOf, today, rendered, text: null)
    {
    }

    /// <param name="seriesOf">Series of a pair already in memory (never starts a fetch); null: none yet.</param>
    /// <param name="today">Local date, naming the banner file.</param>
    /// <param name="rendered">Runs after a hero was written (redraw of the page); may run on any thread.</param>
    /// <param name="text">Draws the caption text; null: heroes without text, whatever the caption.</param>
    public PairHeroCache(Func<CurrencyCode, CurrencyCode, RateSeries?> seriesOf, Func<DateOnly> today, Action rendered, ITextRasterizer? text)
    {
        _seriesOf = seriesOf;
        _today = today;
        _rendered = rendered;
        _text = text;
    }

    public string? TryGetHero(CurrencyCode source, CurrencyCode target) => TryGetHeroImage(source, target)?.Light;

    public PairHeroImage? TryGetHeroImage(CurrencyCode source, CurrencyCode target) => TryGetHeroImage(source, target, caption: null);

    public PairHeroImage? TryGetHeroImage(CurrencyCode source, CurrencyCode target, HeroCaption? caption)
    {
        try
        {
            if (source.IsEmpty || target.IsEmpty || source == target) return null;

            RateSeries? series = _seriesOf(source, target);
            if (series is not null && (series.Base != source || series.Quote != target)) series = null;
            string stamp = PairHeroStamp.Of(series);
            // Without a rasterizer the text is never drawn: one image whatever the caption.
            if (_text is null) caption = null;
            var key = (source, target);

            Entry? known;
            lock (_gate) _entries.TryGetValue(key, out known);
            // File check outside the lock: a pruned file is forgotten, then rendered again below.
            PairHeroImage? gone = known?.Image is { } image && !FilesExist(image) ? image : null;

            lock (_gate)
            {
                _entries.TryGetValue(key, out Entry? entry);
                if (entry is not null && gone is not null && ReferenceEquals(entry.Image, gone))
                {
                    entry = entry with { Image = null, ImageCaption = null, Done = false };
                    _entries.Set(key, entry);
                }

                if (entry is not null && entry.Stamp == stamp && Equals(entry.Caption, caption))
                {
                    if (entry.Done || entry.Rendering || Environment.TickCount64 < entry.RetryAt) return entry.Image;
                }

                PairHeroImage? previous = entry is not null && HeroCaption.CanStandIn(entry.ImageCaption, caption) ? entry.Image : null;
                _entries.Set(key, new Entry(stamp, caption, previous, previous is null ? null : entry!.ImageCaption, Done: false, Rendering: true, RetryAt: 0));
                _ = Task.Run(() => RenderAsync(source, target, stamp, caption, series));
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

    private async Task RenderAsync(CurrencyCode source, CurrencyCode target, string stamp, HeroCaption? caption, RateSeries? series)
    {
        PairHeroImage? image = null;
        bool entered = false;
        try
        {
            await Renders.WaitAsync().ConfigureAwait(false);
            entered = true;
            // Still wanted? The pair may have been evicted, invalidated or restamped while waiting.
            if (!IsCurrent(source, target, stamp, caption)) return;

            IReadOnlyList<RatePoint> points = series?.Points ?? [];
            if (HeroImageStore.Write(source.Value, target.Value, PairHeroStamp.DateOf(series, _today()), points, caption, _text) is { } paths)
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
        finally
        {
            if (entered) Renders.Release();
        }

        lock (_gate)
        {
            // A newer stamp started meanwhile, or the cache was cleared: drop this result.
            if (!_entries.TryPeek((source, target), out Entry? entry) || entry.Stamp != stamp || !Equals(entry.Caption, caption) || !entry.Rendering) return;
            if (image is null)
            {
                // Keep the previous image; this stamp is tried again after RetryDelay, on a later request.
                _entries.Set((source, target), entry with { Rendering = false, RetryAt = Environment.TickCount64 + (long)RetryDelay.TotalMilliseconds });
                return;
            }
            _entries.Set((source, target), new Entry(stamp, caption, image, caption, Done: true, Rendering: false, RetryAt: 0));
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

    private bool IsCurrent(CurrencyCode source, CurrencyCode target, string stamp, HeroCaption? caption)
    {
        lock (_gate)
        {
            return _entries.TryPeek((source, target), out Entry? entry) && entry.Stamp == stamp && Equals(entry.Caption, caption) && entry.Rendering;
        }
    }

    private static bool FilesExist(PairHeroImage image)
    {
        try
        {
            return File.Exists(image.Light) && File.Exists(image.Dark);
        }
#pragma warning disable CA1031 // Unknown: keep the image.
        catch (Exception)
#pragma warning restore CA1031
        {
            return true;
        }
    }

    /// <param name="Stamp">Stamp being shown or rendered.</param>
    /// <param name="Caption">Caption being shown or rendered with <paramref name="Stamp"/> (null: no text).</param>
    /// <param name="Image">Image to show: of <paramref name="Stamp"/> when <paramref name="Done"/>, otherwise the previous one.</param>
    /// <param name="ImageCaption">Caption drawn on <paramref name="Image"/>.</param>
    /// <param name="Done">The image of <paramref name="Stamp"/> is rendered.</param>
    /// <param name="Rendering">A render of <paramref name="Stamp"/> is queued or running.</param>
    /// <param name="RetryAt"><see cref="Environment.TickCount64"/> after which a failed render may run again.</param>
    private sealed record Entry(string Stamp, HeroCaption? Caption, PairHeroImage? Image, HeroCaption? ImageCaption, bool Done, bool Rendering, long RetryAt);
}
