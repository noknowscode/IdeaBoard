using IdeaBoard.Domain.Entities;

namespace IdeaBoard.Domain.Policies;

/// <summary>
/// Single derivation point for attention state (05_STATE_AND_TRANSITION_MATRIX §6).
/// Returns null for archived ideas: they are excluded from normal attention filtering.
/// </summary>
public sealed class AttentionPolicy(TimeSpan dormancyThreshold)
{
    public static readonly TimeSpan DefaultDormancyThreshold = TimeSpan.FromDays(30);

    public TimeSpan DormancyThreshold { get; } = dormancyThreshold;

    public AttentionPolicy() : this(DefaultDormancyThreshold)
    {
    }

    public AttentionState? Derive(IdeaNode idea, DateTimeOffset now)
    {
        if (idea.IsArchived)
        {
            return null;
        }
        if (idea.Stage == IdeaStage.Completed)
        {
            return AttentionState.Completed;
        }
        if (idea.Stage == IdeaStage.Paused)
        {
            return AttentionState.Paused;
        }
        if (idea.AttentionOverride is { } o && o.IsValidAt(now))
        {
            return o.State;
        }
        if (now - idea.LastMeaningfulActivityAt >= DormancyThreshold)
        {
            return AttentionState.Dormant;
        }
        return AttentionState.Active;
    }
}
