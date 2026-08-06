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
        // Escape while editing restores the field's last committed value (interaction brief §10.2).
        foreach (var box in EditorBoxes)
        {
            box.KeyDown += OnEditorKeyDown;
        }
    }

    private TextBox[] EditorBoxes => [TitleBox, WorkedBox, DecisionBox, NextBox, SummaryBox, OutcomeBox];

    private void OnEditorKeyDown(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Escape || _current is not { } detail || sender is not TextBox box)
        {
            return;
        }
        box.Text = box == TitleBox ? detail.Title
            : box == WorkedBox ? detail.LastWorkedOn
            : box == DecisionBox ? detail.LastDecision
            : box == NextBox ? detail.NextStep
            : box == SummaryBox ? detail.Summary
            : detail.IntendedOutcome;
        e.Handled = true;
        RecomputeDirty(detail);
    }

    private void RecomputeDirty(FocusDetail detail)
    {
        _dirty = TitleBox.Text != detail.Title
            || WorkedBox.Text != detail.LastWorkedOn
            || DecisionBox.Text != detail.LastDecision
            || NextBox.Text != detail.NextStep
            || SummaryBox.Text != detail.Summary
            || OutcomeBox.Text != detail.IntendedOutcome;
        if (!_dirty)
        {
            SetStatus("");
        }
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

        if (isNewIdea)
        {
            OfferRecoveryDraft(detail);
        }
    }

    /// <summary>Drafts are offered, never applied silently over committed data (interaction brief §5).</summary>
    private void OfferRecoveryDraft(FocusDetail detail)
    {
        DraftBar.IsOpen = false;
        if (_shell?.Model?.RecoveryDrafts.TryLoad(detail.Id) is not { } saved)
        {
            return;
        }
        var restore = new Button { Content = "Restore draft" };
        restore.Click += (_, _) =>
        {
            var draft = saved.Draft;
            _populating = true;
            TitleBox.Text = draft.Title ?? TitleBox.Text;
            SummaryBox.Text = draft.Summary ?? SummaryBox.Text;
            OutcomeBox.Text = draft.IntendedOutcome ?? OutcomeBox.Text;
            WorkedBox.Text = draft.LastWorkedOn ?? WorkedBox.Text;
            DecisionBox.Text = draft.LastDecision ?? DecisionBox.Text;
            NextBox.Text = draft.NextStep ?? NextBox.Text;
            _populating = false;
            _dirty = true;
            SetStatus("Draft restored — not yet saved");
            DraftBar.IsOpen = false;
        };
        DraftBar.ActionButton = restore;
        DraftBar.CloseButtonClick += (_, _) => _shell?.Model?.RecoveryDrafts.Delete(detail.Id);
        DraftBar.IsOpen = true;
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
        var edit = new ContinuityEdit(
            Title: TitleBox.Text,
            Summary: SummaryBox.Text,
            IntendedOutcome: OutcomeBox.Text,
            LastWorkedOn: WorkedBox.Text,
            LastDecision: DecisionBox.Text,
            NextStep: NextBox.Text);
        try
        {
            await model.SaveContinuityAsync(detail.Id, detail.Revision, edit);
            SetStatus("Saved");
            model.RecoveryDrafts.Delete(detail.Id);
        }
        catch (IdeaBoard.Application.Ports.RevisionConflictException)
        {
            await HandleConflictAsync(model, detail, edit);
        }
        catch (Exception ex)
        {
            _dirty = true; // keep the draft; stay retryable
            model.RecoveryDrafts.Save(detail.Id, edit, detail.Revision);
            SetStatus($"Save failed — draft kept. {ex.Message}");
        }
    }

    /// <summary>Conflict never overwrites silently: the user chooses Reload or Keep (interaction brief §10.4).</summary>
    private async Task HandleConflictAsync(MainModel model, FocusDetail detail, ContinuityEdit edit)
    {
        model.RecoveryDrafts.Save(detail.Id, edit, detail.Revision);
        var dialog = new ContentDialog
        {
            Title = "This idea changed elsewhere",
            Content = "Your draft and the stored idea no longer match. Keep your draft as the newest revision, or reload the stored version? Your draft is also kept in Recovery either way.",
            PrimaryButtonText = "Keep my draft",
            CloseButtonText = "Reload latest",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        }.Styled();
        var choice = await dialog.ShowAsync();
        if (choice == ContentDialogResult.Primary)
        {
            var fresh = await model.Projections.BuildFocusAsync(detail.Id, CancellationToken.None);
            if (fresh is not null)
            {
                await model.SaveContinuityAsync(detail.Id, fresh.Revision, edit);
                SetStatus("Saved your draft as the newest revision");
                model.RecoveryDrafts.Delete(detail.Id);
                return;
            }
        }
        _dirty = false;
        SetStatus("Reloaded the stored version — your draft is in Recovery");
        model.Refresh.Bump();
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
        }.Styled();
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

    /// <summary>
    /// FileOpenPicker must run on the UI thread; MVUX commands may not be on it, so the picker is
    /// marshalled through the DispatcherQueue and bridged back with a TaskCompletionSource.
    /// </summary>
    private async void OnAddImageClick(object sender, RoutedEventArgs e)
    {
        if (_current is not { } detail)
        {
            return;
        }

        var picked = new TaskCompletionSource<string?>();
        var queued = DispatcherQueue.TryEnqueue(async () =>
        {
            try
            {
                var picker = new Windows.Storage.Pickers.FileOpenPicker
                {
                    SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.PicturesLibrary,
                };
                foreach (var extension in new[] { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".bmp" })
                {
                    picker.FileTypeFilter.Add(extension);
                }
                var file = await picker.PickSingleFileAsync();
                picked.TrySetResult(file?.Path);
            }
            catch (Exception ex)
            {
                picked.TrySetException(ex);
            }
        });
        if (!queued)
        {
            picked.TrySetResult(null);
        }

        try
        {
            if (await picked.Task is { Length: > 0 } path)
            {
                await GuardedAsync(async m => await m.AddFileReferenceAsync(detail.Id, path, null));
            }
        }
        catch (Exception ex)
        {
            SetStatus($"Could not add that image — {ex.Message}");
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
