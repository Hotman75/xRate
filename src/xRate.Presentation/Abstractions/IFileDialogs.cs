namespace xRate.Presentation.Abstractions;

/// <summary>Save / open file pickers for text files (phase 7b: CSV export, settings backup), implemented by the app.</summary>
public interface IFileDialogs
{
    /// <summary>
    /// Asks where to save <paramref name="content"/> (suggested file name <paramref name="name"/>, extension
    /// <paramref name="ext"/> such as ".csv") and writes it. False when cancelled or on failure. Never throws.
    /// </summary>
    Task<bool> SaveTextAsync(string name, string ext, string content);

    /// <summary>Asks for a file with the extension <paramref name="ext"/> and reads it; null when cancelled or unreadable. Never throws.</summary>
    Task<string?> OpenTextAsync(string ext);
}
