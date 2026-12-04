namespace xRate.Presentation.Abstractions;

/// <summary>
/// Default pair stored in settings.json (format v1, untouchable: the v1 extension reads and rewrites it).
/// Implemented app-side over <c>SettingsService</c> (AtomicFile). Only <see cref="SaveAsync"/> writes the file.
/// </summary>
public interface IDefaultPairStore
{
    /// <summary>
    /// Reads the pair from disk, bypassing any cache (the extension may have rewritten the file):
    /// v1.1 <c>GetSettings(forceReload: true)</c>. Missing, invalid or unknown codes give EUR → USD.
    /// </summary>
    DefaultPair Load();

    /// <summary>Saves <paramref name="pair"/> as the default pair (v1.1 "Set default": DefaultFrom, DefaultTo).</summary>
    Task SaveAsync(DefaultPair pair);
}
