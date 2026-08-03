using IdeaBoard.Domain;
using IdeaBoard.Domain.Policies;

namespace IdeaBoard.Domain.Tests;

public class DirectionTransitionPolicyTests
{
    [Theory]
    [InlineData(DirectionState.Candidate, DirectionState.Candidate, TransitionVerdict.NoOp)]
    [InlineData(DirectionState.Candidate, DirectionState.Active, TransitionVerdict.Allowed)]
    [InlineData(DirectionState.Candidate, DirectionState.Rejected, TransitionVerdict.Allowed)]
    [InlineData(DirectionState.Active, DirectionState.Candidate, TransitionVerdict.Allowed)]
    [InlineData(DirectionState.Active, DirectionState.Active, TransitionVerdict.NoOp)]
    [InlineData(DirectionState.Active, DirectionState.Rejected, TransitionVerdict.Allowed)]
    [InlineData(DirectionState.Rejected, DirectionState.Candidate, TransitionVerdict.AllowedWithMetadata)]
    [InlineData(DirectionState.Rejected, DirectionState.Active, TransitionVerdict.AllowedWithMetadata)]
    [InlineData(DirectionState.Rejected, DirectionState.Rejected, TransitionVerdict.NoOp)]
    public void Evaluate_matches_direction_matrix(DirectionState from, DirectionState to, TransitionVerdict expected) =>
        Assert.Equal(expected, DirectionTransitionPolicy.Evaluate(from, to));
}
