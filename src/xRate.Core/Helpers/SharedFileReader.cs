namespace xRate.Core.Helpers;

/// <summary>
/// Public read of a file shared between the app and the extension (phase 11 review): the same read as
/// <see cref="AtomicFile.TryReadAllText"/> (opened shared, short retries while the other process replaces the file),
/// for the projects that do not see the internals of Core (extension). Never throws for a missing or locked file.
/// </summary>
public static class SharedFileReader
{
    /// <summary>
    /// Text of <paramref name="path"/> (UTF-8, BOM detected); false if the file is missing or still unreadable after the
    /// retries, with <paramref name="content"/> empty.
    /// </summary>
    public static bool TryReadAllText(string path, out string content)
    {
        ArgumentNullException.ThrowIfNull(path);
        return AtomicFile.TryReadAllText(path, out content);
    }
}
