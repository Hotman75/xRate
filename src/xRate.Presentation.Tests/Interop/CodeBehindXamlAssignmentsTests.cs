using System.Text.RegularExpressions;
using xRate.Core.Helpers;
using xRate.Core.Settings;
using xRate.Presentation.Localization;
using xRate.Presentation.Tests.Localization;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.Interop;

/// <summary>
/// The code-behind of xRate.App also passes .NET objects to XAML (<c>Command =</c>, <c>Tag =</c>...): the app's
/// CsWinRT generator only sees properties typed object, so each runtime type must be declared in
/// <c>xRate.Presentation/Interop/XamlExposedTypes.cs</c>. This test scans the <c>*.xaml.cs</c> files: any new
/// assignment must be added to <see cref="KnownAssignments"/> with its actual type (which forces thinking about the
/// declaration), and each .NET type listed must be declared.
/// </summary>
public class CodeBehindXamlAssignmentsTests
{
    private static readonly Regex Assignment = new(
        @"(?<![\w])(?<prop>Command|CommandParameter|Tag|ItemsSource|DataContext)\s*=(?!=)\s*(?<expr>[^;,\r\n}]+)",
        RegexOptions.CultureInvariant);

    /// <summary>Runtime type of the command <paramref name="name"/> of a view model (Toolkit convention).</summary>
    private static Type Cmd<TViewModel>(string name) =>
        ViewModelCommandsExposedTests.RuntimeCommandType(typeof(TViewModel).GetProperty(name)!.PropertyType)
        ?? throw new InvalidOperationException($"{typeof(TViewModel).Name}.{name}");

    /// <summary>
    /// (relative file, property, expression) -&gt; runtime type passed to XAML.
    /// Update with each new assignment, then declare the type in XamlExposedTypes.cs.
    /// </summary>
    private static readonly Dictionary<(string File, string Property, string Expression), Type> KnownAssignments = new()
    {
        // History context menu (built in code).
        [("src/xRate.App/Views/HistoryPanel.xaml.cs", "Command", "vm.CopyResultCommand")] = Cmd<ConversionHistoryViewModel>(nameof(ConversionHistoryViewModel.CopyResultCommand)),
        [("src/xRate.App/Views/HistoryPanel.xaml.cs", "Command", "vm.CopyReceiptCommand")] = Cmd<ConversionHistoryViewModel>(nameof(ConversionHistoryViewModel.CopyReceiptCommand)),
        [("src/xRate.App/Views/HistoryPanel.xaml.cs", "Command", "vm.RemoveCommand")] = Cmd<ConversionHistoryViewModel>(nameof(ConversionHistoryViewModel.RemoveCommand)),
        [("src/xRate.App/Views/HistoryPanel.xaml.cs", "CommandParameter", "item")] = typeof(ConversionHistoryItemViewModel),
        // Menu of a favorite (follows container recycling).
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.BeginEditCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.BeginEditCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.CopyAmountCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.CopyAmountCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.CopyAmountWithCodeCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.CopyAmountWithCodeCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.CopyRateCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.CopyRateCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.CopyReceiptCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.CopyReceiptCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.MoveUpCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.MoveUpCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.MoveDownCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.MoveDownCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.RemoveCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.RemoveCommand)),
        [("src/xRate.App/Views/FavoriteRowMenu.xaml.cs", "Command", "value?.AddToFavoritesCommand")] = Cmd<FavoriteRowViewModel>(nameof(FavoriteRowViewModel.AddToFavoritesCommand)),
        // ComboBoxItem.Tag filled in code (settings).
        [("src/xRate.App/Views/FeesSection.xaml.cs", "Tag", "preset")] = typeof(FeePreset),
        [("src/xRate.App/Views/LanguageSection.xaml.cs", "Tag", "option")] = typeof(LanguageOption),
        // v1 screen: list of supported currencies.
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
