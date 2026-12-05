using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Windows.Storage;
using xRate.Core.History;
using xRate.Presentation.Imaging;
using xRate.Presentation.Imaging.Text;

namespace xRateExt.Items;

/// <summary>
/// Writes the hero PNGs of the Details pane (<see cref="PairHeroRenderer"/>) to the extension's local cache folder and
/// returns their paths. Never throws: any failure gives null (the Details pane then simply has no hero).
/// </summary>
/// <remarks>
/// File name: <c>hero-EUR-USD-20261204-dark-1a2b3c4d.png</c> (pair, date of the last rate, theme, hash of the content).
/// The content hash makes a new name whenever the series changes, so the palette's path-keyed icon cache never shows a
/// stale image; an existing file with the same name is reused (its last write time refreshed, as a "last used" mark).
/// Files not used for <see cref="MaxAge"/> are pruned, and only the <see cref="MaxFiles"/> most recently used are kept,
/// the ones used within <see cref="RecentlyUsed"/> always (once per process, then every <see cref="PruneEvery"/> writes).
/// </remarks>
internal static class HeroImageStore
{
    private const string FilePrefix = "hero-";
    private const string FileExtension = ".png";
    private const int MaxFiles = 120;
    private const int PruneEvery = 50;
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(3);
    private static readonly TimeSpan RecentlyUsed = TimeSpan.FromHours(1);

    private static readonly Lazy<string?> Folder = new(ResolveFolder, LazyThreadSafetyMode.ExecutionAndPublication);
    private static int _writes;

    /// <summary>
    /// Renders and stores the light and dark heroes of <paramref name="baseCode"/>/<paramref name="quoteCode"/> for
    /// <paramref name="series"/> (empty: static banner). <paramref name="date"/>: date of the last rate (file naming only).
    /// </summary>
    /// <returns>The two paths, or null on any failure.</returns>
    public static HeroImagePaths? Write(string baseCode, string quoteCode, DateOnly date, IReadOnlyList<RatePoint> series) =>
        Write(baseCode, quoteCode, date, series, caption: null, text: null);

    /// <summary>
    /// Same as <see cref="Write(string, string, DateOnly, IReadOnlyList{RatePoint})"/>, with <paramref name="caption"/>
    /// drawn above the chart by <paramref name="text"/> (<see cref="PairHeroRenderer.Render(IReadOnlyList{RatePoint}, HeroTheme, HeroCaption?, ITextRasterizer?, int, int)"/>);
    /// null caption or rasterizer: the chart without text. The text is part of the pixels, so of the content hash.
    /// </summary>
    /// <returns>The two paths, or null on any failure.</returns>
    public static HeroImagePaths? Write(
        string baseCode, string quoteCode, DateOnly date, IReadOnlyList<RatePoint> series, HeroCaption? caption, ITextRasterizer? text)
    {
        try
        {
            string? folder = Folder.Value;
            if (folder is null || series is null) return null;

            string stem = string.Create(CultureInfo.InvariantCulture,
                $"{FilePrefix}{Sanitize(baseCode)}-{Sanitize(quoteCode)}-{date:yyyyMMdd}");
            string light = Store(folder, stem, "light", Render(series, HeroTheme.Light, caption, text));
            string dark = Store(folder, stem, "dark", Render(series, HeroTheme.Dark, caption, text));

            int writes = Interlocked.Increment(ref _writes);
            if (writes == 1 || writes % PruneEvery == 0) Prune(folder, keep: [light, dark]);
            return new HeroImagePaths(light, dark);
        }
#pragma warning disable CA1031 // A missing hero must never break the Details pane.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"HeroImageStore.Write failed: {ex}");
            return null;
        }
    }

    /// <summary>PNG of one theme: captioned when both a caption and a rasterizer are given, the plain hero otherwise.</summary>
    private static byte[] Render(IReadOnlyList<RatePoint> series, HeroTheme theme, HeroCaption? caption, ITextRasterizer? text) =>
        caption is not null && text is not null
            ? PairHeroRenderer.Render(series, theme, caption, text)
            : PairHeroRenderer.Render(series, theme);

    /// <summary>
    /// Writes <paramref name="png"/> under its content-hashed name unless that file already exists (then only marked as
    /// recently used, so <see cref="Prune"/> keeps it); returns its path.
    /// </summary>
    private static string Store(string folder, string stem, string theme, byte[] png)
    {
        string hash = Convert.ToHexStringLower(SHA256.HashData(png).AsSpan(0, 4));
        string path = Path.Combine(folder, $"{stem}-{theme}-{hash}{FileExtension}");
        if (File.Exists(path))
        {
            Touch(path);
            return path;
        }

        // Write aside then move: the palette never reads a half-written file.
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, png);
            File.Move(temp, path, overwrite: true);
        }
        catch (IOException) when (File.Exists(path))
        {
            // The target is in use (read by the palette) or was written meanwhile by another render: same hashed name,
            // so the same content. Keep it.
            Touch(path);
        }
        catch (UnauthorizedAccessException) when (File.Exists(path))
        {
            Touch(path);
        }
        finally
        {
            DeleteQuietly(temp);
        }
        return path;
    }

    /// <summary>Marks <paramref name="path"/> as recently used (last write time = now); best effort.</summary>
    private static void Touch(string path)
    {
        try
        {
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
        }
#pragma warning disable CA1031 // Best effort: at worst the file is pruned and rendered again.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"HeroImageStore.Touch: {Path.GetFileName(path)}: {ex.Message}");
        }
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
#pragma warning disable CA1031 // A leftover .tmp is removed by the next prune.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"HeroImageStore: leftover {Path.GetFileName(path)}: {ex.Message}");
        }
    }

    /// <summary>
    /// Deletes stale heroes and leftovers; best effort, per file. A hero used within <see cref="RecentlyUsed"/> is kept
    /// even beyond <see cref="MaxFiles"/> (it may be on screen); only older ones count against the limit.
    /// </summary>
    private static void Prune(string folder, string[] keep)
    {
        var now = DateTime.UtcNow;
        var files = new DirectoryInfo(folder).GetFiles(FilePrefix + "*")
            .Where(f => !keep.Contains(f.FullName, StringComparer.OrdinalIgnoreCase))
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .ToList();

        for (int i = 0; i < files.Count; i++)
        {
            var file = files[i];
            bool leftover = !file.Name.EndsWith(FileExtension, StringComparison.OrdinalIgnoreCase);
            TimeSpan age = now - file.LastWriteTimeUtc;
            bool stale = age > MaxAge || (i >= MaxFiles - keep.Length && age > RecentlyUsed);
            if (!leftover && !stale) continue;
            if (leftover && age < TimeSpan.FromMinutes(5)) continue; // maybe being written
            try
            {
                file.Delete();
            }
#pragma warning disable CA1031 // Best effort: a file in use is retried at the next prune.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                Debug.WriteLine($"HeroImageStore.Prune: {file.Name}: {ex.Message}");
            }
        }
    }

    /// <summary>Hero folder in the package's LocalCache (outside a package: %LOCALAPPDATA%\xRateExt); null when unavailable.</summary>
    private static string? ResolveFolder()
    {
        try
        {
            string root;
            try
            {
                root = ApplicationData.Current.LocalCacheFolder.Path;
            }
#pragma warning disable CA1031 // No package identity (unpackaged debug run): fall back to LocalApplicationData.
            catch (Exception)
#pragma warning restore CA1031
            {
                root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "xRateExt");
            }
            string folder = Path.Combine(root, "Heroes");
            Directory.CreateDirectory(folder);
            return folder;
        }
#pragma warning disable CA1031 // No usable folder: heroes are disabled for this process.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"HeroImageStore: no cache folder: {ex}");
            return null;
        }
    }

    /// <summary>Keeps letters and digits only (currency codes), so a code can never escape the folder.</summary>
    private static string Sanitize(string? code)
    {
        if (string.IsNullOrEmpty(code)) return "X";
        var chars = code.Where(char.IsAsciiLetterOrDigit).Take(12).ToArray();
        return chars.Length == 0 ? "X" : new string(chars).ToUpperInvariant();
    }
}
