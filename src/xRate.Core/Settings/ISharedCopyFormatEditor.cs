namespace xRate.Core.Settings;

/// <summary>
/// Targeted edit of the copy format in preferences.json from the Command Palette extension. Re-reads the file,
/// rewrites only the <c>CopyDecimalSeparator</c> field through <see cref="Helpers.AtomicFile"/>, keeps every other field.
/// Never creates the file (unless the services were built with
/// <see cref="Hosting.CoreServicesOptions.CreatePreferencesOnFirstEdit"/>: a missing file is then created from the
/// initial preferences): <see cref="SharedCopyFormatEditResult.Unavailable"/> when it is missing, unreadable or has a
/// <c>SchemaVersion</c> greater than <see cref="AppPreferences.CurrentSchemaVersion"/>.
/// </summary>
public interface ISharedCopyFormatEditor
{
    /// <summary>Sets the decimal separator of the formatted copies (same value as the app's settings panel).</summary>
    Task<SharedCopyFormatEditResult> SetDecimalSeparatorAsync(CopyDecimalSeparator separator, CancellationToken ct = default);
}
