using System.Text;

namespace xRate.Core.Helpers;

/// <summary>
/// Safe reading / writing of files shared between several processes (app + extension).
/// Writing: temporary file in the same folder, then atomic replacement.
/// IOExceptions (file locked by the other process) are retried a few times.
/// </summary>
internal static class AtomicFile
{
    private const int MaxAttempts = 5;
    private const int RetryDelayMs = 40;
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private const string TempPattern = ".*.tmp";
    private static readonly TimeSpan StaleTempAge = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Writes <paramref name="content"/> to <paramref name="path"/> atomically.
    /// Returns the modification date (UTC) of the written file, taken from the temporary file
    /// just before the rename (which preserves it), or null if the replacement failed after
    /// several attempts (without throwing an IOException).
    /// </summary>
    public static Task<DateTime?> WriteAllTextAsync(string path, string content) =>
        WriteAllTextAsync(path, content, static delay => Task.Delay(delay));

    /// <summary>
    /// <see cref="WriteAllTextAsync(string, string)"/> with the wait between two replacement attempts injectable
    /// (<see cref="Task.Delay(TimeSpan)"/> in production): tests release a lock deterministically through it.
    /// </summary>
    internal static async Task<DateTime?> WriteAllTextAsync(string path, string content, Func<TimeSpan, Task> retryWait)
    {
        ArgumentNullException.ThrowIfNull(retryWait);
        string directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
        string tempPath = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");

        try
        {
            await File.WriteAllTextAsync(tempPath, content, Utf8NoBom).ConfigureAwait(false);

            for (int attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                try
                {
                    DateTime stampUtc = File.GetLastWriteTimeUtc(tempPath);
                    File.Move(tempPath, path, overwrite: true);
                    return stampUtc;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    if (attempt == MaxAttempts)
                    {
                        System.Diagnostics.Debug.WriteLine($"AtomicFile: unable to replace '{path}': {ex.Message}");
                        return null;
                    }
                    await retryWait(TimeSpan.FromMilliseconds(RetryDelayMs * attempt)).ConfigureAwait(false);
                }
            }
            return null;
        }
        finally
        {
            TryDelete(tempPath);
        }
    }

    /// <summary>
    /// Reads the whole text of the file, tolerating a concurrent replacement by the other process.
    /// Returns false if the file does not exist or remains unreadable after several attempts.
    /// </summary>
    public static bool TryReadAllText(string path, out string content)
    {
        content = string.Empty;

        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                content = reader.ReadToEnd();
                return true;
            }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == MaxAttempts)
                {
                    System.Diagnostics.Debug.WriteLine($"AtomicFile: unable to read '{path}': {ex.Message}");
                    return false;
                }
                Thread.Sleep(RetryDelayMs * attempt);
            }
        }
        return false;
    }

    /// <summary>
    /// Deletes orphan temporary files (.*.tmp) left in <paramref name="directory"/>
    /// for more than 5 minutes (process interrupted during a write). Never throws.
    /// </summary>
    public static void CleanupStaleTempFiles(string directory)
    {
        try
        {
            if (!Directory.Exists(directory)) return;

            DateTime threshold = DateTime.UtcNow - StaleTempAge;
            foreach (var file in Directory.EnumerateFiles(directory, TempPattern))
            {
                try
                {
                    string name = Path.GetFileName(file);
                    if (!name.StartsWith('.') || !name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                    if (File.GetLastWriteTimeUtc(file) < threshold) File.Delete(file);
                }
                catch
                {
                    // File in use or already deleted: move on to the next one.
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"AtomicFile: temp cleanup failed: {ex.Message}");
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // Orphan temporary file: harmless.
        }
    }
}
