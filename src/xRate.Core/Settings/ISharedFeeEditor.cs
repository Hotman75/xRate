namespace xRate.Core.Settings;

/// <summary>
/// Targeted edit of the fee in preferences.json from the Command Palette extension. Re-reads the file,
/// rewrites only the <c>Fees</c> node (its unknown sub-fields kept) through <see cref="Helpers.AtomicFile"/>, keeps every
/// other field. Same values as the app's fee panel: <c>Percent</c>, <c>Preset</c>, <c>Enabled = Percent != 0</c>.
/// Never creates the file (unless the services were built with
/// <see cref="Hosting.CoreServicesOptions.CreatePreferencesOnFirstEdit"/>: a missing file is then created from the
/// initial preferences): <see cref="SharedFeeEditResult.Unavailable"/> when it is missing, unreadable or has a
/// <c>SchemaVersion</c> greater than <see cref="AppPreferences.CurrentSchemaVersion"/>.
/// </summary>
public interface ISharedFeeEditor
{
    /// <summary>
    /// Sets the fee to <paramref name="preset"/>: Visa, Mastercard and Bank take their own percentage
    /// (<see cref="Rates.Adjustments.FeePresets"/>), None is 0, Custom takes <paramref name="customPercent"/>, which
    /// must lie in [<see cref="FeePreferences.MinPercent"/>, <see cref="FeePreferences.MaxPercent"/>].
    /// </summary>
    Task<SharedFeeEditResult> SetAsync(FeePreset preset, double customPercent, CancellationToken ct = default);
}
