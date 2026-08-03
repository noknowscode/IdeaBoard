using IdeaBoard.Domain.Entities;
using IdeaBoard.Domain.Policies;
using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Domain.Events;

/// <summary>
/// The only place meaningful-event titles are composed (05_STATE_AND_TRANSITION_MATRIX §4:
/// "The event factory decides language from old/new state; views do not compose it independently").
/// </summary>
public sealed class MeaningfulEventFactory(IClock clock, IIdGenerator ids)
{
    private long _sequence;

    private IdeaEvent Create(IdeaId ideaId, IdeaId projectRootId, IdeaEventKind kind, string title, string? detail, EventPayload payload, OperationId operationId) =>
        new(
            new EventId(ids.NewGuid()),
            ideaId,
            projectRootId,
            kind,
            clock.UtcNow,
            Interlocked.Increment(ref _sequence),
            title,
            string.IsNullOrWhiteSpace(detail) ? null : detail!.Trim(),
            payload,
            operationId);

    public IdeaEvent Captured(IdeaNode idea, IdeaId rootId, OperationId op) =>
        Create(idea.Id, rootId, IdeaEventKind.Captured, "Captured", idea.Summary is { Length: > 0 } s ? s : null, EventPayload.Empty, op);

    public IdeaEvent StageChanged(IdeaNode idea, IdeaId rootId, IdeaStage oldStage, IdeaStage newStage, string? rationale, OperationId op)
    {
        var payload = new EventPayload { OldStage = oldStage, NewStage = newStage, Rationale = rationale, PreviousActiveStage = LifecycleTransitionPolicy.IsActiveWorkingStage(oldStage) ? oldStage : idea.PreviousActiveStage };
        var (kind, title) = (oldStage, newStage) switch
        {
            (_, IdeaStage.Paused) => (IdeaEventKind.Paused, "Paused"),
            (_, IdeaStage.Completed) => (IdeaEventKind.Completed, "Completed"),
            (IdeaStage.Paused, _) => (IdeaEventKind.Resumed, $"Resumed in {newStage}"),
            (IdeaStage.Completed, _) => (IdeaEventKind.Reopened, $"Reopened in {newStage}"),
            _ when LifecycleTransitionPolicy.IsReturn(oldStage, newStage) => (IdeaEventKind.StageChanged, $"Returned to {newStage}"),
            _ => (IdeaEventKind.StageChanged, $"Moved to {newStage}"),
        };
        return Create(idea.Id, rootId, kind, title, rationale, payload, op);
    }

    public IdeaEvent BranchCreated(IdeaNode source, IdeaId rootId, IdeaNode branch, OperationId op) =>
        Create(source.Id, rootId, IdeaEventKind.BranchCreated, $"Branched into “{branch.Title}”", null,
            new EventPayload { RelatedIdeaId = branch.Id, RelatedIdeaTitle = branch.Title }, op);

    public IdeaEvent BranchStarted(IdeaNode branch, IdeaId rootId, IdeaNode source, string? intent, OperationId op) =>
        Create(branch.Id, rootId, IdeaEventKind.BranchStarted, $"Branched from “{source.Title}”", intent,
            new EventPayload { RelatedIdeaId = source.Id, RelatedIdeaTitle = source.Title }, op);

    public IdeaEvent DirectionChanged(IdeaNode idea, IdeaId rootId, DirectionState oldDirection, DirectionState newDirection, string? rationale, OperationId op)
    {
        var title = (oldDirection, newDirection) switch
        {
            (_, DirectionState.Rejected) => "Direction rejected",
            (DirectionState.Rejected, DirectionState.Candidate) => "Restored as candidate",
            (DirectionState.Rejected, DirectionState.Active) => "Reconsidered and made active",
            (_, DirectionState.Active) => "Made the active direction",
            _ => "Returned to candidate",
        };
        return Create(idea.Id, rootId, IdeaEventKind.DirectionChanged, title, rationale,
            new EventPayload { OldDirection = oldDirection, NewDirection = newDirection, Rationale = rationale }, op);
    }

    public IdeaEvent CombinedInto(IdeaNode source, IdeaId rootId, IdeaNode destination, string rationale, OperationId op) =>
        Create(source.Id, rootId, IdeaEventKind.CombinedInto, $"Combined into “{destination.Title}”", rationale,
            new EventPayload { RelatedIdeaId = destination.Id, RelatedIdeaTitle = destination.Title, Rationale = rationale }, op);

    public IdeaEvent CombineReceived(IdeaNode destination, IdeaId rootId, IdeaNode source, string rationale, OperationId op) =>
        Create(destination.Id, rootId, IdeaEventKind.CombineReceived, $"Received work from “{source.Title}”", rationale,
            new EventPayload { RelatedIdeaId = source.Id, RelatedIdeaTitle = source.Title, Rationale = rationale }, op);

    public IdeaEvent CombineRemoved(IdeaNode source, IdeaId rootId, IdeaNode destination, OperationId op) =>
        Create(source.Id, rootId, IdeaEventKind.CombineRemoved, $"Combine relationship with “{destination.Title}” removed", null,
            new EventPayload { RelatedIdeaId = destination.Id, RelatedIdeaTitle = destination.Title }, op);

    public IdeaEvent ProgressRecorded(IdeaNode idea, IdeaId rootId, string whatChanged, string? learned, OperationId op) =>
        Create(idea.Id, rootId, IdeaEventKind.ProgressRecorded, "Progress recorded", Combine(whatChanged, learned), new EventPayload(), op);

    public IdeaEvent DecisionRecorded(IdeaNode idea, IdeaId rootId, string decision, string? rationale, OperationId op) =>
        Create(idea.Id, rootId, IdeaEventKind.DecisionRecorded, decision, rationale, new EventPayload { Rationale = rationale }, op);

    public IdeaEvent OutcomeChanged(IdeaNode idea, IdeaId rootId, OperationId op) =>
        Create(idea.Id, rootId, IdeaEventKind.OutcomeChanged, "Intended outcome updated", idea.IntendedOutcome, EventPayload.Empty, op);

    public IdeaEvent ReferenceAdded(IdeaNode idea, IdeaId rootId, IdeaReference reference, OperationId op) =>
        Create(idea.Id, rootId, IdeaEventKind.ReferenceAdded, $"Added reference “{reference.DisplayName}”", null, EventPayload.Empty, op);

    public IdeaEvent ReferenceRemoved(IdeaNode idea, IdeaId rootId, string displayName, OperationId op) =>
        Create(idea.Id, rootId, IdeaEventKind.ReferenceRemoved, $"Removed reference “{displayName}”", null, EventPayload.Empty, op);

    public IdeaEvent Archived(IdeaNode idea, IdeaId rootId, OperationId op) =>
        Create(idea.Id, rootId, IdeaEventKind.Archived, "Archived", null, EventPayload.Empty, op);

    public IdeaEvent Restored(IdeaNode idea, IdeaId rootId, OperationId op) =>
        Create(idea.Id, rootId, IdeaEventKind.Restored, "Restored from archive", null, EventPayload.Empty, op);

    private static string? Combine(string first, string? second) =>
        string.IsNullOrWhiteSpace(second) ? first : $"{first}\n\nLearned: {second}";
}
