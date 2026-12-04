using System.Text.RegularExpressions;

namespace xRate.Presentation.Tests.Store;

/// <summary>Terme interdit : expression régulière (insensible à la casse) et promesse non tenue qu'il ferait.</summary>
internal sealed record StoreForbiddenTerm(string Pattern, string Reason)
{
    private readonly Regex _regex = new(Pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public bool Matches(string text, out string found)
    {
        var match = _regex.Match(text);
        found = match.Success ? match.Value : string.Empty;
        return match.Success;
    }
}

/// <summary>
/// Promesses interdites par langue (PHASE9 §2.1, docs/store/CLAIMS.md « Promesses interdites »). Table à compléter
/// par les traducteurs : un terme ajouté ici est contrôlé dans toutes les fiches de la langue.
/// </summary>
internal static class StoreForbiddenTerms
{
    private const string Live = "taux quotidiens, pas en temps réel";
    private const string Sync = "pas de synchronisation entre PC (coupée en 7b)";
    private const string Count = "nombre non mesuré : écrire « plus de N » avec N de CLAIMS.md";
    private const string NlDates = "dates en langage naturel : anglais et français seulement";
    private const string Instant = "alertes vérifiées toutes les heures, pas instantanées";

    /// <summary>Communs à toutes les langues : nombres non mesurés.</summary>
    private static readonly StoreForbiddenTerm[] Common =
    [
        new(@"\b219\b", Count),
        // « 150+ », « 200 + » ; pas « 2+2 » (expression de calcul).
        new(@"\d\s?\+(?!\s?\d)", Count),
    ];

    private static readonly Dictionary<string, StoreForbiddenTerm[]> ByLanguage = new(StringComparer.OrdinalIgnoreCase)
    {
        ["en-US"] =
        [
            new(@"\breal[- ]?time\b", Live),
            new(@"\blive\b", Live),
            new(@"\bacross (your )?(devices|pcs|computers)\b", Sync),
            new(@"\bcloud sync", Sync),
            new(@"\bsync(s|ed|ing)? (between|across)\b", Sync),
            new(@"\binstant(ly)? (alert|notif)", Instant),
        ],
        ["fr-FR"] =
        [
            new(@"temps r[ée]el", Live),
            new(@"\ben direct\b", Live),
            new(@"\blive\b", Live),
            new(@"synchronis\w* (entre|sur tous)", Sync),
            new(@"entre (vos|plusieurs) (pc|ordinateurs|appareils)", Sync),
            new(@"(alerte|notification)s? instantan[ée]", Instant),
        ],
        ["de-DE"] =
        [
            new(@"echtzeit", Live),
            new(@"\blive\b", Live),
            new(@"geräteübergreifend", Sync),
            new(@"synchronisier\w* zwischen", Sync),
            new(@"sofort\w* (alarm|benachrichtigung|warnung)", Instant),
            new(@"\b(gestern|vorgestern)\b", NlDates),
        ],
        ["es-ES"] =
        [
            new(@"tiempo real", Live),
            new(@"\ben (vivo|directo)\b", Live),
            new(@"sincroniza\w* entre", Sync),
            new(@"entre (dispositivos|equipos|pc)", Sync),
            new(@"(alerta|notificaci[óo]n)(es|s)? instant[áa]ne", Instant),
            new(@"\b(ayer|anteayer)\b", NlDates),
        ],
        ["pt-BR"] =
        [
            new(@"tempo real", Live),
            new(@"\bao vivo\b", Live),
            new(@"sincroniza\w* entre", Sync),
            new(@"entre (dispositivos|computadores|pcs)", Sync),
            new(@"(alerta|notifica[çc][ãa]o)(s|es)? instant[âa]ne", Instant),
            new(@"\b(ontem|anteontem)\b", NlDates),
        ],
        ["ja-JP"] =
        [
            new("リアルタイム", Live),
            new("ライブ", Live),
            new("同期", Sync),
            new("即時", Instant),
            new("昨日", NlDates),
        ],
        ["zh-Hans"] =
        [
            new("实时", Live),
            new("同步", Sync),
            new("即时", Instant),
            new("昨天", NlDates),
        ],
    };

    /// <summary>Termes contrôlés pour <paramref name="tag"/> : communs + ceux de la langue.</summary>
    public static IReadOnlyList<StoreForbiddenTerm> For(string tag) =>
        ByLanguage.TryGetValue(tag, out var terms) ? [.. Common, .. terms] : Common;

    /// <summary>Mot « widget » par langue : toute fiche qui le cite doit aussi citer « Windows 11 ».</summary>
    public static readonly IReadOnlyList<string> WidgetWords = ["widget", "ウィジェット", "小组件", "小部件"];

    /// <summary>Mention obligatoire avec le widget.</summary>
    public const string WidgetRequirement = "Windows 11";
}
