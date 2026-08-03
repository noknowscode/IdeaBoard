using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Domain.Entities;

/// <summary>An explicit attention override; step 3 of the attention derivation policy. Deferred from the first-release UI but part of the model.</summary>
public sealed record AttentionOverride(AttentionState State, DateTimeOffset? ExpiresAt)
{
    public bool IsValidAt(DateTimeOffset now) => ExpiresAt is null || ExpiresAt > now;
}

public sealed record IdeaNode(
    IdeaId Id,
    string Title,
    string Summary,
    IdeaStage Stage,
    DirectionState Direction,
    AttentionOverride? AttentionOverride,
    string IntendedOutcome,
    string LastWorkedOn,
    string LastDecision,
    string NextStep,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset LastMeaningfulActivityAt,
    long Revision,
    bool IsArchived,
    /// <summary>Stage the idea was in before entering Paused or Completed; suggested resume/reopen target.</summary>
    IdeaStage? PreviousActiveStage)
{
    public const int MaxTitleLength = 200;
    public const int MaxLongTextLength = 20_000;

    public static IdeaNode CreateRoot(IdeaId id, string title, string summary, DateTimeOffset now) =>
        new(
            id,
            ValidateTitle(title),
            summary ?? string.Empty,
            IdeaStage.Captured,
            DirectionState.Active,
            AttentionOverride: null,
            IntendedOutcome: string.Empty,
            LastWorkedOn: string.Empty,
            LastDecision: string.Empty,
            NextStep: string.Empty,
            CreatedAt: now,
            UpdatedAt: now,
            LastMeaningfulActivityAt: now,
            Revision: 1,
            IsArchived: false,
            PreviousActiveStage: null);

    public static IdeaNode CreateBranch(IdeaId id, string title, string summary, string intendedOutcome, string nextStep, DateTimeOffset now, DirectionState direction = DirectionState.Candidate) =>
        CreateRoot(id, title, summary, now) with
        {
            Stage = IdeaStage.Exploring,
            Direction = direction,
            IntendedOutcome = intendedOutcome ?? string.Empty,
            NextStep = nextStep ?? string.Empty,
        };

    public static string ValidateTitle(string title)
    {
        var trimmed = (title ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            throw new DomainRuleException("An idea needs a title.");
        }
        if (trimmed.Length > MaxTitleLength)
        {
            throw new DomainRuleException($"Titles are limited to {MaxTitleLength} characters.");
        }
        return trimmed;
    }
}

public sealed class DomainRuleException(string message) : Exception(message);
