using IdeaBoard.Domain;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace IdeaBoard.App.Presentation;

public sealed partial class TimelineView : UserControl
{
    private static readonly IReadOnlyDictionary<string, IdeaEventKind[]> Groups = new Dictionary<string, IdeaEventKind[]>
    {
        ["Progress"] = [IdeaEventKind.ProgressRecorded],
        ["Decisions"] = [IdeaEventKind.DecisionRecorded, IdeaEventKind.OutcomeChanged],
        ["Stages"] = [IdeaEventKind.Captured, IdeaEventKind.StageChanged, IdeaEventKind.Paused, IdeaEventKind.Resumed, IdeaEventKind.Completed, IdeaEventKind.Reopened],
        ["Branches"] = [IdeaEventKind.BranchCreated, IdeaEventKind.BranchStarted, IdeaEventKind.DirectionChanged, IdeaEventKind.CombinedInto, IdeaEventKind.CombineReceived, IdeaEventKind.CombineRemoved],
        ["References"] = [IdeaEventKind.ReferenceAdded, IdeaEventKind.ReferenceRemoved],
    };

    private MainPage? _shell;
    private readonly HashSet<string> _activeGroups = [];

    public TimelineView()
    {
        this.InitializeComponent();
    }

    public void Attach(MainPage shell)
    {
        _shell = shell;
        foreach (var button in new[] { GroupProgress, GroupDecisions, GroupStages, GroupBranches, GroupReferences })
        {
            MainPage.SetToggleVisual(button, false);
        }
    }

    private void OnGroupClick(object sender, RoutedEventArgs e)
    {
        if (_shell?.Model is not { } model || sender is not Button toggle)
        {
            return;
        }
        var key = toggle == GroupProgress ? "Progress"
            : toggle == GroupDecisions ? "Decisions"
            : toggle == GroupStages ? "Stages"
            : toggle == GroupBranches ? "Branches"
            : "References";
        var nowOn = !_activeGroups.Contains(key);
        if (nowOn)
        {
            _activeGroups.Add(key);
        }
        else
        {
            _activeGroups.Remove(key);
        }
        MainPage.SetToggleVisual(toggle, nowOn);
        model.ToggleEventKindGroup(Groups[key], nowOn);
    }

    private void OnEventClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is TimelineRow { IsHeader: false } row)
        {
            _shell?.OpenIdea(row.IdeaId);
        }
    }

    private void OnLoadEarlierClick(object sender, RoutedEventArgs e) =>
        _shell?.Model?.LoadEarlierTimeline();
}
