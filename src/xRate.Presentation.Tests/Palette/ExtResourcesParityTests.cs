using System.Globalization;
using System.Reflection;
using xRate.Presentation.Palette;
using xRate.Presentation.Tests.Localization;

namespace xRate.Presentation.Tests.Palette;

/// <summary>
/// Phase 11 V16 : resw de l'extension et <see cref="IPaletteTexts"/>. Mêmes clés dans les 7 resw ; chaque membre de
/// <see cref="IPaletteTexts"/> (sauf <see cref="IPaletteTexts.Sync"/>, clés <c>Sync*</c>) a sa clé du même nom, avec
/// autant d'espaces réservés que de paramètres ; le gabarit en-US donne le texte de <see cref="EnglishPaletteTexts"/>.
/// </summary>
[Trait("Localization", "true")]
public class ExtResourcesParityTests
{
    /// <summary>Propriétés dont la valeur en-US est un gabarit rempli par l'extension (pas un paramètre du membre).</summary>
    private static readonly Dictionary<string, string[]> PropertyTemplateArgs = new(StringComparer.Ordinal)
    {
        ["NoRatesBefore"] = ["Jan 4, 1999"],
    };

    [Theory]
    [MemberData(nameof(Languages))]
    public void SameKeysAsEnglish(string tag)
    {
        ReswFile english = ReswSurfaces.Load(ReswSurfaces.Ext, DeliveredLanguages.English);
        ReswFile actual = ReswSurfaces.Load(ReswSurfaces.Ext, tag);

        var missing = english.Keys.Except(actual.Keys).Order(StringComparer.Ordinal).ToList();
        var extra = actual.Keys.Except(english.Keys).Order(StringComparer.Ordinal).ToList();

        Assert.True(missing.Count == 0 && extra.Count == 0,
            $"ext/{tag} : manquantes [{string.Join(", ", missing)}] ; en trop [{string.Join(", ", extra)}]");
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryPaletteTextsMember_HasItsKey(string tag)
    {
        ReswFile resw = ReswSurfaces.Load(ReswSurfaces.Ext, tag);

        var missing = TextMembers().Select(m => m.Name).Where(name => resw.Find(name) is null).Order(StringComparer.Ordinal).ToList();

        Assert.True(missing.Count == 0, $"ext/{tag} : membres de IPaletteTexts sans clé [{string.Join(", ", missing)}]");
    }

    [Fact]
    public void MethodKeys_HaveOnePlaceholderPerParameter()
    {
        ReswFile english = ReswSurfaces.Load(ReswSurfaces.Ext, DeliveredLanguages.English);
        var problems = new List<string>();

        foreach (MethodInfo method in TextMembers().OfType<MethodInfo>())
        {
            if (english.Find(method.Name) is not { } template) continue; // reported by EveryPaletteTextsMember_HasItsKey
            IReadOnlySet<int> indexes = PlaceholderChecker.Parse(template, out _);
            HashSet<int> expected = Enumerable.Range(0, method.GetParameters().Length).ToHashSet();
            if (!indexes.SetEquals(expected)) problems.Add($"{method.Name} : [{string.Join(",", indexes)}] pour {expected.Count} paramètre(s)");
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void EnglishResw_RendersEnglishPaletteTexts()
    {
        ReswFile english = ReswSurfaces.Load(ReswSurfaces.Ext, DeliveredLanguages.English);
        IPaletteTexts texts = EnglishPaletteTexts.Instance;
        var problems = new List<string>();

        foreach (MemberInfo member in TextMembers())
        {
            if (english.Find(member.Name) is not { } template) continue;

            string expected, actual;
            if (member is PropertyInfo property)
            {
                expected = (string)property.GetValue(texts)!;
                actual = PropertyTemplateArgs.TryGetValue(member.Name, out string[]? args) ? Format(template, args) : template;
            }
            else
            {
                var method = (MethodInfo)member;
                object[] args = method.GetParameters().Select(SampleArgument).ToArray();
                expected = (string)method.Invoke(texts, args)!;
                actual = Format(template, args.Select(a => Convert.ToString(a, CultureInfo.InvariantCulture)!).ToArray());
            }

            if (expected != actual) problems.Add($"{member.Name} : resw « {actual} » / EnglishPaletteTexts « {expected} »");
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Phase11Keys_Present()
    {
        ReswFile english = ReswSurfaces.Load(ReswSurfaces.Ext, DeliveredLanguages.English);
        string[] keys =
        [
            "MainCommandSubtitle", "FavoritesCommandSubtitle", "SettingsSaved", "SettingsSaveFailed", "AppNotInstalled",
            "FavoriteIsSource", "FavoriteInvalidCode", "RefreshFailed", "DidYouMean",
        ];

        Assert.All(keys, k => Assert.NotNull(english.Find(k)));
        Assert.Equal("xRate isn't installed. Opening the Microsoft Store…", english.Find("AppNotInstalled"));
        Assert.Equal("Did you mean {0}?", english.Find("DidYouMean"));
    }

    public static TheoryData<string> Languages() => DeliveredLanguages.Data();

    /// <summary>Text members of <see cref="IPaletteTexts"/>: string properties and string methods (Sync excluded).</summary>
    private static IEnumerable<MemberInfo> TextMembers()
    {
        foreach (PropertyInfo property in typeof(IPaletteTexts).GetProperties())
        {
            if (property.PropertyType == typeof(string)) yield return property;
        }

        foreach (MethodInfo method in typeof(IPaletteTexts).GetMethods())
        {
            if (!method.IsSpecialName && method.ReturnType == typeof(string)) yield return method;
        }
    }

    private static object SampleArgument(ParameterInfo parameter, int index) =>
        parameter.ParameterType == typeof(int) ? 12 + index : $"ARG{index}";

    private static string Format(string template, string[] args) =>
        string.Format(CultureInfo.InvariantCulture, template, args);
}
