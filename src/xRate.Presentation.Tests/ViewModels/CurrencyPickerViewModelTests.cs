using xRate.Core.Currencies;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.StubCurrencyCatalog;

namespace xRate.Presentation.Tests.ViewModels;

public class CurrencyPickerViewModelTests
{
    private readonly StubCurrencyCatalog _catalog = new(
    [
        Info("AUD", "Australian Dollar", symbol: "A$"),
        Info("BTC", "Bitcoin", CurrencyKind.Crypto, "₿"),
        Info("CAD", "Canadian Dollar", symbol: "C$"),
        Info("EUR", "Euro", symbol: "€"),
        Info("GBP", "British Pound", symbol: "£"),
        Info("ISK", "Icelandic Króna", symbol: "kr"),
        Info("USD", "US Dollar", symbol: "$"),
        Info("USDT", "Tether", CurrencyKind.Crypto),
        Info("XAG", "Silver", CurrencyKind.Metal),
        Info("XAU", "Gold", CurrencyKind.Metal),
    ]);

    private static string[] Codes(CurrencyPickerViewModel vm) => vm.Results.Select(c => c.Code.Value).ToArray();

    [Fact]
    public void Ctor_NoSearch_AllInCatalogOrder()
    {
        var vm = new CurrencyPickerViewModel(_catalog);

        Assert.Equal(_catalog.All.Count, vm.Results.Count);
        Assert.Equal("AUD", vm.Results[0].Code.Value);
        Assert.True(vm.HasResults);
    }

    [Fact]
    public void Search_ExactCodeFirstThenPrefix()
    {
        var vm = new CurrencyPickerViewModel(_catalog) { SearchText = "usd" };

        Assert.Equal(["USD", "USDT"], Codes(vm));
    }

    [Fact]
    public void Search_NameWordPrefix_CaseInsensitive()
    {
        var vm = new CurrencyPickerViewModel(_catalog) { SearchText = "DOLLAR" };

        // L'alias « dollar » désigne USD : en tête, puis les autres dollars dans l'ordre du catalogue.
        Assert.Equal(["USD", "AUD", "CAD"], Codes(vm));
    }

    [Fact]
    public void Search_AccentInsensitive()
    {
        var vm = new CurrencyPickerViewModel(_catalog) { SearchText = "krona" };

        Assert.Equal(["ISK"], Codes(vm));
    }

    [Fact]
    public void Search_FrenchAlias_FindsCurrency()
    {
        var vm = new CurrencyPickerViewModel(_catalog) { SearchText = "livre sterling" };

        Assert.Equal(["GBP"], Codes(vm));
    }

    [Fact]
    public void Search_AliasOfCrypto_FindsCode()
    {
        var vm = new CurrencyPickerViewModel(_catalog) { SearchText = "ethereum" };
        Assert.Empty(vm.Results);
        Assert.False(vm.HasResults);

        vm.SearchText = "tether";
        Assert.Equal(["USDT"], Codes(vm));

        vm.SearchText = "or";
        Assert.Equal("XAU", vm.Results[0].Code.Value);
    }

    [Fact]
    public void Search_Symbol_FindsCurrency()
    {
        var vm = new CurrencyPickerViewModel(_catalog) { SearchText = "€" };

        Assert.Equal(["EUR"], Codes(vm));
    }

    [Fact]
    public void Search_NameContains_RankedLast()
    {
        var vm = new CurrencyPickerViewModel(_catalog) { SearchText = "ol" };

        // Aucun code ni nom ne commence par « ol » : noms qui le contiennent, dans l'ordre du catalogue.
        Assert.Equal(["AUD", "CAD", "USD", "XAU"], Codes(vm));
    }

    [Fact]
    public void KindFilter_RestrictsResults()
    {
        var vm = new CurrencyPickerViewModel(_catalog);

        vm.SetKindFilterCommand.Execute(CurrencyKind.Metal);
        Assert.Equal(["XAG", "XAU"], Codes(vm));

        vm.SearchText = "us";
        Assert.Empty(vm.Results);

        vm.KindFilter = CurrencyKind.Crypto;
        Assert.Equal(["USDT"], Codes(vm));

        vm.SetKindFilterCommand.Execute(null);
        Assert.Equal(["USD", "USDT", "AUD"], Codes(vm));
    }

    [Fact]
    public void Reset_ClearsSearchAndFilter()
    {
        var vm = new CurrencyPickerViewModel(_catalog) { SearchText = "eur", KindFilter = CurrencyKind.Fiat };

        vm.ResetCommand.Execute(null);

        Assert.Equal(string.Empty, vm.SearchText);
        Assert.Null(vm.KindFilter);
        Assert.Equal(_catalog.All.Count, vm.Results.Count);
    }

    [Fact]
    public void Choose_RaisesCurrencyChosen()
    {
        var vm = new CurrencyPickerViewModel(_catalog) { SearchText = "gbp" };
        CurrencyInfo? chosen = null;
        vm.CurrencyChosen += (_, c) => chosen = c;

        vm.ChooseFirstCommand.Execute(null);
        Assert.Equal("GBP", chosen?.Code.Value);

        vm.ChooseCommand.Execute(_catalog.All[3]);
        Assert.Equal("EUR", chosen?.Code.Value);
    }

    [Fact]
    public void ChooseFirst_NoResult_DoesNothing()
    {
        var vm = new CurrencyPickerViewModel(_catalog) { SearchText = "zzz" };
        var raised = false;
        vm.CurrencyChosen += (_, _) => raised = true;

        vm.ChooseFirstCommand.Execute(null);

        Assert.False(raised);
    }

    [Fact]
    public void ShowFavoriteAction_FalseByDefault_StarIgnored()
    {
        var vm = new CurrencyPickerViewModel(_catalog);
        var raised = false;
        vm.FavoriteRequested += (_, _) => raised = true;

        Assert.False(vm.ShowFavoriteAction);
        vm.AddToFavoritesCommand.Execute(_catalog.All[2]);
        vm.AddFirstToFavoritesCommand.Execute(null);

        Assert.False(raised);
    }

    [Fact]
    public void AddToFavorites_RaisesFavoriteRequested_NotCurrencyChosen()
    {
        var vm = new CurrencyPickerViewModel(_catalog) { ShowFavoriteAction = true };
        CurrencyInfo? requested = null;
        var chosen = false;
        vm.FavoriteRequested += (_, c) => requested = c;
        vm.CurrencyChosen += (_, _) => chosen = true;

        vm.AddToFavoritesCommand.Execute(_catalog.All[2]);

        Assert.Equal("CAD", requested?.Code.Value);
        Assert.False(chosen);
    }

    [Fact]
    public void AddFirstToFavorites_FirstResult_NoResultDoesNothing()
    {
        var vm = new CurrencyPickerViewModel(_catalog) { ShowFavoriteAction = true, SearchText = "gbp" };
        CurrencyInfo? requested = null;
        vm.FavoriteRequested += (_, c) => requested = c;

        vm.AddFirstToFavoritesCommand.Execute(null);
        Assert.Equal("GBP", requested?.Code.Value);

        requested = null;
        vm.SearchText = "zzz";
        vm.AddFirstToFavoritesCommand.Execute(null);
        Assert.Null(requested);
    }

    [Fact]
    public void RefreshResults_AfterCatalogChange_UsesNewList()
    {
        var vm = new CurrencyPickerViewModel(_catalog) { SearchText = "jp" };
        Assert.Empty(vm.Results);

        _catalog.All = [.. _catalog.All, Info("JPY", "Japanese Yen", symbol: "¥")];
        vm.RefreshResults();

        Assert.Equal(["JPY"], Codes(vm));
    }
}
