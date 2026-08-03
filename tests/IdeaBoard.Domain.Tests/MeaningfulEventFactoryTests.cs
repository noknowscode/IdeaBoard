using IdeaBoard.Domain;
using IdeaBoard.Domain.Entities;
using IdeaBoard.Domain.Events;
using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Domain.Tests;

file sealed class FixedClock(DateTimeOffset now) : IClock
{
    public DateTimeOffset UtcNow => now;
}

file sealed class SequentialIds : IIdGenerator
{
    private int _n;
    public Guid NewGuid() => new(_n++, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
}

public class MeaningfulEventFactoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 3, 9, 0, 0, TimeSpan.Zero);
    private readonly MeaningfulEventFactory _factory = new(new FixedClock(Now), new SequentialIds());
    private readonly IdeaNode _idea = IdeaNode.CreateRoot(IdeaId.New(), "Test idea", "", Now);
    private readonly OperationId _op = OperationId.New();

    [Theory]
    [InlineData(IdeaStage.Captured, IdeaStage.Exploring, "Moved to Exploring", IdeaEventKind.StageChanged)]
    [InlineData(IdeaStage.Building, IdeaStage.Shaping, "Returned to Shaping", IdeaEventKind.StageChanged)]
    [InlineData(IdeaStage.Exploring, IdeaStage.Paused, "Paused", IdeaEventKind.Paused)]
    [InlineData(IdeaStage.Paused, IdeaStage.Prototyping, "Resumed in Prototyping", IdeaEventKind.Resumed)]
    [InlineData(IdeaStage.Building, IdeaStage.Completed, "Completed", IdeaEventKind.Completed)]
    [InlineData(IdeaStage.Completed, IdeaStage.Building, "Reopened in Building", IdeaEventKind.Reopened)]
    public void Stage_change_language_comes_from_old_and_new_state(IdeaStage from, IdeaStage to, string expectedTitle, IdeaEventKind expectedKind)
    {
        var evt = _factory.StageChanged(_idea, _idea.Id, from, to, null, _op);
        Assert.Equal(expectedTitle, evt.Title);
        Assert.Equal(expectedKind, evt.Kind);
        Assert.Equal(_op, evt.OperationId);
        Assert.Equal(Now, evt.OccurredAt);
    }

    [Fact]
    public void Pausing_records_previous_active_stage_for_resume_suggestion()
    {
        var evt = _factory.StageChanged(_idea, _idea.Id, IdeaStage.Prototyping, IdeaStage.Paused, null, _op);
        Assert.Equal(IdeaStage.Prototyping, evt.Payload.PreviousActiveStage);
    }

    [Fact]
    public void Branch_events_cross_reference_both_ideas()
    {
        var branch = IdeaNode.CreateBranch(IdeaId.New(), "New direction", "", "", "", Now);
        var onSource = _factory.BranchCreated(_idea, _idea.Id, branch, _op);
        var onBranch = _factory.BranchStarted(branch, _idea.Id, _idea, "try the other approach", _op);

        Assert.Equal(branch.Id, onSource.Payload.RelatedIdeaId);
        Assert.Equal(_idea.Id, onBranch.Payload.RelatedIdeaId);
        Assert.Equal(onSource.OperationId, onBranch.OperationId);
    }
}
