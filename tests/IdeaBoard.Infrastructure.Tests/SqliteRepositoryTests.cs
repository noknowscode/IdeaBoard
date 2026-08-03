using IdeaBoard.Application.Commands;
using IdeaBoard.Application.Ports;
using IdeaBoard.Domain;
using IdeaBoard.Domain.Entities;
using IdeaBoard.Domain.Events;
using IdeaBoard.Domain.Policies;
using IdeaBoard.Domain.Primitives;
using IdeaBoard.Infrastructure;
using IdeaBoard.Infrastructure.Sqlite;
using Microsoft.Data.Sqlite;

namespace IdeaBoard.Infrastructure.Tests;

public sealed class SqliteFixture : IDisposable
{
    public string Directory { get; } = Path.Combine(Path.GetTempPath(), "IdeaBoardTests", Guid.NewGuid().ToString("N"));

    public SqliteFixture() => System.IO.Directory.CreateDirectory(Directory);

    public (SqliteIdeaRepository Repo, IdeaCommandService Commands, SqliteDatabase Db) CreateStore()
    {
        var db = new SqliteDatabase(Path.Combine(Directory, $"{Guid.NewGuid():N}.db"));
        db.Migrate();
        var repo = new SqliteIdeaRepository(db);
        var clock = new SystemClock();
        var ids = new GuidGenerator();
        var notifier = new DomainChangeNotifier();
        var commands = new IdeaCommandService(repo, new MeaningfulEventFactory(clock, ids), notifier, new UndoService(repo, notifier), clock, ids);
        return (repo, commands, db);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { System.IO.Directory.Delete(Directory, recursive: true); } catch { /* best effort */ }
    }
}

public class SqliteRepositoryTests : IClassFixture<SqliteFixture>
{
    private readonly SqliteFixture _fixture;

    public SqliteRepositoryTests(SqliteFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Capture_roundtrips_idea_and_event()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var idea = await commands.CaptureAsync("Digital whiteboard", "A shared thinking surface");

        var reloaded = await repo.GetIdeaAsync(idea.Id);
        Assert.NotNull(reloaded);
        Assert.Equal(idea.Title, reloaded!.Title);
        Assert.Equal(IdeaStage.Captured, reloaded.Stage);
        Assert.Equal(DirectionState.Active, reloaded.Direction);
        Assert.Equal(1, reloaded.Revision);

        var events = await repo.GetEventsForIdeaAsync(idea.Id, 10);
        var evt = Assert.Single(events);
        Assert.Equal(IdeaEventKind.Captured, evt.Kind);
        Assert.Equal("Captured", evt.Title);
    }

    [Fact]
    public async Task Stale_revision_update_throws_and_leaves_no_partial_write()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var idea = await commands.CaptureAsync("Conflict test", null);

        await commands.EditContinuityAsync(idea.Id, new ContinuityEdit(NextStep: "first edit"), expectedRevision: 1);

        await Assert.ThrowsAsync<RevisionConflictException>(() =>
            commands.EditContinuityAsync(idea.Id, new ContinuityEdit(NextStep: "stale edit"), expectedRevision: 1));

        var reloaded = await repo.GetIdeaAsync(idea.Id);
        Assert.Equal("first edit", reloaded!.NextStep);
        Assert.Equal(2, reloaded.Revision);
    }

    [Fact]
    public async Task Autosave_edit_does_not_create_events_or_reset_dormancy_clock()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var idea = await commands.CaptureAsync("Quiet autosave", null);
        var before = (await repo.GetIdeaAsync(idea.Id))!.LastMeaningfulActivityAt;

        await commands.EditContinuityAsync(idea.Id, new ContinuityEdit(Summary: "reworded"), expectedRevision: 1);

        var events = await repo.GetEventsForIdeaAsync(idea.Id, 10);
        Assert.Single(events); // only the original Capture
        Assert.Equal(before, (await repo.GetIdeaAsync(idea.Id))!.LastMeaningfulActivityAt);
    }

    [Fact]
    public async Task Stage_change_creates_one_event_and_pause_remembers_previous_stage()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var idea = await commands.CaptureAsync("Stage mover", null);

        await commands.ChangeStageAsync(idea.Id, IdeaStage.Exploring, null);
        await commands.ChangeStageAsync(idea.Id, IdeaStage.Paused, "waiting on hardware");

        var reloaded = await repo.GetIdeaAsync(idea.Id);
        Assert.Equal(IdeaStage.Paused, reloaded!.Stage);
        Assert.Equal(IdeaStage.Exploring, reloaded.PreviousActiveStage);

        var events = await repo.GetEventsForIdeaAsync(idea.Id, 10);
        Assert.Equal(3, events.Count);
        Assert.Equal("Paused", events[0].Title);
        Assert.Equal("Moved to Exploring", events[1].Title);
    }

    [Fact]
    public async Task Branch_is_atomic_and_events_share_operation_id()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var source = await commands.CaptureAsync("Root idea", null);
        var branch = await commands.CreateBranchAsync(source.Id, new BranchOptions("Playful direction", "try a game-like feel", true, false, true, false));

        Assert.Equal(IdeaStage.Exploring, branch.Stage);
        Assert.Equal(DirectionState.Candidate, branch.Direction);

        var relations = await repo.GetAllRelationsAsync();
        var relation = Assert.Single(relations);
        Assert.Equal(RelationKind.Branch, relation.Kind);
        Assert.Equal(source.Id, relation.FromIdeaId);
        Assert.Equal(branch.Id, relation.ToIdeaId);

        var sourceEvents = await repo.GetEventsForIdeaAsync(source.Id, 10);
        var branchEvents = await repo.GetEventsForIdeaAsync(branch.Id, 10);
        Assert.Equal(IdeaEventKind.BranchCreated, sourceEvents[0].Kind);
        Assert.Equal(IdeaEventKind.BranchStarted, branchEvents[0].Kind);
        Assert.Equal(sourceEvents[0].OperationId, branchEvents[0].OperationId);
    }

    [Fact]
    public async Task Combine_rejects_self_duplicate_and_cross_project()
    {
        var (_, commands, _) = _fixture.CreateStore();
        var a = await commands.CaptureAsync("Project A", null);
        var branch = await commands.CreateBranchAsync(a.Id, new BranchOptions("A2", null, false, false, false, false));
        var other = await commands.CaptureAsync("Unrelated project", null);

        await Assert.ThrowsAsync<DomainRuleException>(() =>
            commands.CombineAsync(branch.Id, branch.Id, new CombineOptions("self", false, false, false)));

        await Assert.ThrowsAsync<DomainRuleException>(() =>
            commands.CombineAsync(branch.Id, other.Id, new CombineOptions("cross project", false, false, false)));

        await commands.CombineAsync(branch.Id, a.Id, new CombineOptions("bring the scan interaction back", false, false, false));

        await Assert.ThrowsAsync<DomainRuleException>(() =>
            commands.CombineAsync(branch.Id, a.Id, new CombineOptions("again", false, false, false)));
    }

    [Fact]
    public async Task Combine_preserves_both_ideas_and_ancestry()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var root = await commands.CaptureAsync("Root", null);
        var b1 = await commands.CreateBranchAsync(root.Id, new BranchOptions("Branch one", null, false, false, false, false));
        var b2 = await commands.CreateBranchAsync(root.Id, new BranchOptions("Branch two", null, false, false, false, false));

        await commands.CombineAsync(b1.Id, b2.Id, new CombineOptions("merge the navigation model", false, false, true));

        Assert.NotNull(await repo.GetIdeaAsync(b1.Id));
        Assert.NotNull(await repo.GetIdeaAsync(b2.Id));

        var graph = new ProjectGraph(await repo.GetAllRelationsAsync());
        Assert.Equal(root.Id, graph.ResolveRoot(b1.Id));
        Assert.Equal(root.Id, graph.ResolveRoot(b2.Id));

        var source = await repo.GetIdeaAsync(b1.Id);
        Assert.Equal(DirectionState.Rejected, source!.Direction);
    }

    [Fact]
    public async Task Duplicate_branch_parent_is_rejected_by_schema_and_rolls_back()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var root = await commands.CaptureAsync("Root", null);
        var child = await commands.CreateBranchAsync(root.Id, new BranchOptions("Child", null, false, false, false, false));

        // Forge a second parent relation directly through the repository to prove the unique index holds.
        var forged = new IdeaRelation(RelationId.New(), root.Id, child.Id, RelationKind.Branch, DateTimeOffset.UtcNow, null);
        var rootNode = await repo.GetIdeaAsync(root.Id);
        var updated = rootNode! with { Revision = rootNode.Revision + 1 };

        await Assert.ThrowsAsync<SqliteException>(() =>
            repo.InsertBranchAsync(
                IdeaNode.CreateBranch(IdeaId.New(), "Ghost", "", "", "", DateTimeOffset.UtcNow) with { Id = child.Id },
                forged, updated, rootNode.Revision, []));

        // Rollback: root revision unchanged, still exactly one relation.
        Assert.Equal(rootNode.Revision, (await repo.GetIdeaAsync(root.Id))!.Revision);
        Assert.Single(await repo.GetAllRelationsAsync());
    }

    [Fact]
    public async Task Timeline_query_filters_by_project_and_kind_and_pages()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var a = await commands.CaptureAsync("Project A", null);
        var b = await commands.CaptureAsync("Project B", null);
        await commands.ChangeStageAsync(a.Id, IdeaStage.Exploring, null);
        await commands.RecordProgressAsync(a.Id, "sketched the first flow", null, null);
        await commands.ChangeStageAsync(b.Id, IdeaStage.Exploring, null);

        var allA = await repo.GetEventsAsync(new EventQuery(a.Id, null, null, 50));
        Assert.Equal(3, allA.Count);
        Assert.All(allA, e => Assert.Equal(a.Id, e.ProjectRootId));

        var progressOnly = await repo.GetEventsAsync(new EventQuery(a.Id, [IdeaEventKind.ProgressRecorded], null, 50));
        Assert.Single(progressOnly);

        var page1 = await repo.GetEventsAsync(new EventQuery(a.Id, null, null, 2));
        Assert.Equal(2, page1.Count);
        var page2 = await repo.GetEventsAsync(new EventQuery(a.Id, null, page1[^1].Sequence, 2));
        Assert.Single(page2);
        Assert.Equal(IdeaEventKind.Captured, page2[0].Kind);
    }

    [Fact]
    public async Task References_roundtrip_and_removal_records_events()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var idea = await commands.CaptureAsync("With references", null);

        var reference = await commands.AddUrlReferenceAsync(idea.Id, "https://platform.uno/docs", "Uno docs");
        var stored = Assert.Single(await repo.GetReferencesAsync(idea.Id));
        Assert.Equal("Uno docs", stored.DisplayName);

        await commands.RemoveReferenceAsync(idea.Id, reference.Id, reference.DisplayName);
        Assert.Empty(await repo.GetReferencesAsync(idea.Id));

        var events = await repo.GetEventsForIdeaAsync(idea.Id, 10);
        Assert.Contains(events, e => e.Kind == IdeaEventKind.ReferenceAdded);
        Assert.Contains(events, e => e.Kind == IdeaEventKind.ReferenceRemoved);
    }

    [Fact]
    public async Task Archive_family_is_transactional_and_search_excludes_archived()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var root = await commands.CaptureAsync("Archivable root", null);
        var branch = await commands.CreateBranchAsync(root.Id, new BranchOptions("Archivable branch", null, false, false, false, false));

        await commands.ArchiveFamilyAsync(root.Id, archive: true);

        Assert.True((await repo.GetIdeaAsync(root.Id))!.IsArchived);
        Assert.True((await repo.GetIdeaAsync(branch.Id))!.IsArchived);
        Assert.Empty(await repo.SearchIdeasAsync("Archivable", 10));

        await commands.ArchiveFamilyAsync(root.Id, archive: false);
        Assert.Equal(2, (await repo.SearchIdeasAsync("Archivable", 10)).Count);
    }

    [Fact]
    public async Task Undo_stage_move_restores_state_and_removes_event()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var idea = await commands.CaptureAsync("Undo target", null);
        await commands.ChangeStageAsync(idea.Id, IdeaStage.Exploring, null);

        var undone = await commands.Undo.UndoAsync();
        Assert.Contains("Moved to Exploring", undone);

        var reloaded = await repo.GetIdeaAsync(idea.Id);
        Assert.Equal(IdeaStage.Captured, reloaded!.Stage);
        var events = await repo.GetEventsForIdeaAsync(idea.Id, 10);
        Assert.Single(events); // only Capture remains
        Assert.Equal(IdeaEventKind.Captured, events[0].Kind);
    }

    [Fact]
    public async Task Undo_branch_removes_branch_relation_and_events()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var source = await commands.CaptureAsync("Undo branch source", null);
        var branch = await commands.CreateBranchAsync(source.Id, new BranchOptions("Doomed branch", null, false, false, false, false));

        var undone = await commands.Undo.UndoAsync();
        Assert.Contains("Doomed branch", undone);

        Assert.Null(await repo.GetIdeaAsync(branch.Id));
        Assert.Empty(await repo.GetAllRelationsAsync());
        var sourceEvents = await repo.GetEventsForIdeaAsync(source.Id, 10);
        Assert.DoesNotContain(sourceEvents, e => e.Kind == IdeaEventKind.BranchCreated);
    }

    [Fact]
    public async Task Undo_is_ineligible_after_a_later_change_to_the_same_idea()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var idea = await commands.CaptureAsync("Stale undo", null);
        await commands.ChangeStageAsync(idea.Id, IdeaStage.Exploring, null);   // undo A: guards revision 2
        await commands.EditContinuityAsync(idea.Id, new ContinuityEdit(NextStep: "later edit"), expectedRevision: 2); // undo B: guards revision 3

        await commands.Undo.UndoAsync(); // undo B restores and bumps revision to 4 — A's guard (2) is now stale

        await Assert.ThrowsAsync<UndoIneligibleException>(() => commands.Undo.UndoAsync());

        // Current committed state must be untouched by the refused undo.
        var reloaded = await repo.GetIdeaAsync(idea.Id);
        Assert.Equal(IdeaStage.Exploring, reloaded!.Stage);
        Assert.Equal(4, reloaded.Revision);
    }

    [Fact]
    public async Task Undo_remove_reference_restores_it()
    {
        var (repo, commands, _) = _fixture.CreateStore();
        var idea = await commands.CaptureAsync("Ref undo", null);
        var reference = await commands.AddUrlReferenceAsync(idea.Id, "https://platform.uno", "Uno");
        await commands.RemoveReferenceAsync(idea.Id, reference.Id, reference.DisplayName);

        await commands.Undo.UndoAsync();

        var restored = Assert.Single(await repo.GetReferencesAsync(idea.Id));
        Assert.Equal("Uno", restored.DisplayName);
    }

    [Fact]
    public async Task Migration_is_idempotent()
    {
        var (_, _, db) = _fixture.CreateStore();
        db.Migrate();
        db.Migrate();
        using var connection = db.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT version FROM schema_info";
        Assert.Equal(1L, command.ExecuteScalar());
    }
}
