namespace xRate.Core.Tests.TestUtilities;

/// <summary>
/// Fichiers v1 reconstitués (lot 0, T0.3) copiés à côté de l'assembly de tests (Fixtures/v1/).
/// Jamais modifiés : les tests travaillent sur des copies dans un <see cref="TempDirectory"/>.
/// </summary>
internal static class V1Fixtures
{
    /// <summary>settings.json écrit par l'extension 1.0.2 (GBP → JPY).</summary>
    public const string Settings = "settings.v1_2.json";

    /// <summary>settings.json au même format, avec un code de 4 lettres (USDT → EUR).</summary>
    public const string SettingsUsdt = "settings.usdt.json";

    public const string SettingsEmpty = "settings.empty.json";
    public const string SettingsNull = "settings.null.json";
    public const string SettingsTruncated = "settings.truncated.json";
    public const string SettingsWrongTypes = "settings.wrongtypes.json";

    /// <summary>rates_all.json v1.1 / 1.2 (avec RatesDate, sans Source).</summary>
    public const string RatesV12 = "rates_all.v1_2.json";

    /// <summary>rates_all.json de l'extension 1.0.2 (ni RatesDate ni Source).</summary>
    public const string RatesLegacyExt = "rates_all.legacy-ext.json";

    /// <summary>Les quatre settings.json illisibles (vide, null, tronqué, mal typé).</summary>
    public static TheoryData<string> UnreadableSettings => new()
    {
        SettingsEmpty,
        SettingsNull,
        SettingsTruncated,
        SettingsWrongTypes
    };

    public static string PathOf(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", "v1", name);

    public static byte[] Bytes(string name) => File.ReadAllBytes(PathOf(name));

    /// <summary>Copie la fixture vers <paramref name="destination"/> et renvoie ce chemin.</summary>
    public static string CopyTo(string name, string destination)
    {
        File.Copy(PathOf(name), destination, overwrite: true);
        return destination;
    }
}
