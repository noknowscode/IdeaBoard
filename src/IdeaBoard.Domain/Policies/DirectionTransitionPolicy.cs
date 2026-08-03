namespace IdeaBoard.Domain.Policies;

/// <summary>Direction-state transition table from 05_STATE_AND_TRANSITION_MATRIX §5. All transitions between distinct states are allowed; rationale is always optional.</summary>
public static class DirectionTransitionPolicy
{
    public static TransitionVerdict Evaluate(DirectionState from, DirectionState to)
    {
        if (from == to)
        {
            return TransitionVerdict.NoOp;
        }

        // Leaving Rejected is a reconsideration and carries a reconsideration event.
        return from == DirectionState.Rejected
            ? TransitionVerdict.AllowedWithMetadata
            : TransitionVerdict.Allowed;
    }
}
