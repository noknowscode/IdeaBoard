using IdeaBoard.Application.Commands;
using IdeaBoard.Domain;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace IdeaBoard.App.Presentation;

/// <summary>
/// Focus workspace. Read surfaces bind to the FocusDetail projection; editable fields are populated
/// imperatively and guarded by a dirty flag so refreshes never clobber an in-progress draft
/// (arch brief §10: the focus editor may hold a local draft that debounces into a save command).
/// </summary>
public sealed partial class FocusPanel : UserControl
{
    private MainPage? _shell;
    private FocusDetail? _current;
    private Guid _populatedId;
    private bool _dirty;
    private bool _populating;
    private DispatcherTimer? _debounce;
    private bool _listening;

    public FocusPanel()
    {
        this.InitializeComponent();
    }

    public string? CurrentTitle => _current?.Title;

    public void Attach(MainPage shell)
    {
        _shell = shell;
        if (!_listening)
        {
            _listening = true;
            _ = ListenAsync();
        }
    }

    public void OnOpened() => TitleBox.Focus(FocusState.Programmatic);

    private async Task ListenAsync()
    {
        if (_shell?.Model is not { } model)
        {
            return;
        }
        try
        {
            await foreach (var _ in model.Refresh.Listen())
            {
                if (model.FocusedId is not { } id)
                {
                    _current = null;
                    continue;
                }
                var detail = await model.Projections.BuildFocusAsync(id, CancellationToken.None);
                if (detail is null)
                {
                    SetStatus("This idea is no longer available.");
                    continue;
                }
                Populate(detail);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void Populate(FocusDetail detail)
    {
        _current = detail;
        Root.DataContext = detail;
        StageButton.Content = $"Stage: {detail.StageLabel}";
        StageButton.Flyout = BuildStageFlyout(detail);
        DirectionButton.Content = $"Direction: {detail.DirectionLabel}";
        DirectionButton.Flyout = BuildDirectionFlyout(detail);

        var isNewIdea = detail.Id != _populatedId;
        if (isNewIdea || !_dirty)
        {
            _populating = true;
            TitleBox.Text = detail.Title;
            WorkedBox.Text = detail.LastWorkedOn;
            DecisionBox.Text = detail.LastDecision;
            NextBox.Text = detail.NextStep;
            SummaryBox.Text = detail.Summary;
            OutcomeBox.Text = detail.IntendedOutcome;
            _populating = false;
            _dirty = false;
            if (isNewIdea)
            {
                SetStatus("");
            }
        }
        _populatedId = detail.Id;
    }

    private void SetStatus(string text) => StatusText.Text = text;

    // ----- Autosave: debounce + blur + explicit flush; no history events (matrix §10) -----

    private void OnFieldChanged(object sender, TextChangedEventArgs e)
    {
        if (_populating)
        {
            return;
        }
        _dirty = true;
        SetStatus("Editing…");
        _debounce ??= CreateDebounce();
        _debounce.Stop();
        _debounce.Start();
    }

    private DispatcherTimer CreateDebounce()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _ = SaveAsync();
        };
        return timer;
    }

    private void OnFieldBlur(object sender, RoutedEventArgs e) => _ = SaveAsync();

    public void FlushPendingEdits() => _ = SaveAsync();

    private async Task SaveAsync()
    {
        if (!_dirty || _current is not { } detail || _shell?.Model is not { } model)
        {
            return;
        }
        _dirty = false;
        _debounce?.Stop();
        SetStatus("Saving…");
        try
        {
            await model.SaveContinuityAsync(detail.Id, detail.Revision, new ContinuityEdit(
                Title: TitleBox.Text,
                Summary: SummaryBox.Text,
                IntendedOutcome: OutcomeBox.Text,
                LastWorkedOn: WorkedBox.Text,
                LastDecision: DecisionBox.Text,
                NextStep: NextBox.Text));
            SetStatus("Saved");
        }
        catch (IdeaBoard.Application.Ports.RevisionConflictException)
        {
            SetStatus("Changed elsewhere — reloaded latest.");
        }
        catch (Exception ex)
        {
            _dirty = true; // keep the draft; stay retryable
            SetStatus($"Save failed — {ex.Message}");
        }
    }

    // ----- Stage and direction (same commands as every other entry point) -----

    private MenuFlyout BuildStageFlyout(FocusDetail detail)
    {
        var flyout = new MenuFlyout();
        foreach (var stage in Enum.GetValues<IdeaStage>())
        {
            if (stage == detail.Stage)
            {
                continue;
            }
            var item = new MenuFlyoutItem { Text = stage.ToString() };
            var target = stage;
            item.Click += (_, _) => _ = GuardedAsync(async m => await m.MoveStageAsync(detail.Id, target));
            flyout.Items.Add(item);
        }
        return flyout;
    }

    private MenuFlyout BuildDirectionFlyout(FocusDetail detail)
    {
        var flyout = new MenuFlyout();
        foreach (var (label, state) in new[]
        {
            ("Make active", DirectionState.Active),
            ("Return to candidate", DirectionState.Candidate),
            ("Set aside as rejected", DirectionState.Rejected),
        })
        {
            if (string.Equals(detail.DirectionLabel, state.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            var item = new MenuFlyoutItem { Text = label };
            var target = state;
            item.Click += (_, _) => _ = GuardedAsync(async m => await m.ChangeDirectionAsync(detail.Id, target));
            flyout.Items.Add(item);
        }
        return flyout;
    }

    private async Task GuardedAsync(Func<MainModel, ValueTask> action)
    {
        if (_shell is { Model: { } model })
        {
            await _shell.RunGuardedAsync(async () => await action(model));
        }
    }

    // ----- Composers -----

    private async void OnRecordProgressClick(object sender, RoutedEventArgs e)
    {
        if (_current is not { } detail || _shell?.Model is not { } model)
        {
            return;
        }
        var what = new TextBox { PlaceholderText = "What changed? (required)", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        var learned = new TextBox { PlaceholderText = "What did you learn? (optional)", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        var next = new TextBox { PlaceholderText = "New next step (optional)" };
        var result = await ShowComposerAsync("Record progress", "Record", what, learned, next);
        if (result && what.Text.Trim().Length > 0)
        {
            await GuardedAsync(async m => await m.RecordProgressAsync(detail.Id, what.Text,
                learned.Text.Trim().Length > 0 ? learned.Text : null,
                next.Text.Trim().Length > 0 ? next.Text : null));
        }
    }

    private async void OnRecordDecisionClick(object sender, RoutedEventArgs e)
    {
        if (_current is not { } detail || _shell?.Model is not { } model)
        {
            return;
        }
        var decision = new TextBox { PlaceholderText = "The decision (required)", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        var rationale = new TextBox { PlaceholderText = "Why? (encouraged)", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        var outcome = new TextBox { PlaceholderText = "Updated intended outcome (optional)" };
        var result = await ShowComposerAsync("Record decision", "Record", decision, rationale, outcome);
        if (result && decision.Text.Trim().Length > 0)
        {
            await GuardedAsync(async m => await m.RecordDecisionAsync(detail.Id, decision.Text,
                rationale.Text.Trim().Length > 0 ? rationale.Text : null,
                outcome.Text.Trim().Length > 0 ? outcome.Text : null));
        }
    }

    private async Task<bool> ShowComposerAsync(string title, string action, params TextBox[] fields)
    {
        var panel = new StackPanel { Spacing = 10, MinWidth = 360 };
        foreach (var field in fields)
        {
            panel.Children.Add(field);
        }
        var dialog = new ContentDialog
        {
            Title = title,
            Content = panel,
            PrimaryButtonText = action,
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    // ----- Branch / combine / lineage / references -----

    private void OnBranchClick(object sender, RoutedEventArgs e)
    {
        if (_current is { } detail)
        {
            FlushPendingEdits();
            _ = _shell?.ShowBranchDialogAsync(detail.Id, detail.Title);
        }
    }

    private void OnCombineClick(object sender, RoutedEventArgs e)
    {
        if (_current is { } detail)
        {
            FlushPendingEdits();
            _ = _shell?.ShowCombineDialogAsync(detail.Id, detail.Title);
        }
    }

    private void OnParentClick(object sender, RoutedEventArgs e)
    {
        if (_current is { HasParent: true } detail)
        {
            _shell?.OpenIdea(detail.ParentId);
        }
    }

    private void OnLineageLinkClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is LineageLink link)
        {
            _shell?.OpenIdea(link.Id);
        }
    }

    private async void OnOpenReferenceClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ReferenceItem { IsUrl: true, Url.Length: > 0 } reference)
        {
            await Windows.System.Launcher.LaunchUriAsync(new Uri(reference.Url));
        }
    }

    private async void OnRemoveReferenceClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ReferenceItem reference && _current is { } detail)
        {
            await GuardedAsync(async m => await m.RemoveReferenceAsync(detail.Id, reference.Id, reference.DisplayName));
        }
    }

    private async void OnAddReferenceClick(object sender, RoutedEventArgs e)
    {
        if (_current is { } detail && NewUrlBox.Text.Trim().Length > 0)
        {
            var url = NewUrlBox.Text;
            await GuardedAsync(async m => await m.AddUrlReferenceAsync(detail.Id, url, null));
            NewUrlBox.Text = "";
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => _shell?.CloseFocus();
}
