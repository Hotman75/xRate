using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using WinRT;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Presentation.Localization;
using xRate.Presentation.ViewModels;

// .NET types that XAML receives "as object" (ItemsSource, Tag, Command... via x:Bind or the code-behind of xRate.App).
//
// The generated x:Bind setter takes a System.Object: the app's CsWinRT generator therefore does not see the concrete type and
// does not generate its COM vtable. At run time, CsWinRT then falls back to a reflection-based path
// (TypeExtensions.GetAbiToProjectionVftblPtr) that Release trimming breaks: NullReferenceException then
// XAML crash (0xc000027b) at launch. Each type listed here gets a vtable generated at compile time
// (CsWinRTAotOptimizerEnabled=true in xRate.Presentation.csproj; no reflection, no WinUI dependency).
//
// Rule: any .NET collection or object newly passed to XAML must be added here, with its actual
// runtime type (ObservableCollection<T>, List<T>, T[]...) and the type of its elements if it implements a
// projected interface (INotifyPropertyChanged, ICommand...). The XamlExposedTypesTests test checks this.

// --- Collections (ItemsSource) ---
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<FavoriteRowViewModel>))]       // FavoritesViewModel.Rows
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<AlertItemViewModel>))]         // AlertsViewModel.Items
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<ConversionHistoryItemViewModel>))] // ConversionHistoryViewModel.Items
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<CompactRowViewModel>))]        // CompactViewModel.Rows
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<CurrencyInfo>))]               // OnboardingViewModel.Favorites
[assembly: GeneratedWinRTExposedExternalType(typeof(List<CurrencyInfo>))]                               // CurrencyPickerViewModel.Results (results)
[assembly: GeneratedWinRTExposedExternalType(typeof(CurrencyInfo[]))]                                   // CurrencyPickerViewModel.Results (vide initial)
[assembly: GeneratedWinRTExposedExternalType(typeof(List<CurrencyItem>))]                               // V1MainView : CurrencyMapper.SupportedCurrencies
[assembly: GeneratedWinRTExposedExternalType(typeof(ComparisonSeriesViewModel[]))]                      // ComparisonViewModel.Slots (puces Compare)
[assembly: GeneratedWinRTExposedExternalType(typeof(List<ComparisonSeriesViewModel>))]                  // ComparisonViewModel.Slots (safeguard: list typed by interface)
[assembly: GeneratedWinRTExposedExternalType(typeof(ObservableCollection<CompareChipViewModel>))]      // ChartViewModel.CompareChips (puces Compare)
[assembly: GeneratedWinRTExposedExternalType(typeof(string[]))]                                         // ComparisonViewModel.Codes (safeguard: codes passed to XAML as object)
[assembly: GeneratedWinRTExposedExternalType(typeof(List<string>))]                                     // same (safeguard: list typed by interface)

// --- Elements and objects (DataTemplate, SelectedItem, Tag) ---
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

// Parameterized commands ([RelayCommand] on a method with a parameter): the Toolkit instantiates RelayCommand<T> /
// AsyncRelayCommand<T>. Some are assigned by the code-behind (menus built in code), others bound through
// x:Bind: all are declared (safeguard: ViewModelCommandsExposedTests).
[assembly: GeneratedWinRTExposedExternalType(typeof(RelayCommand<ConversionHistoryItemViewModel>))]      // HistoryPanel : Copy result (menu), ReloadCommand
[assembly: GeneratedWinRTExposedExternalType(typeof(AsyncRelayCommand<ConversionHistoryItemViewModel>))] // HistoryPanel : Remove (menu)
[assembly: GeneratedWinRTExposedExternalType(typeof(RelayCommand<string>))]                              // FavoriteRowMenu : BeginEditCommand
[assembly: GeneratedWinRTExposedExternalType(typeof(AsyncRelayCommand<HistoryRange>))]                   // ChartViewModel.SelectRangeCommand
[assembly: GeneratedWinRTExposedExternalType(typeof(AsyncRelayCommand<string>))]                         // ChartViewModel.ToggleComparedCommand
[assembly: GeneratedWinRTExposedExternalType(typeof(RelayCommand<CurrencyKind?>))]                       // CurrencyPickerViewModel.SetKindFilterCommand
[assembly: GeneratedWinRTExposedExternalType(typeof(RelayCommand<CurrencyInfo>))]                        // CurrencyPicker.ChooseCommand, Onboarding.RemoveFavoriteCommand
[assembly: GeneratedWinRTExposedExternalType(typeof(RelayCommand<CurrencyCode>))]                        // SourceCardViewModel.ChangeSourceCommand

// --- Objects put in ComboBoxItem.Tag by the code-behind (safeguard: CodeBehindXamlAssignmentsTests) ---
// Documented exception: the generator accepts these types but emits no vtable (neither an unprojected .NET enum nor a record:
// no projected interface). The CCW is then limited to IInspectable, without the reflection fallback on generic
// interfaces that used to crash; the declaration stays to flag the exposure (and cover a future interface addition).
[assembly: GeneratedWinRTExposedExternalType(typeof(FeePreset))]       // FeesSection: .NET enum (unprojected), boxed
[assembly: GeneratedWinRTExposedExternalType(typeof(LanguageOption))]  // LanguageSection : record
