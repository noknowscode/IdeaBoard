using IdeaBoard.Domain;
using IdeaBoard.Domain.Entities;
using IdeaBoard.Domain.Policies;
using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Application.Services;

public sealed record LayoutNode(IdeaId Id, double X, double Y, double Width, double Height)
{
    public double CenterY => Y + Height / 2;
    public double Right => X + Width;
}

public sealed record LayoutEdge(IdeaId FromId, IdeaId ToId, RelationKind Kind, double X1, double Y1, double X2, double Y2);

public sealed record GraphLayout(
    IReadOnlyList<LayoutNode> Nodes,
    IReadOnlyList<LayoutEdge> Edges,
    double Width,
    double Height);

/// <summary>
/// Deterministic left-to-right rooted-tree layout (arch brief §11). Root at depth 0, children at depth +1,
/// siblings ordered by creation date. Combine links route as cross-links and never influence ancestry layout.
/// </summary>
public sealed class GraphLayoutService
{
    public const double NodeWidth = 236;
    public const double NodeHeight = 178;
    public const double HorizontalGap = 104;
    public const double VerticalGap = 22;
    public const double FamilyGap = 56;
    public const double Padding = 32;

    public GraphLayout Layout(
        ProjectGraph graph,
        IReadOnlyList<IdeaId> roots,
        IReadOnlyDictionary<IdeaId, DateTimeOffset> createdAt,
        IEnumerable<IdeaRelation> combineRelations)
    {
        var positions = new Dictionary<IdeaId, LayoutNode>();
        double cursorY = Padding;

        foreach (var root in roots.OrderBy(r => createdAt.TryGetValue(r, out var t) ? t : DateTimeOffset.MaxValue))
        {
            cursorY = LayoutSubtree(graph, root, depth: 0, cursorY, createdAt, positions) + FamilyGap;
        }

        var edges = new List<LayoutEdge>();
        foreach (var node in positions.Values)
        {
            foreach (var child in graph.ChildrenOf(node.Id))
            {
                if (positions.TryGetValue(child, out var childNode))
                {
                    edges.Add(new LayoutEdge(node.Id, child, RelationKind.Branch,
                        node.Right, node.CenterY, childNode.X, childNode.CenterY));
                }
            }
        }
        foreach (var combine in combineRelations.Where(r => r.Kind == RelationKind.CombinedInto))
        {
            if (positions.TryGetValue(combine.FromIdeaId, out var from) && positions.TryGetValue(combine.ToIdeaId, out var to))
            {
                edges.Add(new LayoutEdge(combine.FromIdeaId, combine.ToIdeaId, RelationKind.CombinedInto,
                    from.Right, from.CenterY, to.X, to.CenterY));
            }
        }

        var width = positions.Count == 0 ? 0 : positions.Values.Max(n => n.Right) + Padding;
        var height = positions.Count == 0 ? 0 : positions.Values.Max(n => n.Y + n.Height) + Padding;
        return new GraphLayout([.. positions.Values], edges, width, height);
    }

    /// <summary>Lays out a subtree; returns the bottom Y of the space it consumed.</summary>
    private static double LayoutSubtree(
        ProjectGraph graph,
        IdeaId node,
        int depth,
        double top,
        IReadOnlyDictionary<IdeaId, DateTimeOffset> createdAt,
        Dictionary<IdeaId, LayoutNode> positions)
    {
        var x = Padding + depth * (NodeWidth + HorizontalGap);
        var children = graph.ChildrenOf(node)
            .OrderBy(c => createdAt.TryGetValue(c, out var t) ? t : DateTimeOffset.MaxValue)
            .ToList();

        if (children.Count == 0)
        {
            positions[node] = new LayoutNode(node, x, top, NodeWidth, NodeHeight);
            return top + NodeHeight;
        }

        var childTop = top;
        foreach (var child in children)
        {
            childTop = LayoutSubtree(graph, child, depth + 1, childTop, createdAt, positions) + VerticalGap;
        }
        var bottom = childTop - VerticalGap;

        var firstChild = positions[children[0]];
        var lastChild = positions[children[^1]];
        var centerY = (firstChild.CenterY + lastChild.CenterY) / 2;
        var y = Math.Max(top, centerY - NodeHeight / 2);
        positions[node] = new LayoutNode(node, x, y, NodeWidth, NodeHeight);
        return Math.Max(bottom, y + NodeHeight);
    }
}
