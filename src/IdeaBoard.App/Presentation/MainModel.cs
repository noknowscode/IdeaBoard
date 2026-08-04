using System.Runtime.CompilerServices;
using IdeaBoard.Application.Commands;
using IdeaBoard.Application.Ports;
using IdeaBoard.Domain;
using IdeaBoard.Domain.Entities;
using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.App.Presentation;

/// <summary>
/// MVUX shell model. Exposes immutable projections as feeds and named inputs as methods.
/// Views call the methods (directly or through generated commands); they never call repositories.
/// Transient view mechanics (which view is visible, map viewport) live in the views, per arch brief §7.4.
/// </summary>
public partial record MainModel(
    ProjectionService Projections,
    IdeaCommandService Commands,
    RefreshSignal Refresh,
    RecoveryDraftService RecoveryDrafts,
    IdeaBoard.Infrastructure.BackupService Backup)
{
    // ----- Undo and backup -----

    public string? PeekUndoDescription() => Commands.Undo.PeekDescription();

    public async ValueTask<string?> UndoAsync(CancellationToken ct = default) =>
        await Commands.Undo.UndoAsync(ct);

    public string BackupNow() =>
        Backup.BackupNow(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IdeaBoard", "backups"));

    // ----- Query inputs (transient session state; changes bump the refresh signal) -----

    private readonly HashSet<AttentionState> _filters =
        [AttentionState.Active, AttentionState.Paused, AttentionState.Dormant, AttentionState.Completed];
    private string _search = string.Empty;
    private Guid? _focusedId;
    private Guid? _selectedProjectRootId;
    private readonly HashSet<IdeaEventKind> _eventKinds = [];
    private int _timelineTake = 100;

    public IState<string> SaveStatus => State<string>.Value(this, () => string.Empty);

    // ----- Feeds: one shared source of truth per surface -----

    public IFeed<BoardSnapshot> Board => Feed.AsyncEnumerable(BoardStream);

    private async IAsyncEnumerable<BoardSnapshot> BoardStream([EnumeratorCancellation] CancellationToken ct = default)
    {
        await foreach (var _ in Refresh.Listen(ct))
        {
            yield return await Projections.BuildBoardAsync(_filters, _search, ct);
        }
    }

    public IFeed<FocusDetail> Focus => Feed.AsyncEnumerable(FocusStream);

    private async IAsyncEnumerable<FocusDetail> FocusStream([EnumeratorCancellation] CancellationToken ct = default)
    {
        await foreach (var _ in Refresh.Listen(ct))
        {
            var detail = await Projections.BuildFocusAsync(_focusedId, ct);
            if (detail is not null)
            {
                yield return detail;
            }
        }
    }

    public IFeed<MapSnapshot> Map => Feed.AsyncEnumerable(MapStream);

    private async IAsyncEnumerable<MapSnapshot> MapStream([EnumeratorCancellation] CancellationToken ct = default)
    {
        await foreach (var _ in Refresh.Listen(ct))
        {
            yield return await Projections.BuildMapAsync(_selectedProjectRootId, ct);
        }
    }

    public IFeed<TimelineSnapshot> Timeline => Feed.AsyncEnumerable(TimelineStream);

    private async IAsyncEnumerable<TimelineSnapshot> TimelineStream([EnumeratorCancellation] CancellationToken ct = default)
    {
        await foreach (var _ in Refresh.Listen(ct))
        {
            yield return await Projections.BuildTimelineAsync(
                _selectedProjectRootId,
                _eventKinds.Count == 0 ? null : _eventKinds,
                _timelineTake,
                ct);
        }
    }

    public IFeed<IReadOnlyList<ProjectChoice>> Projects => Feed.AsyncEnumerable(ProjectsStream);

    private async IAsyncEnumerable<IReadOnlyList<ProjectChoice>> ProjectsStream([EnumeratorCancellation] CancellationToken ct = default)
    {
        await foreach (var _ in Refresh.Listen(ct))
        {
            yield return await Projections.BuildProjectsAsync(ct);
        }
    }

    // ----- Named inputs -----

    public Guid? FocusedId => _focusedId;
    public Guid? SelectedProjectRootId => _selectedProjectRootId;
    public IReadOnlySet<AttentionState> Filters => _filters;

    public void OpenIdea(Guid id)
    {
        _focusedId = id;
        Refresh.Bump();
    }

    public void CloseFocus()
    {
        _focusedId = null;
        Refresh.Bump();
    }

    public void SetSearch(string text)
    {
        _search = text?.Trim() ?? string.Empty;
        Refresh.Bump();
    }

    public bool ToggleFilter(AttentionState state)
    {
        // Filters are inclusive; an empty set would show nothing, so the last filter cannot be removed.
        if (_filters.Contains(state))
        {
            if (_filters.Count == 1)
            {
                return true;
            }
            _filters.Remove(state);
        }
        else
        {
            _filters.Add(state);
        }
        Refresh.Bump();
        return _filters.Contains(state);
    }

    public void ResetFilters()
    {
        _filters.UnionWith([AttentionState.Active, AttentionState.Paused, AttentionState.Dormant, AttentionState.Completed]);
        _search = string.Empty;
        Refresh.Bump();
    }

    public void SelectProject(Guid? rootId)
    {
        _selectedProjectRootId = rootId == Guid.Empty ? null : rootId;
        Refresh.Bump();
    }

    public void ToggleEventKindGroup(IReadOnlyCollection<IdeaEventKind> group, bool include)
    {
        if (include)
        {
            _eventKinds.UnionWith(group);
        }
        else
        {
            _eventKinds.ExceptWith(group);
        }
        Refresh.Bump();
    }

    public void LoadEarlierTimeline()
    {
        _timelineTake += 100;
        Refresh.Bump();
    }

    // ----- Domain commands (thin passthroughs; every input path converges here) -----

    public async ValueTask<Guid> CaptureAsync(string title, string? seedNote, bool openAfter, CancellationToken ct = default)
    {
        var idea = await Commands.CaptureAsync(title, seedNote, ct);
        if (openAfter)
        {
            _focusedId = idea.Id.Value;
            Refresh.Bump();
        }
        return idea.Id.Value;
    }

    public async ValueTask MoveStageAsync(Guid ideaId, IdeaStage target, string? rationale = null, CancellationToken ct = default) =>
        await Commands.ChangeStageAsync(new IdeaId(ideaId), target, rationale, ct);

    public async ValueTask SaveContinuityAsync(Guid ideaId, long revision, ContinuityEdit edit, CancellationToken ct = default)
    {
        await SaveStatus.SetAsync("Saving…", ct);
        try
        {
            await Commands.EditContinuityAsync(new IdeaId(ideaId), edit, revision, ct);
            await SaveStatus.SetAsync("Saved", ct);
        }
        catch (RevisionConflictException)
        {
            await SaveStatus.SetAsync("Conflict — this idea changed elsewhere. Reloaded the latest version.", ct);
            Refresh.Bump();
            throw;
        }
        catch
        {
            await SaveStatus.SetAsync("Save failed — your text is still here. Try again.", ct);
            throw;
        }
    }

    public async ValueTask RecordProgressAsync(Guid ideaId, string whatChanged, string? learned, string? newNextStep, CancellationToken ct = default) =>
        await Commands.RecordProgressAsync(new IdeaId(ideaId), whatChanged, learned, newNextStep, ct);

    public async ValueTask RecordDecisionAsync(Guid ideaId, string decision, string? rationale, string? updatedOutcome, CancellationToken ct = default) =>
        await Commands.RecordDecisionAsync(new IdeaId(ideaId), decision, rationale, updatedOutcome, ct);

    public async ValueTask<Guid> BranchAsync(Guid sourceId, BranchOptions options, bool openAfter, CancellationToken ct = default)
    {
        var branch = await Commands.CreateBranchAsync(new IdeaId(sourceId), options, ct);
        if (openAfter)
        {
            _focusedId = branch.Id.Value;
            Refresh.Bump();
        }
        return branch.Id.Value;
    }

    public async ValueTask ChangeDirectionAsync(Guid ideaId, DirectionState direction, string? rationale = null, CancellationToken ct = default) =>
        await Commands.ChangeDirectionAsync(new IdeaId(ideaId), direction, rationale, ct);

    public async ValueTask CombineAsync(Guid sourceId, Guid destinationId, CombineOptions options, CancellationToken ct = default) =>
        await Commands.CombineAsync(new IdeaId(sourceId), new IdeaId(destinationId), options, ct);

    public async ValueTask AddFileReferenceAsync(Guid ideaId, string path, string? displayName, CancellationToken ct = default) =>
        await Commands.AddFileReferenceAsync(new IdeaId(ideaId), path, displayName, ct);

    public async ValueTask AddUrlReferenceAsync(Guid ideaId, string url, string? displayName, CancellationToken ct = default) =>
        await Commands.AddUrlReferenceAsync(new IdeaId(ideaId), url, displayName, ct);

    public async ValueTask RemoveReferenceAsync(Guid ideaId, Guid referenceId, string displayName, CancellationToken ct = default) =>
        await Commands.RemoveReferenceAsync(new IdeaId(ideaId), new ReferenceId(referenceId), displayName, ct);
}
