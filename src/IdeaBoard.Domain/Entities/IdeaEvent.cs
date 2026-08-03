using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Domain.Entities;

/// <summary>Structured payload persisted with a meaningful event. All members optional; the factory fills what applies.</summary>
public sealed record EventPayload
{
    public static readonly EventPayload Empty = new();

    public IdeaStage? OldStage { get; init; }
    public IdeaStage? NewStage { get; init; }
    public IdeaStage? PreviousActiveStage { get; init; }
    public DirectionState? OldDirection { get; init; }
    public DirectionState? NewDirection { get; init; }
    public string? Rationale { get; init; }
    public IdeaId? RelatedIdeaId { get; init; }
    public string? RelatedIdeaTitle { get; init; }
}

public sealed record IdeaEvent(
    EventId Id,
    IdeaId IdeaId,
    IdeaId ProjectRootId,
    IdeaEventKind Kind,
    DateTimeOffset OccurredAt,
    long Sequence,
    string Title,
    string? Detail,
    EventPayload Payload,
    OperationId OperationId);
