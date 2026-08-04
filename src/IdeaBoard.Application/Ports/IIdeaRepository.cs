using IdeaBoard.Domain;
using IdeaBoard.Domain.Entities;
using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Application.Ports;

/// <summary>Paged, filtered meaningful-event query (arch brief §12).</summary>
public sealed record EventQuery(
    IdeaId? ProjectRootId,
    IReadOnlyCollection<IdeaEventKind>? Kinds,
    long? BeforeSequence,
    int Take);

/// <summary>
/// Persistence port. Every mutating method is one atomic transaction: either all rows commit or none do.
/// Revision-guarded updates throw <see cref="RevisionConflictException"/> when the stored revision differs.
/// </summary>
public interface IIdeaRepository
{
    // Queries
    Task<IdeaNode?> GetIdeaAsync(IdeaId id, CancellationToken ct = default);
    Task<IReadOnlyList<IdeaNode>> GetAllIdeasAsync(bool includeArchived = false, CancellationToken ct = default);
    Task<IReadOnlyList<IdeaRelation>> GetAllRelationsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<IdeaEvent>> GetEventsAsync(EventQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<IdeaEvent>> GetEventsForIdeaAsync(IdeaId ideaId, int take, CancellationToken ct = default);
    Task<IReadOnlyList<IdeaReference>> GetReferencesAsync(IdeaId ideaId, CancellationToken ct = default);

    /// <summary>
    /// The earliest image reference for every idea that has one, in a single query.
    /// The board needs a preview per card, so this must never become a per-card lookup.
    /// </summary>
    Task<IReadOnlyDictionary<IdeaId, IdeaReference>> GetImagePreviewsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<IdeaNode>> SearchIdeasAsync(string text, int take, CancellationToken ct = default);

    // Atomic commands
    Task InsertIdeaAsync(IdeaNode idea, IdeaEvent captureEvent, CancellationToken ct = default);
    Task UpdateIdeaAsync(IdeaNode updated, long expectedRevision, IReadOnlyList<IdeaEvent> events, CancellationToken ct = default);
    Task InsertBranchAsync(IdeaNode branch, IdeaRelation relation, IdeaNode updatedSource, long expectedSourceRevision, IReadOnlyList<IdeaEvent> events, CancellationToken ct = default);
    Task InsertCombineAsync(IdeaRelation relation, IdeaNode updatedSource, long expectedSourceRevision, IdeaNode updatedDestination, long expectedDestinationRevision, IReadOnlyList<IdeaEvent> events, CancellationToken ct = default);
    Task InsertReferenceAsync(IdeaReference reference, IdeaNode updatedIdea, long expectedRevision, IdeaEvent? @event, CancellationToken ct = default);
    Task DeleteReferenceAsync(ReferenceId referenceId, IdeaNode updatedIdea, long expectedRevision, IdeaEvent? @event, CancellationToken ct = default);
    Task ArchiveFamilyAsync(IReadOnlyList<IdeaNode> updatedFamily, IReadOnlyList<IdeaEvent> events, CancellationToken ct = default);

    /// <summary>
    /// Reverses one committed operation atomically: verifies revision guards, deletes the operation's
    /// events and created rows, restores before-snapshots (with a bumped revision), and re-inserts
    /// references removed by the operation. Throws when a guard fails.
    /// </summary>
    Task UndoOperationAsync(Commands.UndoEntry entry, CancellationToken ct = default);
}

/// <summary>Thrown when a revision-guarded update matched zero rows; the UI presents Reload / Keep Draft / Review.</summary>
public sealed class RevisionConflictException(IdeaId ideaId, long expectedRevision)
    : Exception($"Idea {ideaId} changed since revision {expectedRevision} was read.")
{
    public IdeaId IdeaId { get; } = ideaId;
    public long ExpectedRevision { get; } = expectedRevision;
}
