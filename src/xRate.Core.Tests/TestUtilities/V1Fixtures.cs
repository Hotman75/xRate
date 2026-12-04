namespace xRate.Core.Tests.TestUtilities;

/// <summary>
/// Reconstructed v1 files copied next to the test assembly (Fixtures/v1/).
/// Never modified: the tests work on copies in a <see cref="TempDirectory"/>.
/// </summary>
internal static class V1Fixtures
{
    /// <summary>settings.json written by the 1.0.2 extension (GBP → JPY).</summary>
    public const string Settings = "settings.v1_2.json";

    /// <summary>settings.json in the same format, with a 4-letter code (USDT → EUR).</summary>
    public const string SettingsUsdt = "settings.usdt.json";

    public const string SettingsEmpty = "settings.empty.json";
    public const string SettingsNull = "settings.null.json";
    public const string SettingsTruncated = "settings.truncated.json";
    public const string SettingsWrongTypes = "settings.wrongtypes.json";

    /// <summary>rates_all.json v1.1 / 1.2 (with RatesDate, without Source).</summary>
    public const string RatesV12 = "rates_all.v1_2.json";

    /// <summary>rates_all.json of the 1.0.2 extension (neither RatesDate nor Source).</summary>
    public const string RatesLegacyExt = "rates_all.legacy-ext.json";

    /// <summary>The four unreadable settings.json files (empty, null, truncated, mistyped).</summary>
    public static TheoryData<string> UnreadableSettings => new()
    {
        SettingsEmpty,
        SettingsNull,
        SettingsTruncated,
        SettingsWrongTypes
    };

    public static string PathOf(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", "v1", name);

    public static byte[] Bytes(string name) => File.ReadAllBytes(PathOf(name));

    /// <summary>Copies the fixture to <paramref name="destination"/> and returns that path.</summary>
    public static string CopyTo(string name, string destination)
    {
        File.Copy(PathOf(name), destination, overwrite: true);
        return destination;
    }
}
