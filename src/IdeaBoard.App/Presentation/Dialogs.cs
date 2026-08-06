using IdeaBoard.Application.Commands;
using IdeaBoard.Domain;

namespace IdeaBoard.App.Presentation;

// Dialogs are built in code and route every commit through MainModel — they own no domain logic
// (component inventory §13: no dialog creates history text independently of the event factory).

/// <summary>
/// Applies the Idea Board dialog chrome. Every dialog must call this: the style is keyed rather
/// than implicit because implicit styles match on exact type, and these are ContentDialog
/// subclasses — an implicit style would leave them wearing stock Material chrome.
/// </summary>
internal static class DialogStyle
{
    public static T Styled<T>(this T dialog) where T : ContentDialog
    {
        if (Microsoft.UI.Xaml.Application.Current.Resources.TryGetValue("IdeaBoard.DialogStyle", out var found)
            && found is Style style)
        {
            dialog.Style = style;
        }

        return dialog;
    }
}

/// <summary>Quick Capture (design brief §11): one dominant field, failure preserves input.</summary>
public sealed partial class QuickCaptureDialog : ContentDialog
{
    private readonly MainModel _model;
    private readonly TextBox _title;
    private readonly TextBox _note;
    private readonly TextBlock _error;
    private Guid? _captured;

    public QuickCaptureDialog(MainModel model)
    {
        _model = model;
        this.Styled();
        Title = "New idea";
        PrimaryButtonText = "Capture";
        CloseButtonText = "Cancel";
        DefaultButton = ContentDialogButton.Primary;
        IsPrimaryButtonEnabled = false;

        _title = new TextBox { PlaceholderText = "What's the idea?", MinWidth = 380 };
        _title.TextChanged += (_, _) => IsPrimaryButtonEnabled = _title.Text.Trim().Length > 0;
        _note = new TextBox
        {
            PlaceholderText = "Seed note (optional)",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 72,
        };
        _error = new TextBlock { Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap };
        var hint = new TextBlock
        {
            Text = "Starts in Captured. Shape it later.",
            Opacity = 0.6,
        };
        Content = new StackPanel { Spacing = 10, Children = { _title, _note, hint, _error } };
        PrimaryButtonClick += OnPrimaryAsync;
        Loaded += (_, _) => _title.Focus(FocusState.Programmatic);
    }

    private async void OnPrimaryAsync(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            IsPrimaryButtonEnabled = false;
            _captured = await _model.CaptureAsync(_title.Text, _note.Text, openAfter: false);
        }
        catch (Exception ex)
        {
            args.Cancel = true; // keep entered text; stay retryable
            _error.Text = $"Could not capture: {ex.Message}";
            _error.Visibility = Visibility.Visible;
            IsPrimaryButtonEnabled = true;
        }
        finally
        {
            deferral.Complete();
        }
    }

    public async Task<Guid?> ShowCapturedAsync()
    {
        await ShowAsync();
        return _captured;
    }
}

/// <summary>Branch composer (design brief §15): title required, inheritance optional, Candidate by default.</summary>
public sealed partial class BranchDialog : ContentDialog
{
    private readonly MainModel _model;
    private readonly Guid _sourceId;
    private readonly TextBox _title;
    private readonly TextBox _intent;
    private readonly CheckBox _copySummary;
    private readonly CheckBox _copyReferences;
    private readonly CheckBox _copyOutcome;
    private readonly CheckBox _startWithNext;
    private readonly ComboBox _direction;
    private readonly TextBlock _error;
    private Guid? _branched;

    public BranchDialog(MainModel model, Guid sourceId, string sourceTitle)
    {
        _model = model;
        _sourceId = sourceId;
        this.Styled();
        Title = $"Branch from “{sourceTitle}”";
        PrimaryButtonText = "Branch";
        CloseButtonText = "Cancel";
        DefaultButton = ContentDialogButton.Primary;
        IsPrimaryButtonEnabled = false;

        _title = new TextBox { PlaceholderText = "New direction title", MinWidth = 380 };
        _title.TextChanged += (_, _) => IsPrimaryButtonEnabled = _title.Text.Trim().Length > 0;
        _intent = new TextBox { PlaceholderText = "Hypothesis or intent (optional)", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        _copySummary = new CheckBox { Content = "Copy summary", IsChecked = true };
        _copyReferences = new CheckBox { Content = "Copy references" };
        _copyOutcome = new CheckBox { Content = "Copy intended outcome" };
        _startWithNext = new CheckBox { Content = "Start with source next step" };
        _direction = new ComboBox { ItemsSource = new[] { "Candidate", "Active" }, SelectedIndex = 0 };
        _error = new TextBlock { Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap };
        var hint = new TextBlock { Text = "The source stays intact. The branch starts in Exploring.", Opacity = 0.6 };

        Content = new StackPanel
        {
            Spacing = 10,
            Children = { _title, _intent, _copySummary, _copyReferences, _copyOutcome, _startWithNext, _direction, hint, _error },
        };
        PrimaryButtonClick += OnPrimaryAsync;
        Loaded += (_, _) => _title.Focus(FocusState.Programmatic);
    }

    private async void OnPrimaryAsync(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            IsPrimaryButtonEnabled = false;
            _branched = await _model.BranchAsync(_sourceId, new BranchOptions(
                _title.Text,
                _intent.Text.Trim().Length > 0 ? _intent.Text : null,
                _copySummary.IsChecked == true,
                _copyReferences.IsChecked == true,
                _copyOutcome.IsChecked == true,
                _startWithNext.IsChecked == true,
                _direction.SelectedIndex == 1 ? DirectionState.Active : DirectionState.Candidate),
                openAfter: false);
        }
        catch (Exception ex)
        {
            args.Cancel = true;
            _error.Text = $"Could not branch: {ex.Message}";
            _error.Visibility = Visibility.Visible;
            IsPrimaryButtonEnabled = true;
        }
        finally
        {
            deferral.Complete();
        }
    }

    public async Task<Guid?> ShowBranchedAsync()
    {
        await ShowAsync();
        return _branched;
    }
}

/// <summary>Combine dialog (design brief §16): "Combine into", never "Merge"; both branches remain.</summary>
public sealed partial class CombineDialog : ContentDialog
{
    private readonly MainModel _model;
    private readonly Guid _sourceId;
    private readonly ComboBox _destination;
    private readonly TextBox _rationale;
    private readonly CheckBox _copyReferences;
    private readonly CheckBox _pauseSource;
    private readonly CheckBox _rejectSource;
    private readonly TextBlock _error;
    private IReadOnlyList<LineageLink> _targets = [];

    public CombineDialog(MainModel model, Guid sourceId, string sourceTitle)
    {
        _model = model;
        _sourceId = sourceId;
        this.Styled();
        Title = $"Combine “{sourceTitle}” into…";
        PrimaryButtonText = "Combine";
        CloseButtonText = "Cancel";
        DefaultButton = ContentDialogButton.Primary;
        IsPrimaryButtonEnabled = false;

        _destination = new ComboBox { PlaceholderText = "Destination idea", MinWidth = 380 };
        _destination.SelectionChanged += (_, _) => UpdateReady();
        _rationale = new TextBox
        {
            PlaceholderText = "What is being combined? (required)",
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 64,
        };
        _rationale.TextChanged += (_, _) => UpdateReady();
        _copyReferences = new CheckBox { Content = "Copy references as links" };
        _pauseSource = new CheckBox { Content = "Pause the source branch" };
        _rejectSource = new CheckBox { Content = "Set the source aside as rejected" };
        _error = new TextBlock { Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap };
        var hint = new TextBlock { Text = "Both branches remain, with their full histories.", Opacity = 0.6 };

        Content = new StackPanel
        {
            Spacing = 10,
            Children = { _destination, _rationale, _copyReferences, _pauseSource, _rejectSource, hint, _error },
        };
        PrimaryButtonClick += OnPrimaryAsync;
        Loaded += OnLoadedAsync;
    }

    private async void OnLoadedAsync(object sender, RoutedEventArgs e)
    {
        _targets = await _model.Projections.BuildCombineTargetsAsync(_sourceId, CancellationToken.None);
        _destination.ItemsSource = _targets.Select(t => $"{t.Title}  ·  {t.Meta}").ToList();
        if (_targets.Count == 0)
        {
            _error.Text = "No available destinations in this project family.";
            _error.Visibility = Visibility.Visible;
        }
    }

    private void UpdateReady() =>
        IsPrimaryButtonEnabled = _destination.SelectedIndex >= 0 && _rationale.Text.Trim().Length > 0;

    private async void OnPrimaryAsync(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            IsPrimaryButtonEnabled = false;
            var destination = _targets[_destination.SelectedIndex];
            await _model.CombineAsync(_sourceId, destination.Id, new CombineOptions(
                _rationale.Text,
                _copyReferences.IsChecked == true,
                _pauseSource.IsChecked == true,
                _rejectSource.IsChecked == true));
        }
        catch (Exception ex)
        {
            args.Cancel = true;
            _error.Text = $"Could not combine: {ex.Message}";
            _error.Visibility = Visibility.Visible;
            UpdateReady();
        }
        finally
        {
            deferral.Complete();
        }
    }

    public Task ShowCombineAsync() => ShowAsync().AsTask();
}
