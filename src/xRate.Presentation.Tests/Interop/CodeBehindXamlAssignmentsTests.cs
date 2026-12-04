using System.Text.RegularExpressions;
using xRate.Core.Helpers;
using xRate.Core.Settings;
using xRate.Presentation.Localization;
using xRate.Presentation.Tests.Localization;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.Interop;

/// <summary>
/// Le code-behind de xRate.App passe aussi des objets .NET à XAML (<c>Command =</c>, <c>Tag =</c>…) : le générateur
/// CsWinRT de l'app ne voit que des propriétés typées object, donc chaque type d'exécution doit être déclaré dans
/// <c>xRate.Presentation/Interop/XamlExposedTypes.cs</c>. Ce test scanne les <c>*.xaml.cs</c> : toute affectation
/// nouvelle doit être ajoutée à <see cref="KnownAssignments"/> avec son type réel (ce qui force la réflexion sur la
/// déclaration), et chaque type .NET listé doit être déclaré.
/// </summary>
public class CodeBehindXamlAssignmentsTests
{
    private static readonly Regex Assignment = new(
        @"(?<![\w])(?<prop>Command|CommandParameter|Tag|ItemsSource|DataContext)\s*=(?!=)\s*(?<expr>[^;,\r\n}]+)",
        RegexOptions.CultureInvariant);

    /// <summary>Type d'exécution de la commande <paramref name="name"/> d'un ViewModel (convention du Toolkit).</summary>
    private static Type Cmd<TViewModel>(string name) =>
        ViewModelCommandsExposedTests.RuntimeCommandType(typeof(TViewModel).GetProperty(name)!.PropertyType)
        ?? throw new InvalidOperationException($"{typeof(TViewModel).Name}.{name}");

    /// <summary>
    /// (fichier relatif, propriété, expression) -&gt; type d'exécution passé à XAML.
    /// Mettre à jour à chaque nouvelle affectation, puis déclarer le type dans XamlExposedTypes.cs.
    /// </summary>
    private static readonly Dictionary<(string File, string Property, string Expression), Type> KnownAssignments = new()
    {
        // Menu contextuel de l'historique (construit en code).
        [("src/xRate.App/Views/HistoryPanel.xaml.cs", "Command", "vm.CopyResultCommand")] = Cmd<ConversionHistoryViewModel>(nameof(ConversionHistoryViewModel.CopyResultCommand)),
        [("src/xRate.App/Views/HistoryPanel.xaml.cs", "Command", "vm.RemoveCommand")] = Cmd<ConversionHistoryViewModel>(nameof(ConversionHistoryViewModel.RemoveCommand)),
        [("src/xRate.App/Views/HistoryPanel.xaml.cs", "CommandParameter", "item")] = typeof(ConversionHistoryItemViewModel),
        // Menu d'une favorite (suit le recyclage des conteneurs).
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.BeginEditCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.BeginEditCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.CopyAmountCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.CopyAmountCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.CopyAmountWithCodeCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.CopyAmountWithCodeCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.CopyRateCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.CopyRateCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.MoveUpCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.MoveUpCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.MoveDownCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.MoveDownCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.RemoveCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.RemoveCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.AddToFavoritesCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.AddToFavoritesCommand)),
        // ComboBoxItem.Tag remplis en code (réglages).
        [("src/xRate.App/Views/FeesSection.xaml.cs", "Tag", "preset")] = typeof(FeePreset),
        [("src/xRate.App/Views/LanguageSection.xaml.cs", "Tag", "option")] = typeof(LanguageOption),
        // Écran v1 : liste des devises prises en charge.
        [("src/xRate.App/Views/Legacy/V1MainView.xaml.cs", "ItemsSource", "CurrencyMapper.SupportedCurrencies")] = typeof(List<CurrencyItem>),
    };

    private static IEnumerable<(string File, string Property, string Expression)> ScanCodeBehind() =>
        Directory.EnumerateFiles(RepoPaths.AppProject, "*.xaml.cs", SearchOption.AllDirectories)
            .Select(f => (Path: f, Rel: RepoPaths.Relative(f)))
            .Where(f => !f.Rel.Contains("/obj/", StringComparison.Ordinal) && !f.Rel.Contains("/bin/", StringComparison.Ordinal))
            .SelectMany(f => File.ReadLines(f.Path)
                .Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal))
                .SelectMany(line => Assignment.Matches(line))
                .Select(m => (f.Rel, m.Groups["prop"].Value, m.Groups["expr"].Value.Trim())));

    [Fact]
    public void EveryCodeBehindAssignment_IsKnown()
    {
        var found = ScanCodeBehind().Distinct().ToList();
        Assert.NotEmpty(found);

        var unknown = found.Where(a => !KnownAssignments.ContainsKey(a))
            .Select(a => $"{a.File} : {a.Property} = {a.Expression}")
            .ToList();
        var stale = KnownAssignments.Keys.Where(k => !found.Contains(k))
            .Select(k => $"{k.File} : {k.Property} = {k.Expression}")
            .ToList();

        Assert.True(unknown.Count == 0,
            "Affectations à XAML non répertoriées (ajouter à KnownAssignments et déclarer le type dans XamlExposedTypes.cs) :\n"
            + string.Join('\n', unknown));
        Assert.True(stale.Count == 0, "Entrées de KnownAssignments introuvables dans le code-behind :\n" + string.Join('\n', stale));
    }

    [Fact]
    public void EveryCodeBehindType_IsExposed()
    {
        var exposed = XamlExposedTypesTests.ExposedTypes();
        var missing = KnownAssignments.Values.Distinct()
            .Where(t => !exposed.Contains(t))
            .Select(t => t.ToString())
            .ToList();

        Assert.True(missing.Count == 0, "À ajouter dans xRate.Presentation/Interop/XamlExposedTypes.cs :\n" + string.Join('\n', missing));
    }
}
