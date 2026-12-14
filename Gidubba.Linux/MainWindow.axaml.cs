using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TableForge.Domain;
using TableForge.ViewModels;
using TableForge.Views;

namespace TableForge;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        Opened += (_, _) =>
        {
            FitToScreen();
            FocusStartingPoint();
        };
        LayoutUpdated += OnLayoutUpdated;
        DataContextChanged += OnDataContextChanged;

        // A click on a table opens it, even if it is already highlighted (selection itself only highlights).
        TablesList.AddHandler(PointerPressedEvent, OnTablePointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        TablesList.AddHandler(PointerReleasedEvent, OnTablePointerReleased, RoutingStrategies.Bubble, handledEventsToo: true);

        Closing += OnClosing;
    }

    private MainViewModel? _subscribed;
    private TableSummary? _highlightBeforeClick;
    private ListBoxItem? _pressedTableItem;
    private RollView? _rollView;
    private bool _closeConfirmed;

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribed is not null)
        {
            _subscribed.CollectionCreated -= OnCollectionCreated;
            _subscribed.PropertyChanged -= OnViewModelChanged;
            _subscribed.Collections.CollectionChanged -= OnCollectionsChanged;
        }
        _subscribed = DataContext as MainViewModel;
        if (_subscribed is not null)
        {
            _subscribed.CollectionCreated += OnCollectionCreated;
            _subscribed.PropertyChanged += OnViewModelChanged;
            _subscribed.Collections.CollectionChanged += OnCollectionsChanged;
        }
        UpdateNewCollectionEditor();
    }

    // ---- Leaving with unsaved table work: ask first (Keep editing is the default) ---------------------------------------

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeConfirmed || DataContext is not MainViewModel vm) return;
        // Ask after this event has returned (no question when nothing is unsaved), then close again if the draft may go.
        e.Cancel = true;
        Dispatcher.UIThread.Post(() =>
        {
            if (!vm.ConfirmLeaveWorkspace()) return;
            _closeConfirmed = true;
            Close();
        });
    }

    // ---- Manage collection ----------------------------------------------------------------------------------------------

    private void ManageCollection_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Down) return;
        ManageCollectionButton.Flyout?.ShowAt(ManageCollectionButton);
        e.Handled = true;
    }

    private void NewCollection_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        if (vm.Collections.Count > 0) vm.IsNewCollectionEditorOpen = true;
        Dispatcher.UIThread.Post(() => NewCollectionBox.Focus(), DispatcherPriority.Background);
    }

    private void NewCollectionBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || DataContext is not MainViewModel vm) return;
        vm.NewCollectionName = "";
        vm.IsNewCollectionEditorOpen = false;
        if (vm.Collections.Count > 0) ManageCollectionButton.Focus();
        e.Handled = true;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsNewCollectionEditorOpen)) UpdateNewCollectionEditor();
    }

    private void OnCollectionsChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateNewCollectionEditor();

    /// <summary>The new-collection box: always there while there is no collection, otherwise only after New collection….</summary>
    private void UpdateNewCollectionEditor() =>
        NewCollectionEditor.IsVisible = DataContext is MainViewModel vm && (vm.Collections.Count == 0 || vm.IsNewCollectionEditorOpen);

    /// <summary>Never open larger than the screen's usable area (the default suits a 1080p display, not a 768-pixel laptop).</summary>
    private void FitToScreen()
    {
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen is null) return;
        var scale = screen.Scaling <= 0 ? 1 : screen.Scaling;
        var area = screen.WorkingArea;
        Width = Math.Min(Width, Math.Max(MinWidth, area.Width / scale - 20));
        Height = Math.Min(Height, Math.Max(MinHeight, area.Height / scale - 20));
    }

    /// <summary>A brand-new user starts in the collection name box; otherwise the search box, ready to find a table.</summary>
    private void FocusStartingPoint()
    {
        if (DataContext is MainViewModel { Collections.Count: 0 }) NewCollectionBox.Focus();
        else TableFilterBox.Focus();
    }

    private void OnTablePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        _pressedTableItem = (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true);
        _highlightBeforeClick = (DataContext as MainViewModel)?.HighlightedTable;
    }

    /// <summary>Clicking opens the highlighted table. If an unsaved draft stays, put the highlight back where the click found it.</summary>
    private void OnTablePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        var pressed = _pressedTableItem;
        _pressedTableItem = null;
        if (e.InitialPressMouseButton != MouseButton.Left) return;
        if (DataContext is not MainViewModel vm) return;
        var item = (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true);
        if (item is not null && ReferenceEquals(item.DataContext, vm.HighlightedTable) && !vm.TryOpenSelectedTable()
            && ReferenceEquals(pressed, item))
            vm.HighlightedTable = _highlightBeforeClick;
    }

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        FitTableList();
        FitRecentRolls();
    }

    /// <summary>
    /// The table list fills the left pane down to its Edit/Delete buttons, but never shrinks below 160 px: on a short window the pane
    /// scrolls a little instead. Its place in the pane does not depend on its own height, so this settles at once.
    /// </summary>
    private void FitTableList()
    {
        if (!TablesList.IsVisible) return;
        var top = TablesList.TranslatePoint(new Point(0, 0), LeftContent);
        if (top is null) return;
        var room = LeftScroll.Viewport.Height - top.Value.Y - TableActions.Bounds.Height - TableActions.Margin.Top;
        var max = Math.Max(160, Math.Floor(room));
        if (double.IsInfinity(TablesList.MaxHeight) || Math.Abs(TablesList.MaxHeight - max) > 0.5) TablesList.MaxHeight = max;
    }

    private void OnRollViewLoaded(object? sender, RoutedEventArgs e)
    {
        _rollView = (RollView)sender!;
        _rollView.PreferredGameplayHeightChanged += OnRecentRollsSpaceChanged;
        FitRecentRolls();
    }

    private void OnRollViewUnloaded(object? sender, RoutedEventArgs e)
    {
        var view = (RollView)sender!;
        view.PreferredGameplayHeightChanged -= OnRecentRollsSpaceChanged;
        if (ReferenceEquals(_rollView, view)) _rollView = null;
        FitRecentRolls();
    }

    private void OnRecentRollsSpaceChanged(object? sender, EventArgs e) => FitRecentRolls();

    /// <summary>
    /// The Recent Rolls list takes at most 240 px and 40% of the main area, and on the Roll screen only what is left after that
    /// screen's preferred height (its pinned controls, the Complete Result header and a few lines of results). It keeps at least
    /// 32 px, so it still scrolls in a small window.
    /// </summary>
    private void FitRecentRolls()
    {
        var height = MainArea.Bounds.Height;
        if (height <= 0) return;
        var cap = Math.Min(240, height * 0.4);
        if (_rollView is { } rollView)
        {
            var chrome = RecentRollsPanel.IsExpanded ? Math.Max(0, RecentRollsPanel.Bounds.Height - RecentRollsScroller.Bounds.Height) : 0;
            cap = Math.Min(cap, height - rollView.PreferredGameplayHeight - chrome);
        }
        var max = Math.Max(32, Math.Floor(cap));
        if (Math.Abs(RecentRollsScroller.MaxHeight - max) > 0.5) RecentRollsScroller.MaxHeight = max;
    }

    /// <summary>Show Dice: brings the dddice dice window back (it may have been closed or hidden behind Gidubba).</summary>
    private void OnShowDice(object? sender, RoutedEventArgs e) => App.DddiceRoller?.Present();

    /// <summary>
    /// After naming a first collection the natural next step is pasting a table. Paste Table only becomes enabled once the commands
    /// are asked again (a moment after the collection exists), and a disabled button cannot take focus, so wait for that.
    /// </summary>
    private void OnCollectionCreated(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() => Dispatcher.UIThread.Post(() => PasteTableButton.Focus(), DispatcherPriority.Background), DispatcherPriority.Background);
}
