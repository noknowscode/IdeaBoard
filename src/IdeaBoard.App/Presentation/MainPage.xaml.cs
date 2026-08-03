using IdeaBoard.Application.Commands;
using IdeaBoard.Domain;
using Microsoft.UI.Xaml.Input;

namespace IdeaBoard.App.Presentation;

/// <summary>
/// Shell view. Owns transient view-mode state (which primary view is visible, overlay visibility)
/// and routes every user intent to <see cref="MainModel"/> — it holds no domain logic itself.
/// </summary>
public sealed partial class MainPage : Page
{
    private enum ViewKind { Board, Map, Timeline }

    private ViewKind _currentView = ViewKind.Board;
    private bool _suppressProjectSelection;
    private IReadOnlyList<ProjectChoice> _projects = [];

    public MainPage()
    {
        this.InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    internal MainModel? Model => (DataContext as MainViewModel)?.Model;

    private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (Model is not { } model)
        {
            return;
        }
        BoardView.Attach(this);
        MapView.Attach(this);
        TimelineViewHost.Attach(this);
        Focus.Attach(this);
        SwitchView(ViewKind.Board);
        foreach (var filter in new[] { FilterActive, FilterPaused, FilterDormant, FilterCompleted })
        {
            SetToggleVisual(filter, true);
        }
        _ = LoadProjectsAsync(model);
    }

    private async Task LoadProjectsAsync(MainModel model)
    {
        try
        {
            await foreach (var projects in ListenProjects(model))
            {
                _projects = projects;
                _suppressProjectSelection = true;
                var selected = model.SelectedProjectRootId;
                ProjectPicker.ItemsSource = projects.Select(p => p.Label).ToList();
                ProjectPicker.SelectedIndex = Math.Max(0,
                    projects.ToList().FindIndex(p => !p.IsAll && p.RootId == selected));
                _suppressProjectSelection = false;
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async IAsyncEnumerable<IReadOnlyList<ProjectChoice>> ListenProjects(MainModel model)
    {
        await foreach (var _ in model.Refresh.Listen())
        {
            yield return await model.Projections.BuildProjectsAsync(CancellationToken.None);
        }
    }

    // ----- Error surface -----

    internal async Task RunGuardedAsync(Func<Task> action, string? context = null)
    {
        try
        {
            await action();
            ErrorBar.IsOpen = false;
        }
        catch (Exception ex)
        {
            ErrorBar.Message = context is null ? ex.Message : $"{context}: {ex.Message}";
            ErrorBar.IsOpen = true;
        }
    }

    // ----- Focus workspace -----

    internal void OpenIdea(Guid id)
    {
        Model?.OpenIdea(id);
        FocusOverlay.Visibility = Visibility.Visible;
        Focus.OnOpened();
    }

    internal void CloseFocus()
    {
        Focus.FlushPendingEdits();
        Model?.CloseFocus();
        FocusOverlay.Visibility = Visibility.Collapsed;
    }

    private void OnScrimTapped(object sender, TappedRoutedEventArgs e) => CloseFocus();

    // ----- View switching -----

    private void OnViewTabClick(object sender, RoutedEventArgs e)
    {
        var view = sender == MapTab ? ViewKind.Map
            : sender == TimelineTab ? ViewKind.Timeline
            : ViewKind.Board;
        SwitchView(view);
    }

    /// <summary>Selected/on state rendered manually with token brushes (default ToggleButton template renders its checked state invisibly under this theme mix).</summary>
    internal static void SetToggleVisual(Button button, bool on)
    {
        var resources = XamlApplication.Current.Resources;
        button.Background = on
            ? (Microsoft.UI.Xaml.Media.Brush)resources["IdeaBoard.SurfaceSubtle.Brush"]
            : new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.BorderBrush = on
            ? (Microsoft.UI.Xaml.Media.Brush)resources["IdeaBoard.BorderStrong.Brush"]
            : new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        button.BorderThickness = new Thickness(1);
        button.Foreground = (Microsoft.UI.Xaml.Media.Brush)resources[on ? "IdeaBoard.Ink.Brush" : "IdeaBoard.InkSecondary.Brush"];
    }

    private void SwitchView(ViewKind view)
    {
        _currentView = view;
        SetToggleVisual(BoardTab, view == ViewKind.Board);
        SetToggleVisual(MapTab, view == ViewKind.Map);
        SetToggleVisual(TimelineTab, view == ViewKind.Timeline);

        BoardView.Visibility = view == ViewKind.Board ? Visibility.Visible : Visibility.Collapsed;
        MapView.Visibility = view == ViewKind.Map ? Visibility.Visible : Visibility.Collapsed;
        TimelineViewHost.Visibility = view == ViewKind.Timeline ? Visibility.Visible : Visibility.Collapsed;

        // The project selector applies to Map and Timeline; attention filters and search apply to Board only.
        ProjectPicker.Visibility = view == ViewKind.Board ? Visibility.Collapsed : Visibility.Visible;
        FilterBar.Visibility = view == ViewKind.Board ? Visibility.Visible : Visibility.Collapsed;
        SearchBox.Visibility = view == ViewKind.Board ? Visibility.Visible : Visibility.Collapsed;
    }

    // ----- Top bar inputs -----

    private void OnProjectSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressProjectSelection || Model is not { } model || ProjectPicker.SelectedIndex < 0 || ProjectPicker.SelectedIndex >= _projects.Count)
        {
            return;
        }
        var choice = _projects[ProjectPicker.SelectedIndex];
        model.SelectProject(choice.IsAll ? null : choice.RootId);
    }

    private void OnFilterClick(object sender, RoutedEventArgs e)
    {
        if (Model is not { } model)
        {
            return;
        }
        var (toggle, state) = sender switch
        {
            _ when sender == FilterPaused => (FilterPaused, AttentionState.Paused),
            _ when sender == FilterDormant => (FilterDormant, AttentionState.Dormant),
            _ when sender == FilterCompleted => (FilterCompleted, AttentionState.Completed),
            _ => (FilterActive, AttentionState.Active),
        };
        SetToggleVisual(toggle, model.ToggleFilter(state));
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) =>
        Model?.SetSearch(SearchBox.Text);

    private void OnNewIdeaClick(object sender, RoutedEventArgs e) => _ = ShowCaptureDialogAsync();

    internal async Task ShowCaptureDialogAsync()
    {
        if (Model is not { } model)
        {
            return;
        }
        var dialog = new QuickCaptureDialog(model) { XamlRoot = XamlRoot };
        var captured = await dialog.ShowCapturedAsync();
        if (captured is { } id)
        {
            OpenIdea(id);
        }
    }

    internal async Task ShowBranchDialogAsync(Guid sourceId, string sourceTitle)
    {
        if (Model is not { } model)
        {
            return;
        }
        var dialog = new BranchDialog(model, sourceId, sourceTitle) { XamlRoot = XamlRoot };
        var branched = await dialog.ShowBranchedAsync();
        if (branched is { } id)
        {
            OpenIdea(id);
        }
    }

    internal async Task ShowCombineDialogAsync(Guid sourceId, string sourceTitle)
    {
        if (Model is not { } model)
        {
            return;
        }
        var dialog = new CombineDialog(model, sourceId, sourceTitle) { XamlRoot = XamlRoot };
        await dialog.ShowCombineAsync();
    }

    // ----- Keyboard accelerators (interaction brief §3) -----

    private void OnCaptureAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        _ = ShowCaptureDialogAsync();
    }

    private void OnSearchAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (_currentView != ViewKind.Board)
        {
            SwitchView(ViewKind.Board);
        }
        SearchBox.Focus(FocusState.Keyboard);
    }

    private void OnBoardAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        SwitchView(ViewKind.Board);
    }

    private void OnMapAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        SwitchView(ViewKind.Map);
    }

    private void OnTimelineAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        SwitchView(ViewKind.Timeline);
    }

    private void OnBranchAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (Model?.FocusedId is { } id && Focus.CurrentTitle is { Length: > 0 } title)
        {
            _ = ShowBranchDialogAsync(id, title);
        }
    }

    private void OnEscapeAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (FocusOverlay.Visibility == Visibility.Visible)
        {
            args.Handled = true;
            CloseFocus();
        }
    }

    // ----- Shared card/node context menu (context menus follow the stable order in interaction brief §21) -----

    internal MenuFlyout BuildIdeaMenu(Guid id, string title, IdeaStage currentStage, string directionLabel, bool isRoot)
    {
        var menu = new MenuFlyout();

        var open = new MenuFlyoutItem { Text = "Open" };
        open.Click += (_, _) => OpenIdea(id);
        menu.Items.Add(open);

        var move = new MenuFlyoutSubItem { Text = "Change stage" };
        foreach (var stage in Enum.GetValues<IdeaStage>())
        {
            if (stage == currentStage)
            {
                continue;
            }
            var item = new MenuFlyoutItem { Text = stage.ToString() };
            var target = stage;
            item.Click += (_, _) => _ = RunGuardedAsync(async () =>
                await (Model?.MoveStageAsync(id, target).AsTask() ?? Task.CompletedTask), "Stage change failed");
            move.Items.Add(item);
        }
        menu.Items.Add(move);

        var branch = new MenuFlyoutItem { Text = "Branch…" };
        branch.Click += (_, _) => _ = ShowBranchDialogAsync(id, title);
        menu.Items.Add(branch);

        var combine = new MenuFlyoutItem { Text = "Combine into…" };
        combine.Click += (_, _) => _ = ShowCombineDialogAsync(id, title);
        menu.Items.Add(combine);

        if (!isRoot)
        {
            var direction = new MenuFlyoutSubItem { Text = "Direction" };
            foreach (var (label, state) in new[]
            {
                ("Make active", DirectionState.Active),
                ("Return to candidate", DirectionState.Candidate),
                ("Set aside as rejected", DirectionState.Rejected),
            })
            {
                if (string.Equals(directionLabel, state.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                var item = new MenuFlyoutItem { Text = label };
                var target = state;
                item.Click += (_, _) => _ = RunGuardedAsync(async () =>
                    await (Model?.ChangeDirectionAsync(id, target).AsTask() ?? Task.CompletedTask), "Direction change failed");
                direction.Items.Add(item);
            }
            menu.Items.Add(direction);
        }

        return menu;
    }
}
