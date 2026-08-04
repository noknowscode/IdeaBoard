using IdeaBoard.Application.Ports;
using IdeaBoard.Domain;
using IdeaBoard.Domain.Entities;
using IdeaBoard.Domain.Events;
using IdeaBoard.Domain.Policies;
using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Application.Commands;

public sealed record BranchOptions(
    string Title,
    string? Intent,
    bool CopySummary,
    bool CopyReferences,
    bool CopyIntendedOutcome,
    bool StartWithSourceNextStep,
    DirectionState Direction = DirectionState.Candidate);

public sealed record CombineOptions(
    string Rationale,
    bool CopyReferences,
    bool PauseSource,
    bool RejectSource);

public sealed record ContinuityEdit(
    string? Title = null,
    string? Summary = null,
    string? IntendedOutcome = null,
    string? LastWorkedOn = null,
    string? LastDecision = null,
    string? NextStep = null);

/// <summary>
/// Application command layer. Every mutation — drag, stage picker, keyboard, command palette —
/// routes through these handlers so behavior is identical regardless of input path (delivery principle 1).
/// </summary>
public sealed class IdeaCommandService(
    IIdeaRepository repository,
    MeaningfulEventFactory eventFactory,
    IDomainChangeNotifier notifier,
    UndoService undo,
    IClock clock,
    IIdGenerator ids)
{
    public UndoService Undo => undo;

    private static UndoEntry Entry(
        OperationId op,
        string description,
        IReadOnlyList<IdeaNode> before,
        IReadOnlyList<(IdeaId, long)> guards,
        IReadOnlyList<IdeaId>? createdIdeas = null,
        IReadOnlyList<RelationId>? createdRelations = null,
        IReadOnlyList<ReferenceId>? createdReferences = null,
        IReadOnlyList<IdeaReference>? restoreReferences = null) =>
        new(op, description, before, guards, createdIdeas ?? [], createdRelations ?? [], createdReferences ?? [], restoreReferences ?? []);

    private async Task<ProjectGraph> LoadGraphAsync(CancellationToken ct) =>
        new(await repository.GetAllRelationsAsync(ct));

    private async Task<IdeaNode> RequireIdeaAsync(IdeaId id, CancellationToken ct) =>
        await repository.GetIdeaAsync(id, ct) ?? throw new DomainRuleException("This idea is no longer available.");

    public async Task<IdeaNode> CaptureAsync(string title, string? seedNote, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var idea = IdeaNode.CreateRoot(new IdeaId(ids.NewGuid()), title, seedNote?.Trim() ?? string.Empty, now);
        var op = new OperationId(ids.NewGuid());
        var captureEvent = eventFactory.Captured(idea, idea.Id, op);
        await repository.InsertIdeaAsync(idea, captureEvent, ct);
        notifier.Publish(new DomainChange(DomainChangeKind.IdeaCaptured, [idea.Id], op));
        return idea;
    }

    public async Task<IdeaNode> ChangeStageAsync(IdeaId ideaId, IdeaStage newStage, string? rationale, CancellationToken ct = default)
    {
        var idea = await RequireIdeaAsync(ideaId, ct);
        var verdict = LifecycleTransitionPolicy.Evaluate(idea.Stage, newStage);
        if (verdict == TransitionVerdict.NoOp)
        {
            return idea; // no duplicate history for no-ops (matrix §4)
        }

        var now = clock.UtcNow;
        var op = new OperationId(ids.NewGuid());
        var graph = await LoadGraphAsync(ct);
        var rootId = graph.ResolveRoot(ideaId);

        var previousActive = LifecycleTransitionPolicy.IsActiveWorkingStage(idea.Stage)
            ? idea.Stage
            : idea.PreviousActiveStage;

        var updated = idea with
        {
            Stage = newStage,
            PreviousActiveStage = newStage is IdeaStage.Paused or IdeaStage.Completed ? previousActive : null,
            UpdatedAt = now,
            LastMeaningfulActivityAt = now,
            Revision = idea.Revision + 1,
        };
        var evt = eventFactory.StageChanged(idea, rootId, idea.Stage, newStage, rationale, op);
        await repository.UpdateIdeaAsync(updated, idea.Revision, [evt], ct);
        undo.Push(Entry(op, $"{evt.Title} — “{idea.Title}”", [idea], [(ideaId, updated.Revision)]));
        notifier.Publish(new DomainChange(DomainChangeKind.StageChanged, [ideaId], op));
        return updated;
    }

    /// <summary>Autosave path: updates text without creating history events or resetting the dormancy clock (matrix §10).</summary>
    public async Task<IdeaNode> EditContinuityAsync(IdeaId ideaId, ContinuityEdit edit, long expectedRevision, CancellationToken ct = default)
    {
        var idea = await RequireIdeaAsync(ideaId, ct);
        if (idea.Revision != expectedRevision)
        {
            throw new RevisionConflictException(ideaId, expectedRevision);
        }

        var updated = idea with
        {
            Title = edit.Title is null ? idea.Title : IdeaNode.ValidateTitle(edit.Title),
            Summary = edit.Summary ?? idea.Summary,
            IntendedOutcome = edit.IntendedOutcome ?? idea.IntendedOutcome,
            LastWorkedOn = edit.LastWorkedOn ?? idea.LastWorkedOn,
            LastDecision = edit.LastDecision ?? idea.LastDecision,
            NextStep = edit.NextStep ?? idea.NextStep,
            UpdatedAt = clock.UtcNow,
            Revision = idea.Revision + 1,
        };
        var op = new OperationId(ids.NewGuid());
        await repository.UpdateIdeaAsync(updated, expectedRevision, [], ct);
        undo.Push(Entry(op, $"Edited “{updated.Title}”", [idea], [(ideaId, updated.Revision)]));
        notifier.Publish(new DomainChange(DomainChangeKind.IdeaUpdated, [ideaId], op));
        return updated;
    }

    public async Task<IdeaNode> RecordProgressAsync(IdeaId ideaId, string whatChanged, string? learned, string? newNextStep, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(whatChanged))
        {
            throw new DomainRuleException("Describe what changed to record progress.");
        }
        var idea = await RequireIdeaAsync(ideaId, ct);
        var now = clock.UtcNow;
        var op = new OperationId(ids.NewGuid());
        var graph = await LoadGraphAsync(ct);
        var updated = idea with
        {
            LastWorkedOn = whatChanged.Trim(),
            NextStep = string.IsNullOrWhiteSpace(newNextStep) ? idea.NextStep : newNextStep!.Trim(),
            UpdatedAt = now,
            LastMeaningfulActivityAt = now,
            Revision = idea.Revision + 1,
        };
        var evt = eventFactory.ProgressRecorded(idea, graph.ResolveRoot(ideaId), whatChanged.Trim(), learned, op);
        await repository.UpdateIdeaAsync(updated, idea.Revision, [evt], ct);
        undo.Push(Entry(op, $"Recorded progress on “{idea.Title}”", [idea], [(ideaId, updated.Revision)]));
        notifier.Publish(new DomainChange(DomainChangeKind.IdeaUpdated, [ideaId], op));
        return updated;
    }

    public async Task<IdeaNode> RecordDecisionAsync(IdeaId ideaId, string decision, string? rationale, string? updatedOutcome, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(decision))
        {
            throw new DomainRuleException("Describe the decision to record it.");
        }
        var idea = await RequireIdeaAsync(ideaId, ct);
        var now = clock.UtcNow;
        var op = new OperationId(ids.NewGuid());
        var graph = await LoadGraphAsync(ct);
        var rootId = graph.ResolveRoot(ideaId);
        var updated = idea with
        {
            LastDecision = decision.Trim(),
            IntendedOutcome = string.IsNullOrWhiteSpace(updatedOutcome) ? idea.IntendedOutcome : updatedOutcome!.Trim(),
            UpdatedAt = now,
            LastMeaningfulActivityAt = now,
            Revision = idea.Revision + 1,
        };
        var events = new List<IdeaEvent> { eventFactory.DecisionRecorded(idea, rootId, decision.Trim(), rationale, op) };
        if (!string.IsNullOrWhiteSpace(updatedOutcome))
        {
            events.Add(eventFactory.OutcomeChanged(updated, rootId, op));
        }
        await repository.UpdateIdeaAsync(updated, idea.Revision, events, ct);
        undo.Push(Entry(op, $"Recorded decision on “{idea.Title}”", [idea], [(ideaId, updated.Revision)]));
        notifier.Publish(new DomainChange(DomainChangeKind.IdeaUpdated, [ideaId], op));
        return updated;
    }

    public async Task<IdeaNode> CreateBranchAsync(IdeaId sourceId, BranchOptions options, CancellationToken ct = default)
    {
        var source = await RequireIdeaAsync(sourceId, ct);
        if (source.IsArchived)
        {
            throw new DomainRuleException("Archived ideas cannot be branched. Restore the project first.");
        }

        var now = clock.UtcNow;
        var op = new OperationId(ids.NewGuid());
        var graph = await LoadGraphAsync(ct);
        var rootId = graph.ResolveRoot(sourceId);

        var branch = IdeaNode.CreateBranch(
            new IdeaId(ids.NewGuid()),
            options.Title,
            options.CopySummary ? source.Summary : string.Empty,
            options.CopyIntendedOutcome ? source.IntendedOutcome : string.Empty,
            options.StartWithSourceNextStep ? source.NextStep : string.Empty,
            now,
            options.Direction);

        if (graph.WouldCreateCycle(sourceId, branch.Id))
        {
            throw new DomainRuleException("This branch would create a cycle in the project lineage.");
        }

        var relation = new IdeaRelation(new RelationId(ids.NewGuid()), sourceId, branch.Id, RelationKind.Branch, now, options.Intent);
        var updatedSource = source with
        {
            UpdatedAt = now,
            LastMeaningfulActivityAt = now,
            Revision = source.Revision + 1,
        };
        var events = new List<IdeaEvent>
        {
            eventFactory.BranchCreated(source, rootId, branch, op),
            eventFactory.BranchStarted(branch, rootId, source, options.Intent, op),
        };
        await repository.InsertBranchAsync(branch, relation, updatedSource, source.Revision, events, ct);

        var copiedReferences = new List<ReferenceId>();
        if (options.CopyReferences)
        {
            foreach (var reference in await repository.GetReferencesAsync(sourceId, ct))
            {
                var copy = reference with { Id = new ReferenceId(ids.NewGuid()), IdeaId = branch.Id, AddedAt = now };
                var current = await RequireIdeaAsync(branch.Id, ct);
                await repository.InsertReferenceAsync(copy, current, current.Revision, null, ct);
                copiedReferences.Add(copy.Id);
            }
        }

        var branchAfter = await RequireIdeaAsync(branch.Id, ct);
        undo.Push(Entry(op, $"Created branch “{branch.Title}”", [source],
            [(sourceId, updatedSource.Revision), (branch.Id, branchAfter.Revision)],
            createdIdeas: [branch.Id], createdRelations: [relation.Id], createdReferences: copiedReferences));
        notifier.Publish(new DomainChange(DomainChangeKind.BranchCreated, [sourceId, branch.Id], op));
        return branch;
    }

    public async Task<IdeaNode> ChangeDirectionAsync(IdeaId ideaId, DirectionState newDirection, string? rationale, CancellationToken ct = default)
    {
        var idea = await RequireIdeaAsync(ideaId, ct);
        var verdict = DirectionTransitionPolicy.Evaluate(idea.Direction, newDirection);
        if (verdict == TransitionVerdict.NoOp)
        {
            return idea;
        }

        var now = clock.UtcNow;
        var op = new OperationId(ids.NewGuid());
        var graph = await LoadGraphAsync(ct);
        var updated = idea with
        {
            Direction = newDirection,
            UpdatedAt = now,
            LastMeaningfulActivityAt = now,
            Revision = idea.Revision + 1,
        };
        var evt = eventFactory.DirectionChanged(idea, graph.ResolveRoot(ideaId), idea.Direction, newDirection, rationale, op);
        await repository.UpdateIdeaAsync(updated, idea.Revision, [evt], ct);
        undo.Push(Entry(op, $"{evt.Title} — “{idea.Title}”", [idea], [(ideaId, updated.Revision)]));
        notifier.Publish(new DomainChange(DomainChangeKind.DirectionChanged, [ideaId], op));
        return updated;
    }

    public async Task CombineAsync(IdeaId sourceId, IdeaId destinationId, CombineOptions options, CancellationToken ct = default)
    {
        if (sourceId == destinationId)
        {
            throw new DomainRuleException("An idea cannot be combined into itself.");
        }
        if (string.IsNullOrWhiteSpace(options.Rationale))
        {
            throw new DomainRuleException("Describe what is being combined so the history stays meaningful.");
        }

        var source = await RequireIdeaAsync(sourceId, ct);
        var destination = await RequireIdeaAsync(destinationId, ct);
        var graph = await LoadGraphAsync(ct);
        var sourceRoot = graph.ResolveRoot(sourceId);
        if (sourceRoot != graph.ResolveRoot(destinationId))
        {
            throw new DomainRuleException("Combining across different projects is not supported in this release.");
        }

        var relations = await repository.GetAllRelationsAsync(ct);
        if (relations.Any(r => r.Kind == RelationKind.CombinedInto && r.FromIdeaId == sourceId && r.ToIdeaId == destinationId))
        {
            throw new DomainRuleException($"“{source.Title}” is already combined into “{destination.Title}”.");
        }

        var now = clock.UtcNow;
        var op = new OperationId(ids.NewGuid());
        var relation = new IdeaRelation(new RelationId(ids.NewGuid()), sourceId, destinationId, RelationKind.CombinedInto, now, options.Rationale.Trim());

        var updatedSource = source with
        {
            Stage = options.PauseSource ? IdeaStage.Paused : source.Stage,
            PreviousActiveStage = options.PauseSource && LifecycleTransitionPolicy.IsActiveWorkingStage(source.Stage) ? source.Stage : source.PreviousActiveStage,
            Direction = options.RejectSource ? DirectionState.Rejected : source.Direction,
            UpdatedAt = now,
            LastMeaningfulActivityAt = now,
            Revision = source.Revision + 1,
        };
        var updatedDestination = destination with
        {
            UpdatedAt = now,
            LastMeaningfulActivityAt = now,
            Revision = destination.Revision + 1,
        };

        var events = new List<IdeaEvent>
        {
            eventFactory.CombinedInto(source, sourceRoot, destination, options.Rationale.Trim(), op),
            eventFactory.CombineReceived(destination, sourceRoot, source, options.Rationale.Trim(), op),
        };
        if (options.PauseSource && source.Stage != IdeaStage.Paused)
        {
            events.Add(eventFactory.StageChanged(source, sourceRoot, source.Stage, IdeaStage.Paused, options.Rationale, op));
        }
        if (options.RejectSource && source.Direction != DirectionState.Rejected)
        {
            events.Add(eventFactory.DirectionChanged(source, sourceRoot, source.Direction, DirectionState.Rejected, options.Rationale, op));
        }

        await repository.InsertCombineAsync(relation, updatedSource, source.Revision, updatedDestination, destination.Revision, events, ct);

        var copiedReferences = new List<ReferenceId>();
        if (options.CopyReferences)
        {
            var now2 = clock.UtcNow;
            foreach (var reference in await repository.GetReferencesAsync(sourceId, ct))
            {
                var copy = reference with { Id = new ReferenceId(ids.NewGuid()), IdeaId = destinationId, AddedAt = now2 };
                var current = await RequireIdeaAsync(destinationId, ct);
                await repository.InsertReferenceAsync(copy, current, current.Revision, null, ct);
                copiedReferences.Add(copy.Id);
            }
        }

        var destinationAfter = await RequireIdeaAsync(destinationId, ct);
        undo.Push(Entry(op, $"Combined “{source.Title}” into “{destination.Title}”", [source, destination],
            [(sourceId, updatedSource.Revision), (destinationId, destinationAfter.Revision)],
            createdRelations: [relation.Id], createdReferences: copiedReferences));
        notifier.Publish(new DomainChange(DomainChangeKind.Combined, [sourceId, destinationId], op));
    }

    public async Task<IdeaReference> AddUrlReferenceAsync(IdeaId ideaId, string url, string? displayName, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri))
        {
            throw new DomainRuleException("That doesn't look like a valid link.");
        }
        var idea = await RequireIdeaAsync(ideaId, ct);
        var now = clock.UtcNow;
        var op = new OperationId(ids.NewGuid());
        var graph = await LoadGraphAsync(ct);
        var reference = new IdeaReference(
            new ReferenceId(ids.NewGuid()),
            ideaId,
            ReferenceKind.Url,
            string.IsNullOrWhiteSpace(displayName) ? uri.Host : displayName!.Trim(),
            uri,
            ManagedRelativePath: null,
            ExternalPath: null,
            MediaType: null,
            AddedAt: now,
            ReferenceAvailability.Available);
        var updated = idea with { UpdatedAt = now, Revision = idea.Revision + 1 };
        var evt = eventFactory.ReferenceAdded(idea, graph.ResolveRoot(ideaId), reference, op);
        await repository.InsertReferenceAsync(reference, updated, idea.Revision, evt, ct);
        undo.Push(Entry(op, $"Added link “{reference.DisplayName}”", [idea], [(ideaId, updated.Revision)],
            createdReferences: [reference.Id]));
        notifier.Publish(new DomainChange(DomainChangeKind.ReferenceChanged, [ideaId], op));
        return reference;
    }

    private static readonly Dictionary<string, string> ImageMediaTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".bmp"] = "image/bmp",
    };

    /// <summary>
    /// Links a file already on disk. The app never takes ownership of an external file and never
    /// deletes it; if it moves, the reference reports Missing (arch brief §5.4).
    /// </summary>
    public async Task<IdeaReference> AddFileReferenceAsync(IdeaId ideaId, string path, string? displayName, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            throw new DomainRuleException("That file could not be found.");
        }

        var idea = await RequireIdeaAsync(ideaId, ct);
        var now = clock.UtcNow;
        var op = new OperationId(ids.NewGuid());
        var graph = await LoadGraphAsync(ct);
        var extension = Path.GetExtension(path);
        ImageMediaTypes.TryGetValue(extension, out var mediaType);

        var reference = new IdeaReference(
            new ReferenceId(ids.NewGuid()),
            ideaId,
            ReferenceKind.ExternalFile,
            string.IsNullOrWhiteSpace(displayName) ? Path.GetFileName(path) : displayName!.Trim(),
            Url: null,
            ManagedRelativePath: null,
            ExternalPath: path,
            mediaType,
            now,
            ReferenceAvailability.Available);

        var updated = idea with { UpdatedAt = now, LastMeaningfulActivityAt = now, Revision = idea.Revision + 1 };
        var evt = eventFactory.ReferenceAdded(idea, graph.ResolveRoot(ideaId), reference, op);
        await repository.InsertReferenceAsync(reference, updated, idea.Revision, evt, ct);
        undo.Push(Entry(op, $"Added “{reference.DisplayName}”", [idea], [(ideaId, updated.Revision)],
            createdReferences: [reference.Id]));
        notifier.Publish(new DomainChange(DomainChangeKind.ReferenceChanged, [ideaId], op));
        return reference;
    }

    public async Task RemoveReferenceAsync(IdeaId ideaId, ReferenceId referenceId, string displayName, CancellationToken ct = default)
    {
        var idea = await RequireIdeaAsync(ideaId, ct);
        var removedReference = (await repository.GetReferencesAsync(ideaId, ct)).FirstOrDefault(r => r.Id == referenceId);
        var now = clock.UtcNow;
        var op = new OperationId(ids.NewGuid());
        var graph = await LoadGraphAsync(ct);
        var updated = idea with { UpdatedAt = now, Revision = idea.Revision + 1 };
        var evt = eventFactory.ReferenceRemoved(idea, graph.ResolveRoot(ideaId), displayName, op);
        await repository.DeleteReferenceAsync(referenceId, updated, idea.Revision, evt, ct);
        undo.Push(Entry(op, $"Removed link “{displayName}”", [idea], [(ideaId, updated.Revision)],
            restoreReferences: removedReference is null ? [] : [removedReference]));
        notifier.Publish(new DomainChange(DomainChangeKind.ReferenceChanged, [ideaId], op));
    }

    /// <summary>Archives the whole project family in one transaction (matrix §9: archive at family level).</summary>
    public async Task ArchiveFamilyAsync(IdeaId rootId, bool archive, CancellationToken ct = default)
    {
        var graph = await LoadGraphAsync(ct);
        if (!graph.IsRoot(rootId))
        {
            throw new DomainRuleException("Archive applies to a project root and its whole lineage.");
        }
        var now = clock.UtcNow;
        var op = new OperationId(ids.NewGuid());
        var familyIds = graph.Family(rootId).ToHashSet();
        var all = await repository.GetAllIdeasAsync(includeArchived: true, ct);
        var family = all.Where(i => familyIds.Contains(i.Id) && i.IsArchived != archive).ToList();
        if (family.Count == 0)
        {
            return;
        }

        var updated = family
            .Select(i => i with { IsArchived = archive, UpdatedAt = now, LastMeaningfulActivityAt = now, Revision = i.Revision + 1 })
            .ToList();
        var root = family.First(i => i.Id == rootId);
        var events = new List<IdeaEvent>
        {
            archive ? eventFactory.Archived(root, rootId, op) : eventFactory.Restored(root, rootId, op),
        };
        await repository.ArchiveFamilyAsync(updated, events, ct);
        undo.Push(Entry(op, $"{(archive ? "Archived" : "Restored")} project “{root.Title}”", family,
            [.. updated.Select(i => (i.Id, i.Revision))]));
        notifier.Publish(new DomainChange(DomainChangeKind.ArchiveChanged, [.. familyIds], op));
    }
}
