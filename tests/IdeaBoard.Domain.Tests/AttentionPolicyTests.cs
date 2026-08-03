using IdeaBoard.Domain;
using IdeaBoard.Domain.Entities;
using IdeaBoard.Domain.Policies;
using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Domain.Tests;

public class AttentionPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly AttentionPolicy Policy = new(TimeSpan.FromDays(30));

    private static IdeaNode Idea(IdeaStage stage = IdeaStage.Exploring, DateTimeOffset? lastActivity = null, bool archived = false, AttentionOverride? over = null) =>
        IdeaNode.CreateRoot(IdeaId.New(), "Test", "", Now.AddDays(-100)) with
        {
            Stage = stage,
            LastMeaningfulActivityAt = lastActivity ?? Now,
            IsArchived = archived,
            AttentionOverride = over,
        };

    [Fact]
    public void Completed_stage_wins() =>
        Assert.Equal(AttentionState.Completed, Policy.Derive(Idea(IdeaStage.Completed, Now.AddDays(-400)), Now));

    [Fact]
    public void Paused_stage_wins_over_dormancy() =>
        Assert.Equal(AttentionState.Paused, Policy.Derive(Idea(IdeaStage.Paused, Now.AddDays(-400)), Now));

    [Fact]
    public void Archived_is_excluded() =>
        Assert.Null(Policy.Derive(Idea(archived: true), Now));

    [Fact]
    public void Just_before_threshold_is_active() =>
        Assert.Equal(AttentionState.Active, Policy.Derive(Idea(lastActivity: Now.AddDays(-30).AddSeconds(1)), Now));

    [Fact]
    public void Exactly_at_threshold_is_dormant() =>
        Assert.Equal(AttentionState.Dormant, Policy.Derive(Idea(lastActivity: Now.AddDays(-30)), Now));

    [Fact]
    public void Past_threshold_is_dormant() =>
        Assert.Equal(AttentionState.Dormant, Policy.Derive(Idea(lastActivity: Now.AddDays(-31)), Now));

    [Fact]
    public void Valid_override_beats_dormancy()
    {
        var over = new AttentionOverride(AttentionState.Active, Now.AddDays(1));
        Assert.Equal(AttentionState.Active, Policy.Derive(Idea(lastActivity: Now.AddDays(-90), over: over), Now));
    }

    [Fact]
    public void Expired_override_is_ignored()
    {
        var over = new AttentionOverride(AttentionState.Active, Now.AddDays(-1));
        Assert.Equal(AttentionState.Dormant, Policy.Derive(Idea(lastActivity: Now.AddDays(-90), over: over), Now));
    }
}
