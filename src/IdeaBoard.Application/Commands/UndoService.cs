using IdeaBoard.Application.Ports;
using IdeaBoard.Domain.Entities;
using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Application.Commands;

/// <summary>
/// One reversible operation. Undo removes the operation's meaningful events, deletes entities it
/// created, restores before-snapshots, and is only eligible while every affected idea is still at
/// the revision the operation left it at (matrix §20: stale operations are removed, never replayed).
/// </summary>
public sealed record UndoEntry(
    OperationId OperationId,
    string Description,
    IReadOnlyList<IdeaNode> BeforeSnapshots,
    IReadOnlyList<(IdeaId Id, long RevisionAfter)> Guards,
    IReadOnlyList<IdeaId> CreatedIdeas,
    IReadOnlyList<RelationId> CreatedRelations,
    IReadOnlyList<ReferenceId> CreatedReferences,
    IReadOnlyList<IdeaReference> RestoreReferences);

public sealed class UndoIneligibleException(string message) : Exception(message);

public sealed class UndoService(IIdeaRepository repository, IDomainChangeNotifier notifier)
{
    private const int MaxEntries = 50;
    private readonly List<UndoEntry> _stack = [];
    private readonly Lock _gate = new();

    public void Push(UndoEntry entry)
    {
        lock (_gate)
        {
            _stack.Add(entry);
            if (_stack.Count > MaxEntries)
            {
                _stack.RemoveAt(0);
            }
        }
    }

    public string? PeekDescription()
    {
        lock (_gate)
        {
            return _stack.Count > 0 ? _stack[^1].Description : null;
        }
    }

    /// <summary>Undoes the most recent entry. Returns its description, or null when the stack is empty.</summary>
    public async Task<string?> UndoAsync(CancellationToken ct = default)
    {
        UndoEntry entry;
        lock (_gate)
        {
            if (_stack.Count == 0)
            {
                return null;
            }
            entry = _stack[^1];
            _stack.RemoveAt(_stack.Count - 1);
        }

        try
        {
            await repository.UndoOperationAsync(entry, ct);
        }
        catch (UndoIneligibleException)
        {
            // The operation is no longer reversible; drop it rather than corrupting current state.
            throw;
        }

        var affected = entry.Guards.Select(g => g.Id).Concat(entry.CreatedIdeas).Distinct().ToList();
        notifier.Publish(new DomainChange(DomainChangeKind.IdeaUpdated, affected, entry.OperationId));
        return entry.Description;
    }
}
