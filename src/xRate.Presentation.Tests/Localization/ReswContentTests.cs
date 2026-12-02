namespace xRate.Presentation.Tests.Localization;

/// <summary>Contrôle 8.3, tests 1 à 3 : parité des clés, espaces réservés, valeurs (PHASE8 §6).</summary>
[Trait("Localization", "true")]
public class ReswContentTests
{
    /// <summary>1. Parité des clés avec en-US.</summary>
    [Theory]
    [MemberData(nameof(Matrix))]
    public void Keys_MatchEnglish(string surface, string tag)
    {
        var english = ReswSurfaces.Load(surface, DeliveredLanguages.English);
        var actual = ReswSurfaces.Load(surface, tag);

        var missing = english.Keys.Except(actual.Keys).Order().ToList();
        var extra = actual.Keys.Except(english.Keys).Order().ToList();
        var duplicates = actual.Entries.GroupBy(e => e.Key).Where(g => g.Count() > 1).Select(g => g.Key).Order().ToList();

        Assert.True(
            missing.Count == 0 && extra.Count == 0 && duplicates.Count == 0,
            $"{surface}/{tag} : manquantes [{string.Join(", ", missing)}] ; en trop [{string.Join(", ", extra)}] ; doublons [{string.Join(", ", duplicates)}]");
    }

    /// <summary>2. Mêmes {n} qu'en en-US, accolades bien formées, string.Format sans exception.</summary>
    [Theory]
    [MemberData(nameof(Matrix))]
    public void Placeholders_MatchEnglishAndFormat(string surface, string tag)
    {
        var english = ReswSurfaces.Load(surface, DeliveredLanguages.English);
        var actual = ReswSurfaces.Load(surface, tag);
        var problems = new List<string>();

        foreach (var entry in actual.Entries)
        {
            var indexes = PlaceholderChecker.Parse(entry.Value, out var error);
            if (error is not null)
            {
                problems.Add($"{entry.Key} : {error}");
                continue;
            }

            if (PlaceholderChecker.TryFormat(entry.Value, indexes) is { } formatError)
            {
                problems.Add($"{entry.Key} : string.Format lève « {formatError} »");
            }

            if (english.ByKey.TryGetValue(entry.Key, out var reference))
            {
                var expected = PlaceholderChecker.Parse(reference.Value, out _);
                if (!expected.SetEquals(indexes))
                {
                    problems.Add($"{entry.Key} : espaces réservés [{string.Join(",", indexes)}] au lieu de [{string.Join(",", expected)}]");
                }
            }
        }

        Assert.True(problems.Count == 0, $"{surface}/{tag} :{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
    }

    /// <summary>3a. Aucune valeur vide (hors valeurs d'en-US explicitement vides, ex. OnContent="").</summary>
    [Theory]
    [MemberData(nameof(Matrix))]
    public void Values_AreNotEmpty(string surface, string tag)
    {
        var english = ReswSurfaces.Load(surface, DeliveredLanguages.English);
        var actual = ReswSurfaces.Load(surface, tag);

        var empty = actual.Entries
            .Where(e => string.IsNullOrWhiteSpace(e.Value))
            .Where(e => tag == DeliveredLanguages.English || !IsBlankInEnglish(english, e.Key))
            .Select(e => e.Key)
            .Order()
            .ToList();

        Assert.True(empty.Count == 0, $"{surface}/{tag} : valeurs vides [{string.Join(", ", empty)}]");
    }

    /// <summary>3b. Valeur identique à l'anglais, signalée hors liste blanche (xRate, CSV, JSON, codes…).</summary>
    [Theory(SkipTestWithoutData = true)]
    [MemberData(nameof(TranslatedMatrix))]
    public void Values_DifferFromEnglish_UnlessWhitelisted(string surface, string tag)
    {
        var english = ReswSurfaces.Load(surface, DeliveredLanguages.English);
        var actual = ReswSurfaces.Load(surface, tag);

        var identical = actual.Entries
            .Where(e => english.ByKey.TryGetValue(e.Key, out var reference)
                && e.Value == reference.Value
                && !LocalizationWhitelist.IsAllowedIdenticalToEnglish(e.Value, tag))
            .Select(e => e.Key)
            .Order()
            .ToList();

        Assert.True(identical.Count == 0, $"{surface}/{tag} : identiques à l'anglais [{string.Join(", ", identical)}]");
    }

    /// <summary>3c. Les espaces de tête et de fin significatifs d'en-US (séparateur « · ») sont conservés.</summary>
    [Theory]
    [MemberData(nameof(Matrix))]
    public void SignificantEdgeSpaces_MatchEnglish(string surface, string tag)
    {
        var english = ReswSurfaces.Load(surface, DeliveredLanguages.English);
        var actual = ReswSurfaces.Load(surface, tag);

        var problems = actual.Entries
            .Where(e => english.ByKey.TryGetValue(e.Key, out var reference)
                && (reference.Value.StartsWith(' ') != e.Value.StartsWith(' ')
                    || reference.Value.EndsWith(' ') != e.Value.EndsWith(' ')))
            .Select(e => e.Key)
            .Order()
            .ToList();

        Assert.True(problems.Count == 0, $"{surface}/{tag} : espaces de tête ou de fin différents de l'anglais [{string.Join(", ", problems)}]");
    }

    public static TheoryData<string, string> Matrix() => ReswSurfaces.Matrix();

    public static TheoryData<string, string> TranslatedMatrix() => ReswSurfaces.TranslatedMatrix();

    private static bool IsBlankInEnglish(ReswFile english, string key) =>
        english.ByKey.TryGetValue(key, out var e) && string.IsNullOrWhiteSpace(e.Value);
}
