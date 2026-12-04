using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using WinRT;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Presentation.Localization;
using xRate.Presentation.ViewModels;

// Types .NET que XAML reçoit « en object » (ItemsSource, Tag, Command… via x:Bind ou le code-behind de xRate.App).
//
// Le setter x:Bind généré prend un System.Object : le générateur CsWinRT de l'app ne voit donc pas le type concret et
// ne génère pas sa vtable COM. À l'exécution, CsWinRT retombe alors sur un repli par réflexion
// (TypeExtensions.GetAbiToProjectionVftblPtr) que le trimming de la Release casse : NullReferenceException puis
// plantage XAML (0xc000027b) au lancement. Chaque type listé ici reçoit une vtable générée à la compilation
// (CsWinRTAotOptimizerEnabled=true dans xRate.Presentation.csproj ; aucune réflexion, aucune dépendance WinUI).
//
// Règle : toute collection ou tout objet .NET nouvellement passé à XAML doit être ajouté ici, avec son type
// d'exécution réel (ObservableCollection<T>, List<T>, T[]…) et le type de ses éléments s'il implémente une
// interface projetée (INotifyPropertyChanged, ICommand…). Le test XamlExposedTypesTests le vérifie.

// --- Collections (ItemsSource) ---
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<FavoriteRowViewModel>))]       // FavoritesViewModel.Rows
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<AlertItemViewModel>))]         // AlertsViewModel.Items
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<ConversionHistoryItemViewModel>))] // ConversionHistoryViewModel.Items
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<CompactRowViewModel>))]        // CompactViewModel.Rows
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<CurrencyInfo>))]               // OnboardingViewModel.Favorites
[assembly: GeneratedWinRTExposedExternalType(typeof(List<CurrencyInfo>))]                               // CurrencyPickerViewModel.Results (résultats)
[assembly: GeneratedWinRTExposedExternalType(typeof(CurrencyInfo[]))]                                   // CurrencyPickerViewModel.Results (vide initial)
[assembly: GeneratedWinRTExposedExternalType(typeof(List<CurrencyItem>))]                               // V1MainView : CurrencyMapper.SupportedCurrencies
[assembly: GeneratedWinRTExposedExternalType(typeof(ComparisonSeriesViewModel[]))]                      // ComparisonViewModel.Slots (puces Compare)
[assembly: GeneratedWinRTExposedExternalType(typeof(List<ComparisonSeriesViewModel>))]                  // ComparisonViewModel.Slots (garde-fou : liste typée par interface)
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<CompareChipViewModel>))]      // ChartViewModel.CompareChips (puces Compare)
[assembly: GeneratedWinRTExposedExternalType(typeof(string[]))]                                         // ComparisonViewModel.Codes (garde-fou : codes passés à XAML en object)
[assembly: GeneratedWinRTExposedExternalType(typeof(List<string>))]                                     // idem (garde-fou : liste typée par interface)

// --- Éléments et objets (DataTemplate, SelectedItem, Tag) ---
[assembly: GeneratedWinRTExposedExternalType(typeof(FavoriteRowViewModel))]
[assembly: GeneratedWinRTExposedExternalType(typeof(AlertItemViewModel))]
[assembly: GeneratedWinRTExposedExternalType(typeof(ConversionHistoryItemViewModel))]
[assembly: GeneratedWinRTExposedExternalType(typeof(CompactRowViewModel))]
[assembly: GeneratedWinRTExposedExternalType(typeof(CurrencyInfo))]
[assembly: GeneratedWinRTExposedExternalType(typeof(CurrencyItem))]
[assembly: GeneratedWinRTExposedExternalType(typeof(ComparisonViewModel))]                              // ChartViewModel.Comparison
[assembly: GeneratedWinRTExposedExternalType(typeof(ComparisonSeriesViewModel))]                        // ComparisonViewModel.Series1..4, Slots, CompareChipViewModel.Series
[assembly: GeneratedWinRTExposedExternalType(typeof(CompareChipViewModel))]                             // ChartViewModel.CompareChips (DataTemplate)

// --- Commandes (Command="{x:Bind …Command}") ---
[assembly: GeneratedWinRTExposedExternalType(typeof(RelayCommand))]
[assembly: GeneratedWinRTExposedExternalType(typeof(AsyncRelayCommand))]

// Commandes paramétrées ([RelayCommand] sur une méthode à paramètre) : le Toolkit instancie RelayCommand<T> /
// AsyncRelayCommand<T>. Certaines sont affectées par le code-behind (menus construits en code), d'autres liées par
// x:Bind : toutes sont déclarées (garde-fou : ViewModelCommandsExposedTests).
[assembly: GeneratedWinRTExposedExternalType(typeof(RelayCommand<ConversionHistoryItemViewModel>))]      // HistoryPanel : Copy result (menu), ReloadCommand
[assembly: GeneratedWinRTExposedExternalType(typeof(AsyncRelayCommand<ConversionHistoryItemViewModel>))] // HistoryPanel : Remove (menu)
[assembly: GeneratedWinRTExposedExternalType(typeof(RelayCommand<string>))]                              // FavoriteRowMenu : BeginEditCommand
[assembly: GeneratedWinRTExposedExternalType(typeof(AsyncRelayCommand<HistoryRange>))]                   // ChartViewModel.SelectRangeCommand
[assembly: GeneratedWinRTExposedExternalType(typeof(AsyncRelayCommand<string>))]                         // ChartViewModel.ToggleComparedCommand
[assembly: GeneratedWinRTExposedExternalType(typeof(RelayCommand<CurrencyKind?>))]                       // CurrencyPickerViewModel.SetKindFilterCommand
[assembly: GeneratedWinRTExposedExternalType(typeof(RelayCommand<CurrencyInfo>))]                        // CurrencyPicker.ChooseCommand, Onboarding.RemoveFavoriteCommand
[assembly: GeneratedWinRTExposedExternalType(typeof(RelayCommand<CurrencyCode>))]                        // SourceCardViewModel.ChangeSourceCommand

// --- Objets mis dans ComboBoxItem.Tag par le code-behind (garde-fou : CodeBehindXamlAssignmentsTests) ---
// Exception documentée : le générateur accepte ces types mais n'émet aucune vtable (ni enum .NET non projeté, ni record :
// aucune interface projetée). Le CCW se limite alors à IInspectable, sans le repli par réflexion sur les interfaces
// génériques qui plantait ; la déclaration reste pour signaler l'exposition (et couvrir un ajout futur d'interface).
[assembly: GeneratedWinRTExposedExternalType(typeof(FeePreset))]       // FeesSection : enum .NET (non projeté), boxé
[assembly: GeneratedWinRTExposedExternalType(typeof(LanguageOption))]  // LanguageSection : record
