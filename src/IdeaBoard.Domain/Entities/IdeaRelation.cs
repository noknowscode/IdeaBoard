using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Domain.Entities;

public sealed record IdeaRelation(
    RelationId Id,
    IdeaId FromIdeaId,
    IdeaId ToIdeaId,
    RelationKind Kind,
    DateTimeOffset CreatedAt,
    string? Rationale);
