using IdeaBoard.Domain;
using IdeaBoard.Domain.Entities;
using IdeaBoard.Domain.Policies;
using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Domain.Tests;

public class ProjectGraphTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    private static IdeaRelation Branch(IdeaId from, IdeaId to) =>
        new(RelationId.New(), from, to, RelationKind.Branch, Now, null);

    [Fact]
    public void Root_resolution_walks_to_top_of_deep_lineage()
    {
        var ids = Enumerable.Range(0, 9).Select(_ => IdeaId.New()).ToArray();
        var relations = Enumerable.Range(0, 8).Select(i => Branch(ids[i], ids[i + 1]));
        var graph = new ProjectGraph(relations);

        Assert.Equal(ids[0], graph.ResolveRoot(ids[8]));
        Assert.Equal(8, graph.DepthOf(ids[8]));
        Assert.True(graph.IsRoot(ids[0]));
        Assert.False(graph.IsRoot(ids[1]));
    }

    [Fact]
    public void Family_includes_descendants_at_every_depth()
    {
        var root = IdeaId.New();
        var childA = IdeaId.New();
        var childB = IdeaId.New();
        var grandchild = IdeaId.New();
        var graph = new ProjectGraph([Branch(root, childA), Branch(root, childB), Branch(childA, grandchild)]);

        var family = graph.Family(root);
        Assert.Equal(4, family.Count);
        Assert.Equal(root, family[0]);
        Assert.Contains(grandchild, family);
    }

    [Fact]
    public void Self_branch_is_rejected()
    {
        var id = IdeaId.New();
        Assert.Throws<DomainRuleException>(() => new ProjectGraph([Branch(id, id)]));
    }

    [Fact]
    public void Second_parent_is_rejected()
    {
        var a = IdeaId.New();
        var b = IdeaId.New();
        var child = IdeaId.New();
        Assert.Throws<DomainRuleException>(() => new ProjectGraph([Branch(a, child), Branch(b, child)]));
    }

    [Fact]
    public void Multi_hop_cycle_is_rejected()
    {
        var a = IdeaId.New();
        var b = IdeaId.New();
        var c = IdeaId.New();
        Assert.Throws<DomainRuleException>(() => new ProjectGraph([Branch(a, b), Branch(b, c), Branch(c, a)]));
    }

    [Fact]
    public void WouldCreateCycle_detects_ancestor_and_self()
    {
        var root = IdeaId.New();
        var child = IdeaId.New();
        var graph = new ProjectGraph([Branch(root, child)]);

        Assert.True(graph.WouldCreateCycle(root, root));
        Assert.True(graph.WouldCreateCycle(child, root));
        Assert.False(graph.WouldCreateCycle(child, IdeaId.New()));
    }

    [Fact]
    public void PathFromRoot_orders_root_first()
    {
        var root = IdeaId.New();
        var mid = IdeaId.New();
        var leaf = IdeaId.New();
        var graph = new ProjectGraph([Branch(root, mid), Branch(mid, leaf)]);

        Assert.Equal([root, mid, leaf], graph.PathFromRoot(leaf));
    }

    [Fact]
    public void Combine_relations_do_not_affect_ancestry()
    {
        var root = IdeaId.New();
        var child = IdeaId.New();
        var other = IdeaId.New();
        var combine = new IdeaRelation(RelationId.New(), child, other, RelationKind.CombinedInto, Now, "insight");
        var graph = new ProjectGraph([Branch(root, child), combine]);

        Assert.Equal(root, graph.ResolveRoot(child));
        Assert.True(graph.IsRoot(other));
    }
}
