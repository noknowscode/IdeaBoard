namespace IdeaBoard.Domain.Policies;

/// <summary>
/// Canonical implementation of the lifecycle transition table in 05_STATE_AND_TRANSITION_MATRIX §4.
/// Every entry point (drag, stage picker, keyboard, command palette) must route through this policy.
/// </summary>
public static class LifecycleTransitionPolicy
{
    private static readonly IdeaStage[] ActiveOrder =
    [
        IdeaStage.Captured, IdeaStage.Exploring, IdeaStage.Shaping, IdeaStage.Prototyping, IdeaStage.Building
    ];

    public static TransitionVerdict Evaluate(IdeaStage from, IdeaStage to)
    {
        if (from == to)
        {
            return TransitionVerdict.NoOp;
        }

        // Entering Paused or Completed always carries metadata (previous active stage, optional rationale).
        if (to is IdeaStage.Paused or IdeaStage.Completed)
        {
            return TransitionVerdict.AllowedWithMetadata;
        }

        // Leaving Completed to any stage carries metadata (reopen).
        if (from == IdeaStage.Completed)
        {
            return TransitionVerdict.AllowedWithMetadata;
        }

        // Leaving Paused to any active stage is a plain resume.
        if (from == IdeaStage.Paused)
        {
            return TransitionVerdict.Allowed;
        }

        // Both stages are active working stages: discourage large forward jumps that skip deliberate steps.
        var fromIndex = Array.IndexOf(ActiveOrder, from);
        var toIndex = Array.IndexOf(ActiveOrder, to);
        return (from, to) switch
        {
            (IdeaStage.Captured, not IdeaStage.Exploring) => TransitionVerdict.DiscouragedButAllowed,
            (IdeaStage.Exploring, IdeaStage.Building) => TransitionVerdict.DiscouragedButAllowed,
            _ when toIndex >= 0 && fromIndex >= 0 => TransitionVerdict.Allowed,
            _ => TransitionVerdict.Allowed,
        };
    }

    /// <summary>True when the transition moves backward among the active working stages ("Returned to X").</summary>
    public static bool IsReturn(IdeaStage from, IdeaStage to)
    {
        var fromIndex = Array.IndexOf(ActiveOrder, from);
        var toIndex = Array.IndexOf(ActiveOrder, to);
        return fromIndex >= 0 && toIndex >= 0 && toIndex < fromIndex;
    }

    public static bool IsActiveWorkingStage(IdeaStage stage) => Array.IndexOf(ActiveOrder, stage) >= 0;
}
