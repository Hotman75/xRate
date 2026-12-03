using System.Collections;
using System.ComponentModel;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinRT;
using xRate.Core.Helpers;
using xRate.Presentation.Tests.Localization;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.Interop;

/// <summary>
/// Garde-fou du plantage de la Release trimée (phase 10) : chaque collection ou objet .NET que XAML reçoit en object
/// (ItemsSource, éléments de DataTemplate, Command) doit avoir sa vtable COM générée à la compilation
/// (<c>[assembly: GeneratedWinRTExposedExternalType]</c> dans <c>xRate.Presentation/Interop/XamlExposedTypes.cs</c>).
/// Sans elle, CsWinRT retombe sur un repli par réflexion que le trimming casse
/// (NullReferenceException dans <c>TypeExtensions.GetAbiToProjectionVftblPtr</c>, puis 0xc000027b au lancement).
/// Ces tests ne dépendent pas de WinUI : ils lisent les .xaml de l'app comme du texte.
/// </summary>
public class XamlExposedTypesTests
{
    private static readonly Assembly Presentation = typeof(FavoritesViewModel).Assembly;

    private static readonly Regex ItemsSourceBinding = new(
        @"ItemsSource=""\{x:Bind\s+ViewModel\.(?<name>\w+)", RegexOptions.CultureInvariant);

    // L'attribut n'expose pas son type en propriété : on lit l'argument du constructeur.
    internal static HashSet<Type> ExposedTypes() =>
        Presentation.GetCustomAttributesData()
            .Where(a => a.AttributeType == typeof(GeneratedWinRTExposedExternalTypeAttribute))
            .Select(a => (Type)a.ConstructorArguments[0].Value!)
            .ToHashSet();

    private static IEnumerable<string> AppXamlFiles() =>
        Directory.EnumerateFiles(RepoPaths.AppProject, "*.xaml", SearchOption.AllDirectories)
            .Where(f =>
            {
                var rel = RepoPaths.Relative(f);
                return !rel.Contains("/obj/", StringComparison.Ordinal) && !rel.Contains("/bin/", StringComparison.Ordinal);
            });

    /// <summary>Propriétés de ViewModels (ObservableObject publics) portant ce nom et de type collection.</summary>
    private static IEnumerable<PropertyInfo> CollectionProperties(string name) =>
        Presentation.GetExportedTypes()
            .Where(t => t.IsClass && typeof(ObservableObject).IsAssignableFrom(t))
            .Select(t => t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance))
            .Where(p => p is not null && p.PropertyType != typeof(string) && typeof(IEnumerable).IsAssignableFrom(p.PropertyType))!;

    private static Type? ElementType(Type collection) =>
        collection.IsArray
            ? collection.GetElementType()
            : collection.GetInterfaces().Append(collection)
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                ?.GetGenericArguments()[0];

    /// <summary>Types d'exécution à couvrir pour une propriété : elle-même si concrète, sinon List&lt;T&gt; et T[] (convention).</summary>
    private static IEnumerable<Type> RuntimeTypes(Type declared)
    {
        if (!declared.IsInterface)
        {
            yield return declared;
            yield break;
        }
        var element = ElementType(declared) ?? typeof(object);
        yield return typeof(List<>).MakeGenericType(element);
        yield return element.MakeArrayType();
    }

    [Fact]
    public void EveryXamlItemsSource_HasGeneratedVtables()
    {
        var exposed = ExposedTypes();
        var names = AppXamlFiles()
            .SelectMany(f => ItemsSourceBinding.Matches(File.ReadAllText(f)).Select(m => (File: RepoPaths.Relative(f), Name: m.Groups["name"].Value)))
            .ToList();

        Assert.NotEmpty(names);
        var missing = new List<string>();
        foreach (var (file, name) in names)
        {
            var properties = CollectionProperties(name).ToList();
            if (properties.Count == 0) missing.Add($"{file} : ViewModel.{name} introuvable dans xRate.Presentation");
            foreach (var property in properties)
            {
                foreach (var runtime in RuntimeTypes(property.PropertyType))
                {
                    if (!exposed.Contains(runtime)) missing.Add($"{file} : {property.DeclaringType!.Name}.{name} -> {runtime}");
                }
                if (ElementType(property.PropertyType) is { } element
                    && typeof(INotifyPropertyChanged).IsAssignableFrom(element)
                    && !exposed.Contains(element))
                {
                    missing.Add($"{file} : élément {element} de {property.DeclaringType!.Name}.{name}");
                }
            }
        }

        Assert.True(missing.Count == 0, "À ajouter dans xRate.Presentation/Interop/XamlExposedTypes.cs :\n" + string.Join('\n', missing));
    }

    [Fact]
    public void EveryObservableCollectionOfViewModels_HasGeneratedVtables()
    {
        var exposed = ExposedTypes();
        var missing = Presentation.GetExportedTypes()
            .Where(t => t.IsClass && typeof(ObservableObject).IsAssignableFrom(t))
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Select(p => p.PropertyType)
            .Where(t => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(System.Collections.ObjectModel.ObservableCollection<>))
            .Distinct()
            .Where(t => !exposed.Contains(t))
            .Select(t => t.ToString())
            .ToList();

        Assert.True(missing.Count == 0, "À ajouter dans xRate.Presentation/Interop/XamlExposedTypes.cs :\n" + string.Join('\n', missing));
    }

    [Fact]
    public void BoundCommandsAndLegacyList_AreExposed()
    {
        var exposed = ExposedTypes();
        bool usesCommands = AppXamlFiles().Any(f => File.ReadAllText(f).Contains("Command=\"{x:Bind", StringComparison.Ordinal));

        Assert.True(usesCommands);
        Assert.Contains(typeof(RelayCommand), exposed);
        Assert.Contains(typeof(AsyncRelayCommand), exposed);
        Assert.Contains(typeof(List<CurrencyItem>), exposed); // V1MainView : ItemsSource = CurrencyMapper.SupportedCurrencies
    }

    /// <summary>
    /// Le générateur CsWinRT a bien produit les vtables (CsWinRTAotOptimizerEnabled et AllowUnsafeBlocks actifs dans
    /// xRate.Presentation.csproj). Lit la table générée (détail d'implémentation de CsWinRT 2.x, nom stable).
    /// </summary>
    [Fact]
    public void GeneratedLookup_ReturnsVtables_ForEveryExposedTypeWithProjectedInterfaces()
    {
        var lookupType = Presentation.GetType("WinRT.xRate_PresentationGenericHelpers.GlobalVtableLookup");
        Assert.NotNull(lookupType);
        var lookup = lookupType.GetMethod("LookupVtableEntries", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(lookup);

        var needingVtables = ExposedTypes().Where(t =>
            typeof(IEnumerable).IsAssignableFrom(t)
            || typeof(INotifyPropertyChanged).IsAssignableFrom(t)
            || typeof(ICommand).IsAssignableFrom(t)).ToList();
        Assert.NotEmpty(needingVtables);

        var missing = needingVtables
            .Where(t => lookup.Invoke(null, [t]) is not Array { Length: > 0 })
            .Select(t => t.ToString())
            .ToList();

        Assert.True(missing.Count == 0, "Vtables non générées par CsWinRT :\n" + string.Join('\n', missing));
    }
}
