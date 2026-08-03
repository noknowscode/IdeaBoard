using IdeaBoard.Domain.Entities;
using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Domain.Policies;

/// <summary>
/// Immutable branch-ancestry graph built from Branch relations (05_STATE_AND_TRANSITION_MATRIX §7).
/// A project is a lineage: the root idea plus every descendant reached through Branch relations.
/// </summary>
public sealed class ProjectGraph
{
    private readonly Dictionary<IdeaId, IdeaId> _parentOf = [];
    private readonly Dictionary<IdeaId, List<IdeaId>> _childrenOf = [];

    public ProjectGraph(IEnumerable<IdeaRelation> branchRelations)
    {
        foreach (var relation in branchRelations)
        {
            if (relation.Kind != RelationKind.Branch)
            {
                continue;
            }
            if (relation.FromIdeaId == relation.ToIdeaId)
            {
                throw new DomainRuleException("A branch relation cannot point from an idea to itself.");
            }
            if (_parentOf.ContainsKey(relation.ToIdeaId))
            {
                throw new DomainRuleException("An idea can have at most one branch parent.");
            }
            _parentOf[relation.ToIdeaId] = relation.FromIdeaId;
            if (!_childrenOf.TryGetValue(relation.FromIdeaId, out var children))
            {
                _childrenOf[relation.FromIdeaId] = children = [];
            }
            children.Add(relation.ToIdeaId);
        }

        // Reject cycles up front so every later traversal terminates.
        foreach (var start in _parentOf.Keys)
        {
            var seen = new HashSet<IdeaId> { start };
            var current = start;
            while (_parentOf.TryGetValue(current, out var parent))
            {
                if (!seen.Add(parent))
                {
                    throw new DomainRuleException("Branch relations must not form a cycle.");
                }
                current = parent;
            }
        }
    }

    public IdeaId ResolveRoot(IdeaId idea)
    {
        var current = idea;
        while (_parentOf.TryGetValue(current, out var parent))
        {
            current = parent;
        }
        return current;
    }

    public IdeaId? ParentOf(IdeaId idea) => _parentOf.TryGetValue(idea, out var parent) ? parent : null;

    public IReadOnlyList<IdeaId> ChildrenOf(IdeaId idea) =>
        _childrenOf.TryGetValue(idea, out var children) ? children : [];

    public bool IsRoot(IdeaId idea) => !_parentOf.ContainsKey(idea);

    /// <summary>Root plus every transitive descendant, in deterministic depth-first order.</summary>
    public IReadOnlyList<IdeaId> Family(IdeaId root)
    {
        var result = new List<IdeaId>();
        var stack = new Stack<IdeaId>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            result.Add(current);
            var children = ChildrenOf(current);
            for (var i = children.Count - 1; i >= 0; i--)
            {
                stack.Push(children[i]);
            }
        }
        return result;
    }

    public int DepthOf(IdeaId idea)
    {
        var depth = 0;
        var current = idea;
        while (_parentOf.TryGetValue(current, out var parent))
        {
            depth++;
            current = parent;
        }
        return depth;
    }

    /// <summary>Path from root to the idea inclusive; used for breadcrumbs and branch-path labels.</summary>
    public IReadOnlyList<IdeaId> PathFromRoot(IdeaId idea)
    {
        var path = new List<IdeaId> { idea };
        var current = idea;
        while (_parentOf.TryGetValue(current, out var parent))
        {
            path.Add(parent);
            current = parent;
        }
        path.Reverse();
        return path;
    }

    /// <summary>True when adding a Branch relation parent → child would create a cycle (child is an ancestor of parent, or self).</summary>
    public bool WouldCreateCycle(IdeaId parent, IdeaId child)
    {
        if (parent == child)
        {
            return true;
        }
        var current = parent;
        while (_parentOf.TryGetValue(current, out var ancestor))
        {
            if (ancestor == child)
            {
                return true;
            }
            current = ancestor;
        }
        return false;
    }
}
