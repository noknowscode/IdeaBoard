using IdeaBoard.Application.Commands;
using IdeaBoard.Domain;
using Microsoft.UI.Xaml.Input;

namespace IdeaBoard.App.Presentation;

public sealed record PaletteItem(string Glyph, string Label, string Meta, Func<Task> Execute);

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
    private readonly SessionStateService _session = new();
    private DispatcherTimer? _undoTimer;
    private bool _sessionRestored;
    private string _insightLabel = "";
    private string _insightHeadline = "";
    private string _insightDetail = "";

    public MainPage()
    {
        this.InitializeComponent();
        Loaded += (_, _) => ApplyThemeToTree();
        DataContextChanged += OnDataContextChanged;
        // Modifier-key accelerators do not route reliably on the Skia desktop host;
        // tunnel shortcuts through PreviewKeyDown instead (single deterministic path).
        PreviewKeyDown += OnShellPreviewKeyDown;
    }

    private static bool IsCtrlDown() =>
        Microsoft.UI.Input.InputKeyboardSource
            .GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    private static bool IsShiftDown() =>
        Microsoft.UI.Input.InputKeyboardSource
            .GetKeyStateForCurrentThread(Windows.System.VirtualKey.Shift)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    private void OnShellPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!IsCtrlDown())
        {
            return;
        }
        switch (e.Key)
        {
            case Windows.System.VirtualKey.N:
                e.Handled = true;
                _ = ShowCaptureDialogAsync();
                break;
            case Windows.System.VirtualKey.K:
                e.Handled = true;
                OpenPalette();
                break;
            case Windows.System.VirtualKey.Number1:
                e.Handled = true;
                SwitchView(ViewKind.Board);
                break;
            case Windows.System.VirtualKey.Number2:
                e.Handled = true;
                SwitchView(ViewKind.Map);
                break;
            case Windows.System.VirtualKey.Number3:
                e.Handled = true;
                SwitchView(ViewKind.Timeline);
                break;
            case Windows.System.VirtualKey.B when IsShiftDown():
                if (Model?.FocusedId is { } focusedId && Focus.CurrentTitle is { Length: > 0 } title)
                {
                    e.Handled = true;
                    _ = ShowBranchDialogAsync(focusedId, title);
                }
                break;
            case Windows.System.VirtualKey.Z:
                // While a text control owns focus, native text undo wins (interaction brief §22).
                if (XamlRoot is { } xamlRoot && FocusManager.GetFocusedElement(xamlRoot) is not TextBox)
                {
                    e.Handled = true;
                    _ = UndoTopAsync();
                }
                break;
        }
    }

    internal MainModel? Model => (DataContext as MainViewModel)?.Model;

    private bool _initialized;

    private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
    {
        if (Model is not { } model || _initialized)
        {
            return;
        }
        _initialized = true;
        ChromeDate.Text = DateTimeOffset.Now.ToString("dddd, MMMM d");
        BoardView.Attach(this);
        MapView.Attach(this);
        TimelineViewHost.Attach(this);
        Focus.Attach(this);
        SwitchView(ViewKind.Board);
        foreach (var filter in new[] { FilterActive, FilterPaused, FilterDormant, FilterCompleted })
        {
            SetToggleVisual(filter, true);
        }
        RestoreSession(model);
        RestoreShellFocus();
        _ = LoadProjectsAsync(model);
    }

    private async Task LoadProjectsAsync(MainModel model)
    {
        try
        {
            await foreach (var shell in ListenShell(model))
            {
                _projects = shell.Projects;
                _suppressProjectSelection = true;
                var selected = model.SelectedProjectRootId;
                ProjectPicker.ItemsSource = shell.Projects.Select(p => p.Label).ToList();
                ProjectPicker.SelectedIndex = Math.Max(0,
                    shell.Projects.ToList().FindIndex(p => !p.IsAll && p.RootId == selected));
                _suppressProjectSelection = false;

                _insightLabel = shell.InsightLabel;
                _insightHeadline = shell.Headline;
                _insightDetail = shell.Detail;
                if (_currentView == ViewKind.Board)
                {
                    ApplyHero(ViewKind.Board);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async IAsyncEnumerable<ShellSnapshot> ListenShell(MainModel model)
    {
        await foreach (var _ in model.Refresh.Listen())
        {
            yield return await model.Projections.BuildShellAsync(CancellationToken.None);
        }
    }

    // ----- Session restoration -----

    private void RestoreSession(MainModel model)
    {
        if (_sessionRestored || _session.Load() is not { } state)
        {
            _sessionRestored = true;
            return;
        }
        _sessionRestored = true;

        if (Enum.TryParse<ViewKind>(state.View, out var view))
        {
            SwitchView(view);
        }
        if (state.ProjectRootId is { } root)
        {
            model.SelectProject(root);
        }
        var wanted = state.Filters.Select(f => Enum.TryParse<AttentionState>(f, out var a) ? (AttentionState?)a : null)
            .Where(a => a is not null).Select(a => a!.Value).ToHashSet();
        if (wanted.Count > 0)
        {
            foreach (var attention in Enum.GetValues<AttentionState>())
            {
                if (model.Filters.Contains(attention) != wanted.Contains(attention))
                {
                    model.ToggleFilter(attention);
                }
            }
            SyncFilterVisuals();
        }
    }

    private void SaveSession()
    {
        // Never persist until the previous session has been restored — the startup
        // SwitchView(Board) would otherwise clobber the stored state before it is read.
        if (_sessionRestored && Model is { } model)
        {
            _session.Save(new SessionState(_currentView.ToString(), model.SelectedProjectRootId,
                [.. model.Filters.Select(f => f.ToString())],
                ThemeService.Instance.Current.ToString()));
        }
    }

    // ----- Theme -----

    /// <summary>
    /// Completes the theme applied at startup. App.OnLaunched repaints the token brushes before
    /// the first frame; the stock-control half needs a visual tree, so it lands here. The target
    /// is the XamlRoot content rather than this page, because ContentDialogs are hosted in the
    /// popup root above the page and would otherwise keep the opposite theme.
    /// </summary>
    private void ApplyThemeToTree()
    {
        if (XamlRoot?.Content is FrameworkElement root)
        {
            ThemeService.Instance.Apply(ThemeService.Instance.Current, root);
        }
        SyncThemeToggleVisual();
    }

    private void OnThemeToggleClick(object sender, RoutedEventArgs e)
    {
        var next = ThemeService.Instance.Current == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark;
        ThemeService.Instance.Apply(next, XamlRoot?.Content as FrameworkElement);
        SyncThemeToggleVisual();
        SaveSession();
    }

    /// <summary>The glyph names the theme you would get by pressing it, not the current one.</summary>
    private void SyncThemeToggleVisual()
    {
        var goingDark = ThemeService.Instance.Current == AppTheme.Light;
        ThemeToggle.Content = goingDark ? "☾" : "☀";
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
            ThemeToggle, goingDark ? "Switch to dark theme" : "Switch to light theme");
    }

    // ----- Error and undo surfaces -----

    internal async Task RunGuardedAsync(Func<Task> action, string? context = null)
    {
        var undoBefore = Model?.PeekUndoDescription();
        try
        {
            await action();
            ErrorBar.IsOpen = false;
            var undoAfter = Model?.PeekUndoDescription();
            if (undoAfter is not null && undoAfter != undoBefore)
            {
                ShowUndoToast(undoAfter);
            }
        }
        catch (Exception ex)
        {
            ErrorBar.Message = context is null ? ex.Message : $"{context}: {ex.Message}";
            ErrorBar.IsOpen = true;
        }
    }

    internal void ShowUndoToast(string description)
    {
        UndoBar.Message = description;
        var undoButton = new Button
        {
            Content = "Undo",
            // Built in code, so it misses the token styles the XAML surfaces pick up by key.
            Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["IdeaBoard.OutlineButton"],
        };
        undoButton.Click += (_, _) => _ = UndoTopAsync();
        UndoBar.ActionButton = undoButton;
        UndoBar.IsOpen = true;

        _undoTimer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        _undoTimer.Stop();
        _undoTimer.Tick += UndoTimerTick;
        _undoTimer.Start();

        void UndoTimerTick(object? s, object e)
        {
            _undoTimer!.Tick -= UndoTimerTick;
            _undoTimer.Stop();
            UndoBar.IsOpen = false;
        }
    }

    private async Task UndoTopAsync()
    {
        if (Model is not { } model)
        {
            return;
        }
        UndoBar.IsOpen = false;
        try
        {
            var undone = await model.UndoAsync();
            if (undone is not null)
            {
                UndoBar.Message = $"Undid: {undone}";
                UndoBar.ActionButton = null!;
                UndoBar.IsOpen = true;
            }
        }
        catch (Exception ex)
        {
            ErrorBar.Message = $"Undo failed: {ex.Message}";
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
        RestoreShellFocus();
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

    /// <summary>Re-renders the filter buttons from the model. Any path that changes filters without
    /// going through OnFilterClick (Reset filters, session restore) must call this or the chips go stale.</summary>
    internal void SyncFilterVisuals()
    {
        if (Model is not { } model)
        {
            return;
        }
        SetToggleVisual(FilterActive, model.Filters.Contains(AttentionState.Active));
        SetToggleVisual(FilterPaused, model.Filters.Contains(AttentionState.Paused));
        SetToggleVisual(FilterDormant, model.Filters.Contains(AttentionState.Dormant));
        SetToggleVisual(FilterCompleted, model.Filters.Contains(AttentionState.Completed));
    }

    private static Microsoft.UI.Xaml.Media.Brush Token(string key) =>
        (Microsoft.UI.Xaml.Media.Brush)XamlApplication.Current.Resources[key];

    private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush Clear =
        new(Microsoft.UI.Colors.Transparent);

    /// <summary>Segmented-switcher segment: the active one is a filled ink pill, the rest are plain text.
    /// Painted manually because the stock checked-state template is invisible under this theme mix.</summary>
    private static void SetPillVisual(Button button, bool on)
    {
        button.Background = on ? Token("IdeaBoard.Accent.Ink.Brush") : Clear;
        // Not a literal white: dark inverts the ink pill to a near-white chip, which would
        // leave a white label invisible on it.
        button.Foreground = Token(on ? "IdeaBoard.OnAccentInk.Brush" : "IdeaBoard.InkSecondary.Brush");
        button.BorderThickness = new Thickness(0);
        button.CornerRadius = new CornerRadius(16);
        button.Padding = new Thickness(16, 7, 16, 7);
        button.FontSize = 13;
        button.FontWeight = on ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
    }

    /// <summary>Attention filter chip: quieter than a switcher segment so the two never compete.</summary>
    internal static void SetToggleVisual(Button button, bool on)
    {
        button.Background = on ? Token("IdeaBoard.SurfaceSubtle.Brush") : Clear;
        button.Foreground = Token(on ? "IdeaBoard.Ink.Brush" : "IdeaBoard.InkMuted.Brush");
        button.BorderThickness = new Thickness(0);
        button.CornerRadius = new CornerRadius(15);
        button.Padding = new Thickness(14, 6, 14, 6);
        button.FontSize = 12.5;
        button.FontWeight = on ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal;
    }

    private void SwitchView(ViewKind view)
    {
        _currentView = view;
        SetPillVisual(BoardTab, view == ViewKind.Board);
        SetPillVisual(MapTab, view == ViewKind.Map);
        SetPillVisual(TimelineTab, view == ViewKind.Timeline);

        BoardView.Visibility = view == ViewKind.Board ? Visibility.Visible : Visibility.Collapsed;
        MapView.Visibility = view == ViewKind.Map ? Visibility.Visible : Visibility.Collapsed;
        TimelineViewHost.Visibility = view == ViewKind.Timeline ? Visibility.Visible : Visibility.Collapsed;

        // The project selector applies to Map and Timeline; attention filters and search apply to Board only.
        ProjectPicker.Visibility = view == ViewKind.Board ? Visibility.Collapsed : Visibility.Visible;
        FilterBar.Visibility = view == ViewKind.Board ? Visibility.Visible : Visibility.Collapsed;
        SearchBox.Visibility = view == ViewKind.Board ? Visibility.Visible : Visibility.Collapsed;

        ApplyHero(view);
        SaveSession();
    }

    /// <summary>Each view states its own thesis in the hero; the dek explains what the surface is for.</summary>
    private void ApplyHero(ViewKind view)
    {
        var (eyebrow, headline, dek) = view switch
        {
            ViewKind.Map => (
                "ORIGINS AND DIRECTIONS",
                "Idea map",
                "Active paths are solid. Paused and rejected directions stay visible so nothing is quietly lost."),
            ViewKind.Timeline => (
                "CONTINUITY OVER ACTIVITY",
                "How the ideas evolved",
                "Only meaningful changes appear here. Typing and autosaving never create history."),
            // The board band is an observation about current state; the date lives in the chrome.
            _ => (_insightLabel, _insightHeadline, _insightDetail),
        };
        HeroEyebrow.Text = eyebrow;
        HeroHeadline.Text = headline;
        HeroDek.Text = dek;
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
        SaveSession();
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
        SaveSession();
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
            if (model.PeekUndoDescription() is { } undoDescription)
            {
                ShowUndoToast(undoDescription);
            }
        }
    }

    internal async Task ShowCombineDialogAsync(Guid sourceId, string sourceTitle)
    {
        if (Model is not { } model)
        {
            return;
        }
        var undoBefore = model.PeekUndoDescription();
        var dialog = new CombineDialog(model, sourceId, sourceTitle) { XamlRoot = XamlRoot };
        await dialog.ShowCombineAsync();
        if (model.PeekUndoDescription() is { } undoAfter && undoAfter != undoBefore)
        {
            ShowUndoToast(undoAfter);
        }
    }

    // ----- Command palette -----

    internal void OpenPalette()
    {
        PaletteOverlay.Visibility = Visibility.Visible;
        PaletteBox.Text = "";
        _ = RefreshPaletteAsync("");
        PaletteBox.Focus(FocusState.Keyboard);
    }

    private void ClosePalette()
    {
        PaletteOverlay.Visibility = Visibility.Collapsed;
        RestoreShellFocus();
    }

    /// <summary>Closing a transient surface must land focus back in the shell, or keyboard routing dies (interaction brief §4).</summary>
    private void RestoreShellFocus()
    {
        var tab = _currentView switch
        {
            ViewKind.Map => MapTab,
            ViewKind.Timeline => TimelineTab,
            _ => BoardTab,
        };
        tab.Focus(FocusState.Programmatic);
    }

    private void OnPaletteScrimTapped(object sender, TappedRoutedEventArgs e) => ClosePalette();

    private void OnPaletteTextChanged(object sender, TextChangedEventArgs e) =>
        _ = RefreshPaletteAsync(PaletteBox.Text);

    private async Task RefreshPaletteAsync(string query)
    {
        if (Model is not { } model)
        {
            return;
        }
        var items = new List<PaletteItem>();
        var q = query.Trim();

        var commands = new List<PaletteItem>
        {
            new("＋", "New idea", "Ctrl+N", () => ShowCaptureDialogAsync()),
            new("▦", "Open Board", "Ctrl+1", () => { SwitchView(ViewKind.Board); return Task.CompletedTask; }),
            new("⑂", "Open Map", "Ctrl+2", () => { SwitchView(ViewKind.Map); return Task.CompletedTask; }),
            new("≡", "Open Timeline", "Ctrl+3", () => { SwitchView(ViewKind.Timeline); return Task.CompletedTask; }),
            new("▤", "Back up now", "copies the database", () =>
            {
                var path = model.BackupNow();
                UndoBar.Message = $"Backup written to {path}";
                UndoBar.ActionButton = null!;
                UndoBar.IsOpen = true;
                return Task.CompletedTask;
            }),
        };
        if (model.FocusedId is { } focusedId && Focus.CurrentTitle is { Length: > 0 } focusedTitle)
        {
            commands.Insert(1, new("⑂", $"Branch “{focusedTitle}”", "Ctrl+Shift+B", () => ShowBranchDialogAsync(focusedId, focusedTitle)));
        }
        items.AddRange(q.Length == 0
            ? commands
            : commands.Where(c => c.Label.Contains(q, StringComparison.OrdinalIgnoreCase)));

        if (q.Length > 0)
        {
            var ideas = await model.Projections.SearchAsync(q, 12, CancellationToken.None);
            items.AddRange(ideas.Select(i => new PaletteItem("•", i.Title, i.Meta, () =>
            {
                OpenIdea(i.Id);
                return Task.CompletedTask;
            })));
        }

        PaletteList.ItemsSource = items;
        if (items.Count > 0)
        {
            PaletteList.SelectedIndex = 0;
        }
    }

    private async void OnPaletteItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is PaletteItem item)
        {
            ClosePalette();
            await item.Execute();
        }
    }

    private async void OnPaletteKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var items = PaletteList.ItemsSource as IReadOnlyList<PaletteItem> ?? [];
        switch (e.Key)
        {
            case Windows.System.VirtualKey.Down:
                PaletteList.SelectedIndex = Math.Min(PaletteList.SelectedIndex + 1, items.Count - 1);
                e.Handled = true;
                break;
            case Windows.System.VirtualKey.Up:
                PaletteList.SelectedIndex = Math.Max(PaletteList.SelectedIndex - 1, 0);
                e.Handled = true;
                break;
            case Windows.System.VirtualKey.Enter when PaletteList.SelectedIndex >= 0 && PaletteList.SelectedIndex < items.Count:
                var item = items[PaletteList.SelectedIndex];
                ClosePalette();
                e.Handled = true;
                await item.Execute();
                break;
            case Windows.System.VirtualKey.Escape:
                ClosePalette();
                e.Handled = true;
                break;
        }
    }

    private void OnEscapeAccelerator(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        // Escape closes the highest transient surface only (matrix §14 priority order).
        if (PaletteOverlay.Visibility == Visibility.Visible)
        {
            args.Handled = true;
            ClosePalette();
        }
        else if (FocusOverlay.Visibility == Visibility.Visible)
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
