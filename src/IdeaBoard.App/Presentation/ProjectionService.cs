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
        // One query for every card's preview; never a lookup per card.
        var previews = await repository.GetImagePreviewsAsync(ct);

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
                .Select(v => BuildCard(v.Idea, v.Attention, graph, childCounts, previews))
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

    private BoardCard BuildCard(
        IdeaNode idea,
        AttentionState attention,
        ProjectGraph graph,
        IReadOnlyDictionary<IdeaId, int> childCounts,
        IReadOnlyDictionary<IdeaId, IdeaReference> previews)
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

        // A preview only counts when the file is still there; a missing image must not break the card.
        var preview = previews.TryGetValue(idea.Id, out var reference)
                      && reference.ExternalPath is { Length: > 0 } path
                      && File.Exists(path)
            ? new Uri(path).AbsoluteUri
            : "";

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
            preview,
            HasPreview: preview.Length > 0,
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

        var (label, headline, detail) = BuildInsight(ideas, graph);
        return new ShellSnapshot(projects, label, headline, detail, ideas.Count > 0);
    }

    /// <summary>
    /// Picks the single most useful observation about the board right now, as a rule ladder in
    /// priority order — the first rule that matches wins. Every line is derived from committed
    /// state, so the hero can always be traced back to something the user actually did.
    ///
    /// Where several ideas satisfy the same rule, the one named rotates by day so the hero stays
    /// varied without ever hiding a more urgent observation behind a less urgent one.
    /// </summary>
    private (string Label, string Headline, string Detail) BuildInsight(
        IReadOnlyList<IdeaNode> ideas, ProjectGraph graph)
    {
        var now = clock.UtcNow;
        var rotation = now.ToLocalTime().DayOfYear;

        T Rotate<T>(IReadOnlyList<T> candidates) => candidates[rotation % candidates.Count];
        int DaysQuiet(IdeaNode i) => (int)(now - i.LastMeaningfulActivityAt).TotalDays;

        // 1 · Nothing to observe yet.
        if (ideas.Count == 0)
        {
            return ("FIRST IDEA",
                "Nothing captured yet.",
                "Start with the half-formed one. It does not have to make sense yet.");
        }

        var live = ideas.Where(i => i.Stage is not IdeaStage.Completed).ToList();

        // 2 · Everything reached a conclusion.
        if (live.Count == 0)
        {
            return ("ALL CLEAR",
                "Everything here is finished.",
                $"{ideas.Count} completed ideas, nothing waiting. Capture the next one when it arrives.");
        }

        // 3 · Dormancy is the product's core signal, so it outranks everything else.
        var dormant = live
            .Where(i => attentionPolicy.Derive(i, now) == AttentionState.Dormant)
            .OrderBy(i => i.LastMeaningfulActivityAt)
            .ToList();
        if (dormant.Count > 0)
        {
            var oldest = dormant[0];
            return dormant.Count == 1
                ? ("GONE QUIET",
                   $"{oldest.Title} has been quiet for {DaysQuiet(oldest)} days.",
                   $"It stopped in {oldest.Stage}. Open it to record where it left off, or pause it on purpose.")
                : ("GONE QUIET",
                   $"{dormant.Count} ideas have gone quiet.",
                   $"The longest is {oldest.Title}, untouched for {DaysQuiet(oldest)} days. Opening one and writing a next step is usually enough.");
        }

        // 4 · An idea with no next step is the hardest kind to come back to.
        var adrift = live
            .Where(i => i.Stage != IdeaStage.Paused && i.NextStep.Length == 0)
            .OrderByDescending(i => i.LastMeaningfulActivityAt)
            .ToList();
        if (adrift.Count > 0)
        {
            var target = Rotate(adrift);
            return ("NEEDS A NEXT STEP",
                $"{target.Title} has no next step.",
                $"{target.Stage} · {RelativeLabel(target.LastMeaningfulActivityAt)}. Write the smallest useful move while the context is still fresh.");
        }

        // 5 · A project where every branch is still a candidate has an unmade decision in it.
        var undecided = ideas
            .Where(i => graph.IsRoot(i.Id))
            .Select(root => (Root: root, Children: graph.ChildrenOf(root.Id)
                .Select(id => ideas.FirstOrDefault(x => x.Id == id))
                .Where(x => x is not null)
                .Select(x => x!)
                .ToList()))
            .Where(p => p.Children.Count >= 2
                        && p.Children.All(c => c.Direction == DirectionState.Candidate))
            .ToList();
        if (undecided.Count > 0)
        {
            var (root, children) = Rotate(undecided);
            return ("OPEN DECISION",
                $"{children.Count} directions are still candidates.",
                $"All of them sit under {root.Title}. Making one active makes the lineage easier to read.");
        }

        // 6 · Paused work is deliberate, but it should not be forgotten either.
        var paused = live.Where(i => i.Stage == IdeaStage.Paused).ToList();
        if (paused.Count > 0)
        {
            var target = Rotate(paused);
            var was = target.PreviousActiveStage is { } prev ? $"It was in {prev}." : "";
            return ("STILL PAUSED",
                $"{target.Title} has been paused since {RelativeLabel(target.LastMeaningfulActivityAt)}.",
                $"{was} Resume it, or leave it resting — both are decisions.".Trim());
        }

        // 7 · Healthy board: the guidance is simply the next move, stated as the action.
        var current = live
            .OrderByDescending(i => i.LastMeaningfulActivityAt)
            .ThenByDescending(i => i.UpdatedAt)
            .First();
        return ("NEXT MOVE",
            current.NextStep,
            $"{current.Title} · {current.Stage} · {RelativeLabel(current.LastMeaningfulActivityAt)}");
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
