using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Domain.Entities;

public sealed record IdeaReference(
    ReferenceId Id,
    IdeaId IdeaId,
    ReferenceKind Kind,
    string DisplayName,
    Uri? Url,
    string? ManagedRelativePath,
    string? ExternalPath,
    string? MediaType,
    DateTimeOffset AddedAt,
    ReferenceAvailability Availability);
