using IdeaBoard.Application.Ports;
using IdeaBoard.Application.Services;
using IdeaBoard.Domain;
using IdeaBoard.Domain.Entities;
using IdeaBoard.Domain.Policies;
using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.App.Presentation;

/// <summary>Builds immutable view projections from the shared repository state. One source of truth for Board, Focus, Map, and Timeline.</summary>
public sealed class ProjectionService(
    IIdeaRepository repository,
    AttentionPolicy attentionPolicy,
    GraphLayoutService layoutService,
    IClock clock)
{
    private static readonly string[] AccentKeys = ["Blue", "Rust", "Sage", "Sun"];

    // Stage spectrum: a colour per lifecycle stage, used only for the dot under each lane rule.
    private static readonly (IdeaStage Stage, string Title, string Meaning, string AccentKey)[] LaneDefinitions =
    [
        (IdeaStage.Captured, "Captured", "Thoughts land here before they are shaped.", "Neutral"),
        (IdeaStage.Exploring, "Exploring", "Gathering possibilities, references, and questions.", "Blue"),
        (IdeaStage.Shaping, "Shaping", "The intended outcome is becoming clear.", "Rust"),
        (IdeaStage.Prototyping, "Prototyping", "A testable representation is being made.", "Sun"),
        (IdeaStage.Building, "Building", "The chosen direction is becoming real.", "Sage"),
        (IdeaStage.Paused, "Paused", "Intentionally on hold, still worth preserving.", "Neutral"),
        (IdeaStage.Completed, "Completed", "Reached a deliberate conclusion.", "Ink"),
    ];

    private static string AccentFor(IdeaId rootId) =>
        AccentKeys[(int)(((uint)rootId.Value.GetHashCode()) % AccentKeys.Length)];

    private string RelativeLabel(DateTimeOffset utc)
    {
        var local = utc.ToLocalTime();
        var today = clock.UtcNow.ToLocalTime().Date;
        var days = (today - local.Date).Days;
        return days switch
        {
            <= 0 => $"today {local:HH:mm}",
            1 => "yesterday",
            < 7 => $"{days} days ago",
            _ => local.ToString("d MMM yyyy"),
        };
    }

    private static string Glyph(IdeaEventKind kind) => kind switch
    {
        IdeaEventKind.Captured => "✶",
        IdeaEventKind.StageChanged => "→",
        IdeaEventKind.Paused => "⏸",
        IdeaEventKind.Resumed => "▶",
        IdeaEventKind.Completed => "✓",
        IdeaEventKind.Reopened => "↩",
        IdeaEventKind.BranchCreated or IdeaEventKind.BranchStarted => "⑂",
        IdeaEventKind.DirectionChanged => "◇",
        IdeaEventKind.CombinedInto or IdeaEventKind.CombineReceived => "⇉",
        IdeaEventKind.CombineRemoved => "⇸",
        IdeaEventKind.ProgressRecorded => "●",
        IdeaEventKind.DecisionRecorded => "◆",
        IdeaEventKind.OutcomeChanged => "☉",
        IdeaEventKind.ReferenceAdded or IdeaEventKind.ReferenceRemoved => "🔗",
        IdeaEventKind.Archived or IdeaEventKind.Restored => "▤",
        _ => "•",
    };

    private async Task<(IReadOnlyList<IdeaNode> Ideas, IReadOnlyList<IdeaRelation> Relations, ProjectGraph Graph)> LoadWorldAsync(CancellationToken ct)
    {
        var ideas = await repository.GetAllIdeasAsync(includeArchived: false, ct);
        var relations = await repository.GetAllRelationsAsync(ct);
        return (ideas, relations, new ProjectGraph(relations));
    }

    // ---------- Board ----------

    public async Task<BoardSnapshot> BuildBoardAsync(IReadOnlySet<AttentionState> filters, string search, CancellationToken ct)
    {
        var (ideas, _, graph) = await LoadWorldAsync(ct);
        var now = clock.UtcNow;
        var childCounts = ideas.ToDictionary(i => i.Id, i => graph.ChildrenOf(i.Id).Count);

        bool MatchesSearch(IdeaNode i) =>
            string.IsNullOrWhiteSpace(search)
            || i.Title.Contains(search, StringComparison.OrdinalIgnoreCase)
            || i.Summary.Contains(search, StringComparison.OrdinalIgnoreCase)
            || i.NextStep.Contains(search, StringComparison.OrdinalIgnoreCase)
            || i.LastWorkedOn.Contains(search, StringComparison.OrdinalIgnoreCase)
            || i.LastDecision.Contains(search, StringComparison.OrdinalIgnoreCase);

        var visible = new List<(IdeaNode Idea, AttentionState Attention)>();
        foreach (var idea in ideas)
        {
            if (attentionPolicy.Derive(idea, now) is not { } attention)
            {
                continue;
            }
            if (!filters.Contains(attention) || !MatchesSearch(idea))
            {
                continue;
            }
            visible.Add((idea, attention));
        }

        var lanes = LaneDefinitions.Select(def =>
        {
            var cards = visible
                .Where(v => v.Idea.Stage == def.Stage)
                .OrderByDescending(v => v.Idea.LastMeaningfulActivityAt)
                .ThenBy(v => v.Idea.CreatedAt)
                .Select(v => BuildCard(v.Idea, v.Attention, graph, childCounts))
                .ToList();
            return new BoardLane(def.Stage, def.Title, def.Meaning,
                cards.Count == 0 ? "" : cards.Count.ToString(), def.AccentKey, cards, cards.Count == 0);
        }).ToList();

        var allFilters = filters.Count == 4 && string.IsNullOrWhiteSpace(search);
        var summary = allFilters ? "" : "Showing " + string.Join(" + ", filters.OrderBy(f => (int)f).Select(f => f.ToString()));
        return new BoardSnapshot(
            lanes,
            visible.Count,
            ideas.Count,
            IsFirstRun: ideas.Count == 0,
            IsFilteredEmpty: ideas.Count > 0 && visible.Count == 0,
            summary);
    }

    private BoardCard BuildCard(IdeaNode idea, AttentionState attention, ProjectGraph graph, IReadOnlyDictionary<IdeaId, int> childCounts)
    {
        var isRoot = graph.IsRoot(idea.Id);
        var branchCount = childCounts.TryGetValue(idea.Id, out var c) ? c : 0;

        // Rejected is a standing, not an attention state — it takes the eyebrow when it applies.
        var eyebrow = idea.Direction == DirectionState.Rejected
            ? "REJECTED"
            : attention.ToString().ToUpperInvariant();

        // The continuity cue falls back to the last work when no next step is recorded.
        var next = idea.NextStep.Length > 0 ? idea.NextStep
            : idea.LastWorkedOn.Length > 0 ? idea.LastWorkedOn
            : "";

        var lineage = branchCount > 0
            ? branchCount == 1 ? "1 branch" : $"{branchCount} branches"
            : isRoot ? "Original idea" : "Branched idea";

        return new BoardCard(
            idea.Id.Value,
            idea.Title,
            idea.Summary,
            HasSummary: idea.Summary.Length > 0,
            eyebrow,
            next,
            HasNext: next.Length > 0,
            idea.Stage.ToString(),
            attention.ToString(),
            idea.Direction.ToString(),
            ShowDirection: !isRoot && idea.Direction != DirectionState.Active,
            RelativeLabel(idea.UpdatedAt),
            lineage,
            HasBranches: branchCount > 0,
            AccentFor(graph.ResolveRoot(idea.Id)),
            isRoot,
            idea.Revision);
    }

    // ---------- Focus ----------

    public async Task<FocusDetail?> BuildFocusAsync(Guid? focusedId, CancellationToken ct)
    {
        if (focusedId is not { } id)
        {
            return null;
        }
        var ideaId = new IdeaId(id);
        var idea = await repository.GetIdeaAsync(ideaId, ct);
        if (idea is null)
        {
            return null;
        }

        var (ideas, relations, graph) = await LoadWorldAsync(ct);
        var titles = ideas.ToDictionary(i => i.Id, i => i.Title);
        var now = clock.UtcNow;

        var rootId = graph.ResolveRoot(ideaId);
        var path = graph.PathFromRoot(ideaId);
        var breadcrumb = string.Join(" › ", path.Select(p => titles.TryGetValue(p, out var t) ? t : "…"));

        var parentId = graph.ParentOf(ideaId);
        var branches = graph.ChildrenOf(ideaId)
            .Where(titles.ContainsKey)
            .Select(c =>
            {
                var child = ideas.First(i => i.Id == c);
                return new LineageLink(c.Value, child.Title, $"{child.Direction} · {child.Stage}");
            })
            .ToList();
        var combines = relations
            .Where(r => r.Kind == RelationKind.CombinedInto && (r.FromIdeaId == ideaId || r.ToIdeaId == ideaId))
            .Select(r =>
            {
                var otherId = r.FromIdeaId == ideaId ? r.ToIdeaId : r.FromIdeaId;
                var direction = r.FromIdeaId == ideaId ? "combined into" : "received from";
                return new LineageLink(otherId.Value, titles.TryGetValue(otherId, out var t) ? t : "…", direction);
            })
            .ToList();

        var events = await repository.GetEventsForIdeaAsync(ideaId, 30, ct);
        var history = events
            .Select(e => new HistoryItem(e.Id.Value, RelativeLabel(e.OccurredAt), e.Title, e.Detail ?? "", e.Detail is { Length: > 0 }, Glyph(e.Kind)))
            .ToList();

        var references = (await repository.GetReferencesAsync(ideaId, ct))
            .Select(r => new ReferenceItem(
                r.Id.Value,
                r.DisplayName,
                r.Kind == ReferenceKind.Url ? (r.Url?.Host ?? "link") : (r.ExternalPath ?? r.ManagedRelativePath ?? ""),
                r.Url?.ToString() ?? "",
                r.Kind == ReferenceKind.Url))
            .ToList();

        var attention = attentionPolicy.Derive(idea, now);
        var isRoot = graph.IsRoot(ideaId);
        return new FocusDetail(
            idea.Id.Value,
            idea.Title,
            idea.Summary,
            idea.IntendedOutcome,
            idea.LastWorkedOn,
            idea.LastDecision,
            idea.NextStep,
            idea.Stage,
            idea.Stage.ToString(),
            idea.Direction.ToString(),
            ShowDirection: !isRoot,
            attention?.ToString() ?? "",
            ShowAttention: attention is AttentionState.Dormant,
            breadcrumb,
            RelativeLabel(idea.UpdatedAt),
            idea.Revision,
            isRoot,
            rootId.Value,
            HasParent: parentId is not null,
            parentId?.Value ?? Guid.Empty,
            parentId is { } p && titles.TryGetValue(p, out var pt) ? pt : "",
            branches,
            combines,
            history,
            references);
    }

    // ---------- Map ----------

    public async Task<MapSnapshot> BuildMapAsync(Guid? selectedRootId, CancellationToken ct)
    {
        var (ideas, relations, graph) = await LoadWorldAsync(ct);
        var byId = ideas.ToDictionary(i => i.Id);
        var allRoots = ideas.Where(i => graph.IsRoot(i.Id)).Select(i => i.Id).ToList();

        List<IdeaId> roots;
        string context;
        if (selectedRootId is { } sel && byId.ContainsKey(new IdeaId(sel)))
        {
            roots = [new IdeaId(sel)];
            context = $"Project: {byId[new IdeaId(sel)].Title}";
        }
        else
        {
            roots = allRoots;
            context = allRoots.Count == 0 ? "" : $"All projects · {allRoots.Count}";
        }

        var familyIds = roots.SelectMany(graph.Family).ToHashSet();
        var createdAt = ideas.ToDictionary(i => i.Id, i => i.CreatedAt);
        var combinesInScope = relations
            .Where(r => r.Kind == RelationKind.CombinedInto && familyIds.Contains(r.FromIdeaId) && familyIds.Contains(r.ToIdeaId))
            .ToList();

        var layout = layoutService.Layout(graph, roots, createdAt, combinesInScope);

        var nodes = layout.Nodes
            .Where(n => byId.ContainsKey(n.Id))
            .Select(n =>
            {
                var idea = byId[n.Id];
                var isRoot = graph.IsRoot(n.Id);
                var parent = graph.ParentOf(n.Id);
                var description =
                    $"{idea.Title}. {(isRoot ? "Project root" : "Branch")}. {idea.Stage}." +
                    (isRoot ? "" : $" {idea.Direction}.") +
                    (parent is { } p && byId.TryGetValue(p, out var pi) ? $" Branched from {pi.Title}." : "") +
                    $" {graph.ChildrenOf(n.Id).Count} branches.";
                // The chip states standing: lifecycle first when it overrides, otherwise direction.
                var standing = idea.Stage switch
                {
                    IdeaStage.Paused => "Paused",
                    IdeaStage.Completed => "Completed",
                    _ => isRoot ? "Active" : idea.Direction.ToString(),
                };
                return new MapNodeItem(
                    n.Id.Value, parent?.Value ?? Guid.Empty, idea.Title,
                    idea.Summary, idea.Summary.Length > 0,
                    idea.Stage.ToString().ToUpperInvariant(), standing,
                    idea.Stage.ToString(), idea.Direction.ToString(),
                    ShowDirection: !isRoot, idea.Direction, isRoot,
                    n.X, n.Y, n.Width, n.Height,
                    AccentFor(graph.ResolveRoot(n.Id)),
                    description);
            })
            .ToList();

        var rejected = ideas.Where(i => i.Direction == DirectionState.Rejected).Select(i => i.Id.Value).ToHashSet();
        var edges = layout.Edges
            .Select(e => new MapEdgeItem(e.X1, e.Y1, e.X2, e.Y2,
                e.Kind == RelationKind.CombinedInto,
                rejected.Contains(e.ToId.Value)))
            .ToList();

        var lineage = new List<LineageLink>();
        foreach (var root in roots)
        {
            foreach (var member in graph.Family(root))
            {
                if (byId.TryGetValue(member, out var idea))
                {
                    var depth = graph.DepthOf(member);
                    var indent = string.Concat(Enumerable.Repeat("· ", depth));
                    lineage.Add(new LineageLink(member.Value, indent + idea.Title, $"{idea.Stage}" + (graph.IsRoot(member) ? " · root" : $" · {idea.Direction}")));
                }
            }
        }

        return new MapSnapshot(nodes, edges, lineage, layout.Width, layout.Height, ideas.Count > 0, context);
    }

    // ---------- Timeline ----------

    public async Task<TimelineSnapshot> BuildTimelineAsync(Guid? selectedRootId, IReadOnlyCollection<IdeaEventKind>? kinds, int take, CancellationToken ct)
    {
        var (ideas, _, graph) = await LoadWorldAsync(ct);
        var titles = ideas.ToDictionary(i => i.Id, i => i.Title);

        var query = new EventQuery(
            selectedRootId is { } sel ? new IdeaId(sel) : null,
            kinds,
            null,
            take + 1);
        var events = await repository.GetEventsAsync(query, ct);
        var hasMore = events.Count > take;
        var page = events.Take(take).ToList();

        var rows = new List<TimelineRow>();
        string? currentHeader = null;
        foreach (var evt in page)
        {
            var local = evt.OccurredAt.ToLocalTime();
            var header = local.Date == clock.UtcNow.ToLocalTime().Date ? $"Today · {local:d MMMM yyyy}" : local.ToString("d MMMM yyyy");
            if (header != currentHeader)
            {
                currentHeader = header;
                rows.Add(new TimelineRow(true, header, Guid.Empty, Guid.Empty, "", "", "", "", false, "", "", false));
            }

            var path = graph.PathFromRoot(evt.IdeaId);
            var branchPath = path.Count > 1
                ? string.Join(" › ", path.Take(path.Count - 1).Select(p => titles.TryGetValue(p, out var t) ? t : "…"))
                : "";
            rows.Add(new TimelineRow(
                false, "",
                evt.Id.Value,
                evt.IdeaId.Value,
                local.ToString("HH:mm"),
                titles.TryGetValue(evt.IdeaId, out var title) ? title : "(removed idea)",
                evt.Title,
                evt.Detail ?? "",
                evt.Detail is { Length: > 0 },
                Glyph(evt.Kind),
                branchPath,
                branchPath.Length > 0));
        }

        var context = selectedRootId is { } s && titles.TryGetValue(new IdeaId(s), out var st)
            ? $"Project: {st}"
            : "All projects";
        return new TimelineSnapshot(rows, hasMore, $"{page.Count} events", page.Count == 0, context);
    }

    // ---------- Palette search ----------

    public async Task<IReadOnlyList<LineageLink>> SearchAsync(string text, int take, CancellationToken ct)
    {
        var (ideas, _, graph) = await LoadWorldAsync(ct);
        var results = await repository.SearchIdeasAsync(text, take, ct);
        return results
            .Select(i =>
            {
                var path = graph.PathFromRoot(i.Id);
                var titles = ideas.ToDictionary(x => x.Id, x => x.Title);
                var branchPath = path.Count > 1
                    ? string.Join(" › ", path.Take(path.Count - 1).Select(p => titles.TryGetValue(p, out var t) ? t : "…"))
                    : "root";
                return new LineageLink(i.Id.Value, i.Title, $"{i.Stage} · {branchPath}");
            })
            .ToList();
    }

    // ---------- Combine destinations ----------

    /// <summary>Valid combine destinations: same project family, excluding the source (matrix §8).</summary>
    public async Task<IReadOnlyList<LineageLink>> BuildCombineTargetsAsync(Guid sourceId, CancellationToken ct)
    {
        var (ideas, relations, graph) = await LoadWorldAsync(ct);
        var source = new IdeaId(sourceId);
        var root = graph.ResolveRoot(source);
        var existing = relations
            .Where(r => r.Kind == RelationKind.CombinedInto && r.FromIdeaId == source)
            .Select(r => r.ToIdeaId)
            .ToHashSet();
        return graph.Family(root)
            .Where(id => id != source && !existing.Contains(id))
            .Select(id => ideas.FirstOrDefault(i => i.Id == id))
            .Where(i => i is not null)
            .Select(i => new LineageLink(i!.Id.Value, i.Title, $"{i.Stage}" + (graph.IsRoot(i.Id) ? " · root" : $" · {i.Direction}")))
            .ToList();
    }

    // ---------- Shell ----------

    /// <summary>
    /// One pass over the world for everything the shell chrome needs. The resume line names the idea
    /// with the most recent meaningful activity and its next step, so the hero states where work stopped.
    /// </summary>
    public async Task<ShellSnapshot> BuildShellAsync(CancellationToken ct)
    {
        var (ideas, _, graph) = await LoadWorldAsync(ct);

        var projects = new List<ProjectChoice> { new(Guid.Empty, true, "All projects") };
        foreach (var root in ideas.Where(i => graph.IsRoot(i.Id)).OrderBy(i => i.CreatedAt))
        {
            var branchCount = graph.Family(root.Id).Count - 1;
            projects.Add(new ProjectChoice(root.Id.Value, false,
                branchCount == 0 ? root.Title : $"{root.Title} ({branchCount} branches)"));
        }

        if (ideas.Count == 0)
        {
            return new ShellSnapshot(projects,
                "Nothing captured yet.",
                "Start with the half-formed one. It does not have to make sense yet.",
                HasIdeas: false);
        }

        // Prefer something still in motion; fall back to the newest touch when everything is finished.
        var resume =
            ideas.Where(i => i.Stage is not (IdeaStage.Completed or IdeaStage.Paused))
                 .OrderByDescending(i => i.LastMeaningfulActivityAt)
                 .ThenByDescending(i => i.UpdatedAt)
                 .FirstOrDefault()
            ?? ideas.OrderByDescending(i => i.UpdatedAt).First();

        // The headline is the work itself. Naming the idea beats any standing phrase about resuming.
        var context = $"{resume.Stage} · {RelativeLabel(resume.LastMeaningfulActivityAt)}";
        var detail = resume.NextStep.Length > 0
            ? $"{context}\nNext: {resume.NextStep}"
            : resume.LastWorkedOn.Length > 0
                ? $"{context}\nLast: {resume.LastWorkedOn}"
                : $"{context}\nNo next step recorded yet. Open it to write one.";

        return new ShellSnapshot(projects, resume.Title, detail, HasIdeas: true);
    }

    // ---------- Projects ----------

    public async Task<IReadOnlyList<ProjectChoice>> BuildProjectsAsync(CancellationToken ct)
    {
        var (ideas, _, graph) = await LoadWorldAsync(ct);
        var list = new List<ProjectChoice> { new(Guid.Empty, true, "All projects") };
        foreach (var root in ideas.Where(i => graph.IsRoot(i.Id)).OrderBy(i => i.CreatedAt))
        {
            var branchCount = graph.Family(root.Id).Count - 1;
            list.Add(new ProjectChoice(root.Id.Value, false,
                branchCount == 0 ? root.Title : $"{root.Title} ({branchCount} branches)"));
        }
        return list;
    }
}
