using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TableForge.ViewModels;

namespace TableForge.Views;

public partial class RollView : UserControl
{
    public RollView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;

        // Modifier box: arriving at it selects its whole value, so typing replaces the "0" instead of joining it ("+20").
        ModifierBox.GotFocus += OnModifierGotFocus;
        ModifierBox.AddHandler(PointerPressedEvent, OnModifierPointerPressed, RoutingStrategies.Tunnel);

        // Gidubba 1.7: keyboard scrolling from the pinned Complete Result header, and the room the results would like.
        CompleteResultPanel.AddHandler(KeyDownEvent, OnCompleteResultKeyDown, RoutingStrategies.Bubble);
        RollControls.SizeChanged += (_, _) => UpdatePreferredGameplayHeight();
        CompleteResultPanel.SizeChanged += (_, _) => UpdatePreferredGameplayHeight();
    }

    // ---- Keyboard scrolling from the pinned Complete Result header ------------------------------------------------------

    /// <summary>
    /// With the header's toggle or Copy Complete Result focused, Page Up, Page Down, Home and End scroll the one scrolling area
    /// below (the results, then the entries), as they would if it had the focus. Other keys keep their usual meaning.
    /// </summary>
    private void OnCompleteResultKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.KeyModifiers != KeyModifiers.None) return;
        switch (e.Key)
        {
            case Key.PageDown: TrailScroller.PageDown(); break;
            case Key.PageUp: TrailScroller.PageUp(); break;
            case Key.Home: TrailScroller.ScrollToHome(); break;
            case Key.End: TrailScroller.ScrollToEnd(); break;
            default: return;
        }
        e.Handled = true;
    }

    // ---- Room for the results: what Recent Rolls leaves to the Roll screen (see MainWindow.FitRecentRolls) ----------------

    /// <summary>Room the results keep below the pinned controls and the Complete Result header before Recent Rolls may take more:
    /// a step heading and a few lines of its outcome.</summary>
    private const double PreferredResultsHeight = 144;

    internal double PreferredGameplayHeight { get; private set; }
    internal event EventHandler? PreferredGameplayHeightChanged;

    /// <summary>The height this screen would like before Recent Rolls is given more: the pinned controls, the Complete Result
    /// header and <see cref="PreferredResultsHeight"/>. It depends only on the pinned parts, never on the space available.</summary>
    private void UpdatePreferredGameplayHeight()
    {
        var preferred = RollControls.Bounds.Height + RollControls.Margin.Top + RollControls.Margin.Bottom
            + CompleteResultPanel.Bounds.Height + PreferredResultsHeight;
        if (Math.Abs(PreferredGameplayHeight - preferred) < 0.5) return;
        PreferredGameplayHeight = preferred;
        PreferredGameplayHeightChanged?.Invoke(this, EventArgs.Empty);
    }

    private RollStepViewModel? _focusedStep;
    private RollViewModel? _subscribed;

    // ---- Modifier box ------------------------------------------------------------------------------------------------

    /// <summary>Tab, Shift+Tab or any other way in selects the whole value.</summary>
    private void OnModifierGotFocus(object? sender, GotFocusEventArgs e) => SelectModifierSoon();

    /// <summary>
    /// The first click into the box only focuses it (selecting the whole value), instead of also placing the caret beside the
    /// "0". Once it has focus, clicks place the caret as usual so the value can be edited.
    /// </summary>
    private void OnModifierPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ModifierBox.IsFocused) return;
        ModifierBox.Focus();
        e.Handled = true;
    }

    /// <summary>After the focus change has settled, so the click that gave focus cannot move the caret over the selection.</summary>
    private void SelectModifierSoon() =>
        Dispatcher.UIThread.Post(() => { if (ModifierBox.IsFocused) ModifierBox.SelectAll(); }, DispatcherPriority.Input);

    /// <summary>Export… opens its menu under the button, by mouse or keyboard alike.</summary>
    private void OnExportClick(object? sender, RoutedEventArgs e) => ExportMenu.Open(ExportButton);

    // ---- view model --------------------------------------------------------------------------------------------------

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_subscribed is not null) _subscribed.PropertyChanged -= OnViewModelChanged;
        _subscribed = DataContext as RollViewModel;
        if (_subscribed is not null) _subscribed.PropertyChanged += OnViewModelChanged;

        // This view is reused when another table is opened, so start that table at its top, ready to roll.
        TrailScroller.Offset = default;
        _focusedStep = _subscribed?.Current;
        Dispatcher.UIThread.Post(() => RollButton.Focus(), DispatcherPriority.Background);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        // A new roll or a followed link changes Results; bring the new outcome into view once it has been laid out.
        if (e.PropertyName == nameof(RollViewModel.Results))
            Dispatcher.UIThread.Post(ScrollToLatest, DispatcherPriority.Background);

        // A roll used the modifier up while its box still has focus: select the reset value, ready to be typed over.
        if (e.PropertyName == nameof(RollViewModel.ModifierText) && ModifierBox.IsFocused)
            SelectModifierSoon();
    }

    /// <summary>
    /// Brings the current outcome into view, scrolling only as much as it takes: the whole sequence when it fits, otherwise the
    /// current step (its heading and its latest action). Nothing moves when it is already in view, so a person reading or
    /// scrolling the entries is not pulled about; a step taller than the view shows from its start, heading first.
    /// </summary>
    private void ScrollToLatest()
    {
        if (DataContext is not RollViewModel vm || vm.Steps.Count == 0) return;
        UpdateLayout();

        // After following a link, focus goes to Roll for the new table. After an ordinary roll it stays where it was,
        // so someone typing several manual rolls in a row keeps their cursor in the box.
        var step = vm.Current;
        if (!ReferenceEquals(step, _focusedStep))
        {
            _focusedStep = step;
            RollButton.Focus();
        }

        if (!StepsList.IsVisible || FindContainer(StepsList, step) is not { } current) return;

        var height = TrailScroller.Viewport.Height;
        var inset = TrailContent.Margin.Top;
        Control target = StepsList.Bounds.Height + inset <= height ? StepsList : current;
        if (target.TranslatePoint(new Point(0, 0), TrailScroller) is not { } origin) return;
        var top = origin.Y;
        var bottom = top + target.Bounds.Height;
        if (top >= 0 && bottom <= height) return;

        // Above the view, or too tall for it: show its start. Below: just enough to show its end, never past its start.
        var delta = top < 0 || bottom - top + inset > height ? top - inset : bottom - height;
        TrailScroller.Offset = new Vector(TrailScroller.Offset.X, Math.Max(0, Math.Ceiling(TrailScroller.Offset.Y + delta)));
    }

    /// <summary>Finds the generated container (the element wrapping one item) below <paramref name="root"/>.</summary>
    private static Control? FindContainer(Visual root, object item)
    {
        foreach (var child in root.GetVisualChildren())
        {
            if (child is ContentPresenter presenter && ReferenceEquals(presenter.Content, item)) return presenter;
            if (FindContainer(child, item) is { } found) return found;
        }
        return null;
    }
}
