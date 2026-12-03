using System.Reflection;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.Interop;

/// <summary>
/// Toute commande publique d'un ViewModel de xRate.Presentation peut finir dans <c>Command</c> (x:Bind ou code-behind) :
/// son type d'exécution réel doit avoir sa vtable CsWinRT générée (<c>Interop/XamlExposedTypes.cs</c>), sinon la
/// Release trimée plante à l'affectation (repli par réflexion). Les générateurs [RelayCommand] du Toolkit exposent une
/// interface et instancient toujours le type concret correspondant : <c>IRelayCommand&lt;T&gt;</c> -&gt;
/// <c>RelayCommand&lt;T&gt;</c>, <c>IAsyncRelayCommand&lt;T&gt;</c> -&gt; <c>AsyncRelayCommand&lt;T&gt;</c>, etc.
/// </summary>
public class ViewModelCommandsExposedTests
{
    private static readonly Assembly Presentation = typeof(FavoritesViewModel).Assembly;

    /// <summary>Type d'exécution d'une propriété de commande, ou null si on ne sait pas le déduire.</summary>
    internal static Type? RuntimeCommandType(Type declared)
    {
        if (!declared.IsInterface) return declared;
        if (declared == typeof(IRelayCommand)) return typeof(RelayCommand);
        if (declared == typeof(IAsyncRelayCommand)) return typeof(AsyncRelayCommand);
        if (declared.IsGenericType)
        {
            var definition = declared.GetGenericTypeDefinition();
            var argument = declared.GetGenericArguments()[0];
            if (definition == typeof(IAsyncRelayCommand<>)) return typeof(AsyncRelayCommand<>).MakeGenericType(argument);
            if (definition == typeof(IRelayCommand<>)) return typeof(RelayCommand<>).MakeGenericType(argument);
        }
        return null;
    }

    private static IEnumerable<PropertyInfo> CommandProperties() =>
        Presentation.GetExportedTypes()
            .Where(t => t.IsClass)
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(p => typeof(ICommand).IsAssignableFrom(p.PropertyType));

    [Fact]
    public void EveryViewModelCommand_HasGeneratedVtable()
    {
        var exposed = XamlExposedTypesTests.ExposedTypes();
        var properties = CommandProperties().ToList();
        Assert.NotEmpty(properties);

        var missing = new List<string>();
        foreach (var property in properties)
        {
            var runtime = RuntimeCommandType(property.PropertyType);
            var where = $"{property.DeclaringType!.Name}.{property.Name}";
            if (runtime is null) missing.Add($"{where} : type d'exécution inconnu pour {property.PropertyType} (déclarer le type concret)");
            else if (!exposed.Contains(runtime)) missing.Add($"{where} -> {runtime}");
        }

        Assert.True(missing.Count == 0, "À ajouter dans xRate.Presentation/Interop/XamlExposedTypes.cs :\n" + string.Join('\n', missing.Distinct()));
    }

    [Fact]
    public void GenericCommands_AreCovered()
    {
        // Garde-fou du test lui-même : il doit voir les commandes paramétrées passées à XAML par le code-behind.
        var runtimes = CommandProperties().Select(p => RuntimeCommandType(p.PropertyType)).ToHashSet();
        Assert.Contains(typeof(RelayCommand<ConversionHistoryItemViewModel>), runtimes);
        Assert.Contains(typeof(AsyncRelayCommand<ConversionHistoryItemViewModel>), runtimes);
        Assert.Contains(typeof(RelayCommand<string>), runtimes);
    }
}
