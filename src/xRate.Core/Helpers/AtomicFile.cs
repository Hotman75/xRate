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
    /// Creates <paramref name="path"/> with <paramref name="content"/> only when it does not exist yet: temporary file in
    /// the same folder (folder created if needed), then a rename that never overwrites. A file created meanwhile by another
    /// process is left untouched (<see cref="AtomicCreateOutcome.AlreadyExists"/>). Never throws an I/O exception.
    /// </summary>
    public static async Task<AtomicCreateOutcome> CreateNewAsync(string path, string content)
    {
        string tempPath = string.Empty;
        try
        {
            string directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
            Directory.CreateDirectory(directory);
            if (File.Exists(path)) return AtomicCreateOutcome.AlreadyExists;

            tempPath = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
            await File.WriteAllTextAsync(tempPath, content, Utf8NoBom).ConfigureAwait(false);

            for (int attempt = 1; ; attempt++)
            {
                if (File.Exists(path)) return AtomicCreateOutcome.AlreadyExists;
                try
                {
                    // overwrite: false, so a file created by the other process since the check is never replaced.
                    File.Move(tempPath, path, overwrite: false);
                    return AtomicCreateOutcome.Created;
                }
                catch (Exception ex) when ((ex is IOException or UnauthorizedAccessException) && attempt < MaxAttempts)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(RetryDelayMs * attempt)).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            if (File.Exists(path)) return AtomicCreateOutcome.AlreadyExists;
            System.Diagnostics.Debug.WriteLine($"AtomicFile: unable to create '{path}': {ex.Message}");
            return AtomicCreateOutcome.Failed;
        }
        finally
        {
            if (tempPath.Length > 0) TryDelete(tempPath);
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
