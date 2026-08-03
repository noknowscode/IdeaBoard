using IdeaBoard.Domain;

namespace IdeaBoard.App.Presentation;

// Immutable view projections. Views bind to these; they never reach into repositories (component inventory §13).

public sealed partial record BoardCard(
    Guid Id,
    string Title,
    string Summary,
    string ContinuityCue,
    string StageLabel,
    string AttentionLabel,
    bool ShowAttention,
    string DirectionLabel,
    bool ShowDirection,
    string UpdatedLabel,
    int BranchCount,
    bool HasBranches,
    string AccentKey,
    bool IsRoot,
    long Revision);

public sealed record BoardLane(
    IdeaStage Stage,
    string Title,
    string Meaning,
    string CountLabel,
    IReadOnlyList<BoardCard> Cards,
    bool IsEmpty);

public sealed record BoardSnapshot(
    IReadOnlyList<BoardLane> Lanes,
    int VisibleCount,
    int TotalCount,
    bool IsFirstRun,
    bool IsFilteredEmpty,
    string FilterSummary);

public sealed record HistoryItem(Guid EventId, string When, string Title, string Detail, bool HasDetail, string Glyph);

public sealed partial record LineageLink(Guid Id, string Title, string Meta);

public sealed partial record ReferenceItem(Guid Id, string DisplayName, string Meta, string Url, bool IsUrl);

public sealed partial record FocusDetail(
    Guid Id,
    string Title,
    string Summary,
    string IntendedOutcome,
    string LastWorkedOn,
    string LastDecision,
    string NextStep,
    IdeaStage Stage,
    string StageLabel,
    string DirectionLabel,
    bool ShowDirection,
    string AttentionLabel,
    bool ShowAttention,
    string Breadcrumb,
    string UpdatedLabel,
    long Revision,
    bool IsRoot,
    Guid RootId,
    bool HasParent,
    Guid ParentId,
    string ParentTitle,
    IReadOnlyList<LineageLink> Branches,
    IReadOnlyList<LineageLink> Combines,
    IReadOnlyList<HistoryItem> History,
    IReadOnlyList<ReferenceItem> References);

public sealed partial record MapNodeItem(
    Guid Id,
    Guid ParentId,
    string Title,
    string StageLabel,
    string DirectionLabel,
    bool ShowDirection,
    DirectionState Direction,
    bool IsRoot,
    double X,
    double Y,
    double Width,
    double Height,
    string AccentKey,
    string AccessibleDescription);

public sealed record MapEdgeItem(double X1, double Y1, double X2, double Y2, bool IsCombine, bool IsToRejected);

public sealed record MapSnapshot(
    IReadOnlyList<MapNodeItem> Nodes,
    IReadOnlyList<MapEdgeItem> Edges,
    IReadOnlyList<LineageLink> LineageList,
    double Width,
    double Height,
    bool HasProjects,
    string ContextLabel);

public sealed record TimelineRow(
    bool IsHeader,
    string HeaderLabel,
    Guid EventId,
    Guid IdeaId,
    string TimeLabel,
    string IdeaTitle,
    string EventTitle,
    string Detail,
    bool HasDetail,
    string Glyph,
    string BranchPath,
    bool HasBranchPath);

public sealed record TimelineSnapshot(
    IReadOnlyList<TimelineRow> Rows,
    bool HasMore,
    string CountLabel,
    bool IsEmpty,
    string ContextLabel);

public sealed record ProjectChoice(Guid RootId, bool IsAll, string Label)
{
    public override string ToString() => Label;
}
