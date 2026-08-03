using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Application.Ports;

public enum DomainChangeKind
{
    IdeaCaptured,
    IdeaUpdated,
    StageChanged,
    DirectionChanged,
    BranchCreated,
    Combined,
    ReferenceChanged,
    ArchiveChanged
}

public sealed record DomainChange(DomainChangeKind Kind, IReadOnlyList<IdeaId> AffectedIdeas, OperationId OperationId);

/// <summary>One coherent notification per committed transaction (state matrix §23, invariant 10). All views observe the same feed.</summary>
public interface IDomainChangeNotifier
{
    event Action<DomainChange>? Changed;
    void Publish(DomainChange change);
}

public sealed class DomainChangeNotifier : IDomainChangeNotifier
{
    public event Action<DomainChange>? Changed;
    public void Publish(DomainChange change) => Changed?.Invoke(change);
}
