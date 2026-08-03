namespace IdeaBoard.Domain;

public enum IdeaStage
{
    Captured,
    Exploring,
    Shaping,
    Prototyping,
    Building,
    Paused,
    Completed
}

public enum DirectionState
{
    Candidate,
    Active,
    Rejected
}

public enum AttentionState
{
    Active,
    Paused,
    Dormant,
    Completed
}

public enum RelationKind
{
    Branch,
    CombinedInto,
    Related
}

public enum IdeaEventKind
{
    Captured,
    StageChanged,
    Paused,
    Resumed,
    Completed,
    Reopened,
    BranchCreated,   // on the source idea
    BranchStarted,   // on the new branch
    DirectionChanged,
    CombinedInto,    // on the source idea
    CombineReceived, // on the destination idea
    CombineRemoved,
    ProgressRecorded,
    DecisionRecorded,
    OutcomeChanged,
    ReferenceAdded,
    ReferenceRemoved,
    Archived,
    Restored
}

public enum ReferenceKind
{
    Url,
    ExternalFile,
    ManagedFile
}

public enum ReferenceAvailability
{
    Available,
    Missing,
    Copying,
    CopyFailed,
    Unsupported
}

/// <summary>Verdict for a proposed lifecycle or direction transition, mirroring 05_STATE_AND_TRANSITION_MATRIX.</summary>
public enum TransitionVerdict
{
    NoOp,
    Allowed,
    AllowedWithMetadata,
    DiscouragedButAllowed
}
