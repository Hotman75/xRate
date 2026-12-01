using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// "Rate alerts" section (T16, Settings): status, empty state, list of alerts (summary, state, on/off switch, Edit,
/// Delete), "New alert". The editor opens INLINE (an <see cref="AlertEditorView"/> placed in the section while
/// <see cref="AlertsViewModel.InlineEditor"/> is not null; no nested Flyout) and takes the place of the "New alert"
/// button. Only the editors opened from the section are shown here ("Create alert…" of a favorite has its own Flyout).
/// The owner assigns <see cref="ViewModel"/> and calls <see cref="AlertsViewModel.LoadAsync"/> when the section opens.
/// </summary>
public sealed partial class AlertsSection : UserControl
{
    private AlertsViewModel? _viewModel;
    private AlertEditorView? _editorView;

    public AlertsSection()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>ViewModel bound with compiled x:Bind; the editor already open on it (if any) is shown.</summary>
    public AlertsViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            if (ReferenceEquals(_viewModel, value)) return;
            if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            HideEditor();
            _viewModel = value;
            if (_viewModel is not null) _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            Bindings?.Update();
            ShowEditor(_viewModel?.InlineEditor);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AlertsViewModel.InlineEditor)) ShowEditor(_viewModel?.InlineEditor);
    }

    /// <summary>Section shown again (Settings reopened): shows the inline editor still open, if any.</summary>
    private void OnLoaded(object sender, RoutedEventArgs e) => ShowEditor(_viewModel?.InlineEditor);

    /// <summary>
    /// Section closing (Settings flyout closed): the inline editor is canceled, otherwise it would stay open in the
    /// ViewModel while invisible. An editor of the favorite menu (Flyout) is not touched.
    /// </summary>
    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _viewModel?.CancelInlineEditor();
        HideEditor();
    }

    private void ShowEditor(AlertEditorViewModel? editor)
    {
        if (editor is null)
        {
            HideEditor();
            return;
        }
        if (_editorView is not null && ReferenceEquals(_editorView.ViewModel, editor)) return;

        _editorView ??= new AlertEditorView { HorizontalAlignment = HorizontalAlignment.Stretch };
        _editorView.ViewModel = editor;
        EditorHost.Content = _editorView;
        EditorHost.Visibility = Visibility.Visible;
        NewAlertButton.Visibility = Visibility.Collapsed;
        _editorView.FocusThreshold();
        _editorView.StartBringIntoView();
    }

    private void HideEditor()
    {
        if (_editorView is null || EditorHost.Visibility == Visibility.Collapsed) return;
        bool hadFocus = IsFocusInside(_editorView);
        _editorView.ViewModel = null;
        EditorHost.Content = null;
        EditorHost.Visibility = Visibility.Collapsed;
        NewAlertButton.Visibility = Visibility.Visible;
        if (hadFocus && NewAlertButton.IsEnabled) NewAlertButton.Focus(FocusState.Programmatic);
    }

    private bool IsFocusInside(UIElement element)
    {
        if (XamlRoot is null) return false;
        var focused = FocusManager.GetFocusedElement(XamlRoot) as DependencyObject;
        while (focused is not null)
        {
            if (ReferenceEquals(focused, element)) return true;
            focused = VisualTreeHelper.GetParent(focused);
        }
        return false;
    }

    // ---------- x:Bind functions (one per usage) ----------

    /// <summary>Empty state: shown when there is no alert.</summary>
    internal static Visibility EmptyVisibility(bool hasItems) => hasItems ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>List: shown when there is at least one alert.</summary>
    internal static Visibility ListVisibility(bool hasItems) => hasItems ? Visibility.Visible : Visibility.Collapsed;
}
