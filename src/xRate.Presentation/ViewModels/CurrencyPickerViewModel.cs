using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Currencies;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Sélecteur de devises : recherche par code, nom (localisé, et nom anglais du catalogue en phase 8), alias (« dollar », « bitcoin », « or ») ou symbole,
/// filtre par nature (fiat / métaux / crypto), depuis <see cref="ICurrencyCatalog"/>.
/// Recherche insensible à la casse et aux accents ; résultats classés (code exact, alias, début de code,
/// début de nom ou de mot, nom contenant le texte), l'ordre du catalogue départageant les ex aequo.
/// </summary>
public sealed partial class CurrencyPickerViewModel : ObservableObject
{
    private readonly ICurrencyCatalog _catalog;
    private HashSet<CurrencyCode> _excluded = [];
    private bool _suspendRefresh;

    public CurrencyPickerViewModel(ICurrencyCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = catalog;
        SearchText = string.Empty;
        Results = [];
        RefreshResults();
    }

    /// <summary>Filtres proposés, dans l'ordre d'affichage ; null = toutes les devises.</summary>
    public static IReadOnlyList<CurrencyKind?> KindFilters { get; } =
        [null, CurrencyKind.Fiat, CurrencyKind.Metal, CurrencyKind.Crypto];

    /// <summary>Texte de recherche.</summary>
    [ObservableProperty]
    public partial string SearchText { get; set; }

    /// <summary>Nature affichée ; null = toutes.</summary>
    [ObservableProperty]
    public partial CurrencyKind? KindFilter { get; set; }

    /// <summary>Devises correspondant à la recherche et au filtre, classées.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    public partial IReadOnlyList<CurrencyInfo> Results { get; private set; }

    /// <summary>Au moins un résultat (sinon : message « No currency found »).</summary>
    public bool HasResults => Results.Count > 0;

    /// <summary>Levé quand l'utilisateur choisit une devise.</summary>
    public event EventHandler<CurrencyInfo>? CurrencyChosen;

    /// <summary>Devises masquées des résultats (mode « ajouter une favorite » : source et favorites présentes).</summary>
    public IReadOnlyCollection<CurrencyCode> Excluded => _excluded;

    /// <summary>Masque <paramref name="codes"/> des résultats (vide ou null : aucune exclusion), puis recalcule.</summary>
    public void SetExcluded(IEnumerable<CurrencyCode>? codes)
    {
        _excluded = codes is null ? [] : [.. codes];
        RefreshResults();
    }

    /// <summary>
    /// Efface la recherche et le filtre et masque <paramref name="codes"/> (null : aucune exclusion),
    /// avec un seul recalcul des résultats (ouverture du sélecteur).
    /// </summary>
    public void ResetAndExclude(IEnumerable<CurrencyCode>? codes)
    {
        _suspendRefresh = true;
        try
        {
            _excluded = codes is null ? [] : [.. codes];
            SearchText = string.Empty;
            KindFilter = null;
        }
        finally
        {
            _suspendRefresh = false;
        }
        RefreshResults();
    }

    /// <summary>Recalcule les résultats (après un rafraîchissement du catalogue, par exemple).</summary>
    public void RefreshResults()
    {
        if (_suspendRefresh) return;
        var results = Search(_catalog.All, SearchText, KindFilter);
        if (_excluded.Count > 0)
        {
            var excluded = _excluded;
            results = results.Where(c => !excluded.Contains(c.Code)).ToList();
        }
        Results = results;
    }

    /// <summary>Change le filtre de nature (null = toutes).</summary>
    [RelayCommand]
    private void SetKindFilter(CurrencyKind? kind) => KindFilter = kind;

    /// <summary>Efface la recherche et le filtre (à l'ouverture du sélecteur).</summary>
    [RelayCommand]
    private void Reset()
    {
        SearchText = string.Empty;
        KindFilter = null;
    }

    /// <summary>Choisit <paramref name="currency"/> (clic, Entrée).</summary>
    [RelayCommand]
    private void Choose(CurrencyInfo? currency)
    {
        if (currency is not null) CurrencyChosen?.Invoke(this, currency);
    }

    /// <summary>Entrée dans la zone de recherche : choisit le premier résultat s'il existe.</summary>
    [RelayCommand]
    private void ChooseFirst()
    {
        if (Results.Count > 0) Choose(Results[0]);
    }

    /// <summary>
    /// Star button of each result (docs/v2/RETOURS-TESTS.md §1.3) shown: "Add currency" mode only, false when choosing
    /// the source and in the onboarding.
    /// </summary>
    [ObservableProperty]
    public partial bool ShowFavoriteAction { get; set; }

    /// <summary>Raised by the star of a result (or Ctrl+Enter): add <see cref="CurrencyInfo"/> to the favorites.</summary>
    public event EventHandler<CurrencyInfo>? FavoriteRequested;

    /// <summary>Star of <paramref name="currency"/>: requests its addition to the favorites. Ignored when <see cref="ShowFavoriteAction"/> is false.</summary>
    [RelayCommand]
    private void AddToFavorites(CurrencyInfo? currency)
    {
        if (currency is not null && ShowFavoriteAction) FavoriteRequested?.Invoke(this, currency);
    }

    /// <summary>Ctrl+Enter in the search box: adds the first result to the favorites when it exists.</summary>
    [RelayCommand]
    private void AddFirstToFavorites()
    {
        if (Results.Count > 0) AddToFavorites(Results[0]);
    }

    partial void OnSearchTextChanged(string value) => RefreshResults();

    partial void OnKindFilterChanged(CurrencyKind? value) => RefreshResults();

    /// <summary>Filtre et classe <paramref name="all"/> ; sans texte, toutes les devises du filtre dans l'ordre du catalogue.</summary>
    internal static IReadOnlyList<CurrencyInfo> Search(IReadOnlyList<CurrencyInfo> all, string? text, CurrencyKind? kind)
    {
        string query = Normalize(text ?? string.Empty);
        CurrencyCode? alias = CurrencyAliases.TryGetCode(text, out var aliasCode)
            || CurrencyAliases.TryGetSymbol(text, out aliasCode)
            ? aliasCode
            : null;

        var matches = new List<(int Rank, int Order, CurrencyInfo Info)>();
        for (int i = 0; i < all.Count; i++)
        {
            var info = all[i];
            if (kind is { } k && info.Kind != k) continue;
            int rank = Rank(info, query, alias);
            if (rank >= 0) matches.Add((rank, i, info));
        }

        matches.Sort(static (a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Order.CompareTo(b.Order));
        return matches.ConvertAll(static m => m.Info);
    }

    /// <summary>Rang de pertinence (plus petit = meilleur) ; -1 quand la devise ne correspond pas.</summary>
    private static int Rank(CurrencyInfo info, string query, CurrencyCode? alias)
    {
        if (query.Length == 0) return 0;

        string code = info.Code.Value.ToLowerInvariant();
        if (code == query) return 0;
        if (alias == info.Code) return 1;
        if (info.Symbol is { Length: > 0 } symbol && Normalize(symbol) == query) return 2;
        if (code.StartsWith(query, StringComparison.Ordinal)) return 3;

        // Phase 8: localized name first, then the catalog's English name (always searchable).
        int rank = NameRank(info.Name, query);
        if (info.EnglishName is { Length: > 0 } english)
        {
            int englishRank = NameRank(english, query);
            if (englishRank >= 0 && (rank < 0 || englishRank < rank)) rank = englishRank;
        }
        return rank;
    }

    /// <summary>4 (start of the name), 5 (start of a word), 6 (contains) or -1.</summary>
    private static int NameRank(string displayName, string query)
    {
        string name = Normalize(displayName);
        if (name.StartsWith(query, StringComparison.Ordinal)) return 4;
        if (name.Contains(" " + query, StringComparison.Ordinal) || name.Contains("(" + query, StringComparison.Ordinal)) return 5;
        if (name.Contains(query, StringComparison.Ordinal)) return 6;
        return -1;
    }

    /// <summary>Minuscules, sans diacritiques latins, espaces réduits.</summary>
    private static string Normalize(string text)
    {
        string decomposed = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        bool lastWasSpace = false;
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark && c is >= '̀' and <= 'ͯ') continue;
            if (char.IsWhiteSpace(c))
            {
                if (!lastWasSpace) builder.Append(' ');
                lastWasSpace = true;
                continue;
            }
            lastWasSpace = false;
            builder.Append(c);
        }
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
