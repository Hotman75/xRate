using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Currencies;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Currency picker: search by code, name (localized, and the catalog's English name), alias ("dollar", "bitcoin", "gold") or symbol,
/// filter by kind (fiat / metals / crypto), from <see cref="ICurrencyCatalog"/>.
/// Case- and accent-insensitive search; ranked results (exact code, alias, code prefix,
/// name or word prefix, name containing the text), catalog order breaking ties.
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

    /// <summary>Filters offered, in display order; null = all currencies.</summary>
    public static IReadOnlyList<CurrencyKind?> KindFilters { get; } =
        [null, CurrencyKind.Fiat, CurrencyKind.Metal, CurrencyKind.Crypto];

    /// <summary>Search text.</summary>
    [ObservableProperty]
    public partial string SearchText { get; set; }

    /// <summary>Displayed kind; null = all.</summary>
    [ObservableProperty]
    public partial CurrencyKind? KindFilter { get; set; }

    /// <summary>Currencies matching the search and the filter, ranked.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    public partial IReadOnlyList<CurrencyInfo> Results { get; private set; }

    /// <summary>At least one result (otherwise: "No currency found" message).</summary>
    public bool HasResults => Results.Count > 0;

    /// <summary>Raised when the user chooses a currency.</summary>
    public event EventHandler<CurrencyInfo>? CurrencyChosen;

    /// <summary>Currencies hidden from the results ("add a favorite" mode: source and present favorites).</summary>
    public IReadOnlyCollection<CurrencyCode> Excluded => _excluded;

    /// <summary>Hides <paramref name="codes"/> from the results (empty or null: no exclusion), then recomputes.</summary>
    public void SetExcluded(IEnumerable<CurrencyCode>? codes)
    {
        _excluded = codes is null ? [] : [.. codes];
        RefreshResults();
    }

    /// <summary>
    /// Clears the search and the filter and hides <paramref name="codes"/> (null: no exclusion),
    /// with a single recomputation of the results (picker opening).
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

    /// <summary>
    /// Recomputes the results (after a catalog refresh, for example). The list is kept as is when the same currencies
    /// come out in the same order: the view keeps its realized rows (instant reopening of the picker).
    /// </summary>
    public void RefreshResults()
    {
        if (_suspendRefresh) return;
        var results = Search(_catalog.All, SearchText, KindFilter);
        if (_excluded.Count > 0)
        {
            var excluded = _excluded;
            results = results.Where(c => !excluded.Contains(c.Code)).ToList();
        }
        if (SameItems(results, Results)) return;
        Results = results;
    }

    /// <summary>Same instances in the same order (a refreshed catalog gives new instances: not the same).</summary>
    private static bool SameItems(IReadOnlyList<CurrencyInfo> a, IReadOnlyList<CurrencyInfo>? b)
    {
        if (b is null || a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
            if (!ReferenceEquals(a[i], b[i])) return false;
        return true;
    }

    /// <summary>Changes the kind filter (null = all).</summary>
    [RelayCommand]
    private void SetKindFilter(CurrencyKind? kind) => KindFilter = kind;

    /// <summary>Clears the search and the filter (when the picker opens).</summary>
    [RelayCommand]
    private void Reset()
    {
        SearchText = string.Empty;
        KindFilter = null;
    }

    /// <summary>Chooses <paramref name="currency"/> (click, Enter).</summary>
    [RelayCommand]
    private void Choose(CurrencyInfo? currency)
    {
        if (currency is not null) CurrencyChosen?.Invoke(this, currency);
    }

    /// <summary>Enter in the search box: chooses the first result if there is one.</summary>
    [RelayCommand]
    private void ChooseFirst()
    {
        if (Results.Count > 0) Choose(Results[0]);
    }

    /// <summary>
    /// Star button of each result shown: "Add currency" mode only, false when choosing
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

    /// <summary>Filters and ranks <paramref name="all"/>; without text, all currencies of the filter in catalog order.</summary>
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

    /// <summary>Relevance rank (smaller = better); -1 when the currency does not match.</summary>
    private static int Rank(CurrencyInfo info, string query, CurrencyCode? alias)
    {
        if (query.Length == 0) return 0;

        string code = info.Code.Value.ToLowerInvariant();
        if (code == query) return 0;
        if (alias == info.Code) return 1;
        if (info.Symbol is { Length: > 0 } symbol && Normalize(symbol) == query) return 2;
        if (code.StartsWith(query, StringComparison.Ordinal)) return 3;

        // Localized name first, then the catalog's English name (always searchable).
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

    /// <summary>Lower case, without Latin diacritics, collapsed spaces.</summary>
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
