using System.Text.Json;
using IdeaBoard.Application.Ports;
using IdeaBoard.Domain;
using IdeaBoard.Domain.Entities;
using IdeaBoard.Domain.Primitives;
using Microsoft.Data.Sqlite;

namespace IdeaBoard.Infrastructure.Sqlite;

/// <summary>
/// SQLite implementation of the persistence port. Every mutating method runs in one transaction;
/// revision-guarded updates use WHERE id = $id AND revision = $expected (arch brief §15).
/// </summary>
public sealed class SqliteIdeaRepository(SqliteDatabase database) : IIdeaRepository
{
    private static readonly JsonSerializerOptions PayloadJson = new() { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    // ---------- Queries ----------

    public async Task<IdeaNode?> GetIdeaAsync(IdeaId id, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {IdeaColumns} FROM ideas WHERE id = $id";
        command.Parameters.AddWithValue("$id", id.ToString());
        using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? MapIdea(reader) : null;
    }

    public async Task<IReadOnlyList<IdeaNode>> GetAllIdeasAsync(bool includeArchived = false, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {IdeaColumns} FROM ideas" + (includeArchived ? "" : " WHERE is_archived = 0");
        return await ReadListAsync(command, MapIdea, ct);
    }

    public async Task<IReadOnlyList<IdeaRelation>> GetAllRelationsAsync(CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, from_idea_id, to_idea_id, kind, created_at, rationale FROM idea_relations";
        return await ReadListAsync(command, MapRelation, ct);
    }

    public async Task<IReadOnlyList<IdeaEvent>> GetEventsAsync(EventQuery query, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        var where = new List<string>();
        if (query.ProjectRootId is { } root)
        {
            where.Add("project_root_id = $root");
            command.Parameters.AddWithValue("$root", root.ToString());
        }
        if (query.Kinds is { Count: > 0 } kinds)
        {
            var names = kinds.Select((k, i) => $"$k{i}").ToArray();
            where.Add($"kind IN ({string.Join(",", names)})");
            var i = 0;
            foreach (var kind in kinds)
            {
                command.Parameters.AddWithValue($"$k{i++}", kind.ToString());
            }
        }
        if (query.BeforeSequence is { } before)
        {
            where.Add("seq < $before");
            command.Parameters.AddWithValue("$before", before);
        }
        command.CommandText =
            $"SELECT {EventColumns} FROM idea_events" +
            (where.Count > 0 ? $" WHERE {string.Join(" AND ", where)}" : "") +
            " ORDER BY occurred_at DESC, seq DESC LIMIT $take";
        command.Parameters.AddWithValue("$take", query.Take);
        return await ReadListAsync(command, MapEvent, ct);
    }

    public async Task<IReadOnlyList<IdeaEvent>> GetEventsForIdeaAsync(IdeaId ideaId, int take, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {EventColumns} FROM idea_events WHERE idea_id = $id ORDER BY occurred_at DESC, seq DESC LIMIT $take";
        command.Parameters.AddWithValue("$id", ideaId.ToString());
        command.Parameters.AddWithValue("$take", take);
        return await ReadListAsync(command, MapEvent, ct);
    }

    public async Task<IReadOnlyList<IdeaReference>> GetReferencesAsync(IdeaId ideaId, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, idea_id, kind, display_name, url, managed_relative_path, external_path, media_type, added_at, availability FROM idea_references WHERE idea_id = $id ORDER BY added_at";
        command.Parameters.AddWithValue("$id", ideaId.ToString());
        return await ReadListAsync(command, MapReference, ct);
    }

    public async Task<IReadOnlyDictionary<IdeaId, IdeaReference>> GetImagePreviewsAsync(CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, idea_id, kind, display_name, url, managed_relative_path, external_path, media_type, added_at, availability
            FROM idea_references
            WHERE media_type LIKE 'image/%'
            ORDER BY idea_id, added_at
            """;
        var previews = new Dictionary<IdeaId, IdeaReference>();
        foreach (var reference in await ReadListAsync(command, MapReference, ct))
        {
            // Ordered by added_at, so the first row per idea is the earliest image.
            previews.TryAdd(reference.IdeaId, reference);
        }
        return previews;
    }

    public async Task<IReadOnlyList<IdeaNode>> SearchIdeasAsync(string text, int take, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {IdeaColumns} FROM ideas
            WHERE is_archived = 0 AND (
                title LIKE $q ESCAPE '\' OR summary LIKE $q ESCAPE '\' OR intended_outcome LIKE $q ESCAPE '\'
                OR last_worked_on LIKE $q ESCAPE '\' OR last_decision LIKE $q ESCAPE '\' OR next_step LIKE $q ESCAPE '\')
            ORDER BY CASE WHEN title LIKE $q ESCAPE '\' THEN 0 ELSE 1 END, last_meaningful_activity_at DESC
            LIMIT $take
            """;
        var escaped = text.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
        command.Parameters.AddWithValue("$q", $"%{escaped}%");
        command.Parameters.AddWithValue("$take", take);
        return await ReadListAsync(command, MapIdea, ct);
    }

    // ---------- Atomic commands ----------

    public async Task InsertIdeaAsync(IdeaNode idea, IdeaEvent captureEvent, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        await InsertIdeaRowAsync(connection, transaction, idea, ct);
        await InsertEventRowAsync(connection, transaction, captureEvent, ct);
        transaction.Commit();
    }

    public async Task UpdateIdeaAsync(IdeaNode updated, long expectedRevision, IReadOnlyList<IdeaEvent> events, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        await UpdateIdeaRowAsync(connection, transaction, updated, expectedRevision, ct);
        foreach (var evt in events)
        {
            await InsertEventRowAsync(connection, transaction, evt, ct);
        }
        transaction.Commit();
    }

    public async Task InsertBranchAsync(IdeaNode branch, IdeaRelation relation, IdeaNode updatedSource, long expectedSourceRevision, IReadOnlyList<IdeaEvent> events, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        await UpdateIdeaRowAsync(connection, transaction, updatedSource, expectedSourceRevision, ct);
        await InsertIdeaRowAsync(connection, transaction, branch, ct);
        await InsertRelationRowAsync(connection, transaction, relation, ct);
        foreach (var evt in events)
        {
            await InsertEventRowAsync(connection, transaction, evt, ct);
        }
        transaction.Commit();
    }

    public async Task InsertCombineAsync(IdeaRelation relation, IdeaNode updatedSource, long expectedSourceRevision, IdeaNode updatedDestination, long expectedDestinationRevision, IReadOnlyList<IdeaEvent> events, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        await UpdateIdeaRowAsync(connection, transaction, updatedSource, expectedSourceRevision, ct);
        await UpdateIdeaRowAsync(connection, transaction, updatedDestination, expectedDestinationRevision, ct);
        await InsertRelationRowAsync(connection, transaction, relation, ct);
        foreach (var evt in events)
        {
            await InsertEventRowAsync(connection, transaction, evt, ct);
        }
        transaction.Commit();
    }

    public async Task InsertReferenceAsync(IdeaReference reference, IdeaNode updatedIdea, long expectedRevision, IdeaEvent? @event, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        await UpdateIdeaRowAsync(connection, transaction, updatedIdea, expectedRevision, ct);
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO idea_references(id, idea_id, kind, display_name, url, managed_relative_path, external_path, media_type, added_at, availability)
                VALUES ($id, $ideaId, $kind, $name, $url, $managed, $external, $media, $added, $availability)
                """;
            command.Parameters.AddWithValue("$id", reference.Id.ToString());
            command.Parameters.AddWithValue("$ideaId", reference.IdeaId.ToString());
            command.Parameters.AddWithValue("$kind", reference.Kind.ToString());
            command.Parameters.AddWithValue("$name", reference.DisplayName);
            command.Parameters.AddWithValue("$url", (object?)reference.Url?.ToString() ?? DBNull.Value);
            command.Parameters.AddWithValue("$managed", (object?)reference.ManagedRelativePath ?? DBNull.Value);
            command.Parameters.AddWithValue("$external", (object?)reference.ExternalPath ?? DBNull.Value);
            command.Parameters.AddWithValue("$media", (object?)reference.MediaType ?? DBNull.Value);
            command.Parameters.AddWithValue("$added", Timestamp(reference.AddedAt));
            command.Parameters.AddWithValue("$availability", reference.Availability.ToString());
            await command.ExecuteNonQueryAsync(ct);
        }
        if (@event is not null)
        {
            await InsertEventRowAsync(connection, transaction, @event, ct);
        }
        transaction.Commit();
    }

    public async Task DeleteReferenceAsync(ReferenceId referenceId, IdeaNode updatedIdea, long expectedRevision, IdeaEvent? @event, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        await UpdateIdeaRowAsync(connection, transaction, updatedIdea, expectedRevision, ct);
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = "DELETE FROM idea_references WHERE id = $id";
            command.Parameters.AddWithValue("$id", referenceId.ToString());
            await command.ExecuteNonQueryAsync(ct);
        }
        if (@event is not null)
        {
            await InsertEventRowAsync(connection, transaction, @event, ct);
        }
        transaction.Commit();
    }

    public async Task ArchiveFamilyAsync(IReadOnlyList<IdeaNode> updatedFamily, IReadOnlyList<IdeaEvent> events, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        foreach (var idea in updatedFamily)
        {
            await UpdateIdeaRowAsync(connection, transaction, idea, idea.Revision - 1, ct);
        }
        foreach (var evt in events)
        {
            await InsertEventRowAsync(connection, transaction, evt, ct);
        }
        transaction.Commit();
    }

    public async Task UndoOperationAsync(IdeaBoard.Application.Commands.UndoEntry entry, CancellationToken ct = default)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();

        // Eligibility guards: every affected idea must still be at the revision the operation left it at.
        foreach (var (id, revisionAfter) in entry.Guards)
        {
            using var check = connection.CreateCommand();
            check.Transaction = transaction;
            check.CommandText = "SELECT revision FROM ideas WHERE id = $id";
            check.Parameters.AddWithValue("$id", id.ToString());
            var current = await check.ExecuteScalarAsync(ct);
            if (current is not long rev || rev != revisionAfter)
            {
                throw new IdeaBoard.Application.Commands.UndoIneligibleException(
                    "This operation can no longer be undone because the idea changed afterwards.");
            }
        }

        async Task ExecAsync(string sql, params (string Name, object Value)[] args)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            foreach (var (name, value) in args)
            {
                command.Parameters.AddWithValue(name, value);
            }
            await command.ExecuteNonQueryAsync(ct);
        }

        await ExecAsync("DELETE FROM idea_events WHERE operation_id = $op", ("$op", entry.OperationId.ToString()));
        foreach (var relationId in entry.CreatedRelations)
        {
            await ExecAsync("DELETE FROM idea_relations WHERE id = $id", ("$id", relationId.ToString()));
        }
        foreach (var referenceId in entry.CreatedReferences)
        {
            await ExecAsync("DELETE FROM idea_references WHERE id = $id", ("$id", referenceId.ToString()));
        }
        foreach (var ideaId in entry.CreatedIdeas)
        {
            await ExecAsync("DELETE FROM ideas WHERE id = $id", ("$id", ideaId.ToString()));
        }
        foreach (var snapshot in entry.BeforeSnapshots)
        {
            var revisionAfter = entry.Guards.First(g => g.Id == snapshot.Id).RevisionAfter;
            var restored = snapshot with { Revision = revisionAfter + 1 };
            await UpdateIdeaRowAsync(connection, transaction, restored, revisionAfter, ct);
        }
        foreach (var reference in entry.RestoreReferences)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO idea_references(id, idea_id, kind, display_name, url, managed_relative_path, external_path, media_type, added_at, availability)
                VALUES ($id, $ideaId, $kind, $name, $url, $managed, $external, $media, $added, $availability)
                """;
            command.Parameters.AddWithValue("$id", reference.Id.ToString());
            command.Parameters.AddWithValue("$ideaId", reference.IdeaId.ToString());
            command.Parameters.AddWithValue("$kind", reference.Kind.ToString());
            command.Parameters.AddWithValue("$name", reference.DisplayName);
            command.Parameters.AddWithValue("$url", (object?)reference.Url?.ToString() ?? DBNull.Value);
            command.Parameters.AddWithValue("$managed", (object?)reference.ManagedRelativePath ?? DBNull.Value);
            command.Parameters.AddWithValue("$external", (object?)reference.ExternalPath ?? DBNull.Value);
            command.Parameters.AddWithValue("$media", (object?)reference.MediaType ?? DBNull.Value);
            command.Parameters.AddWithValue("$added", Timestamp(reference.AddedAt));
            command.Parameters.AddWithValue("$availability", reference.Availability.ToString());
            await command.ExecuteNonQueryAsync(ct);
        }

        transaction.Commit();
    }

    // ---------- Row helpers ----------

    private const string IdeaColumns =
        "id, title, summary, stage, direction, attention_override_state, attention_override_expires_at, intended_outcome, last_worked_on, last_decision, next_step, created_at, updated_at, last_meaningful_activity_at, revision, is_archived, previous_active_stage";

    private const string EventColumns =
        "id, idea_id, project_root_id, kind, occurred_at, seq, title, detail, payload, operation_id";

    private static async Task InsertIdeaRowAsync(SqliteConnection connection, SqliteTransaction transaction, IdeaNode idea, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO ideas(id, title, summary, stage, direction, attention_override_state, attention_override_expires_at,
                              intended_outcome, last_worked_on, last_decision, next_step,
                              created_at, updated_at, last_meaningful_activity_at, revision, is_archived, previous_active_stage)
            VALUES ($id, $title, $summary, $stage, $direction, $overrideState, $overrideExpires,
                    $outcome, $worked, $decision, $next,
                    $created, $updated, $activity, $revision, $archived, $prevStage)
            """;
        AddIdeaParameters(command, idea);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task UpdateIdeaRowAsync(SqliteConnection connection, SqliteTransaction transaction, IdeaNode idea, long expectedRevision, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE ideas SET
                title = $title, summary = $summary, stage = $stage, direction = $direction,
                attention_override_state = $overrideState, attention_override_expires_at = $overrideExpires,
                intended_outcome = $outcome, last_worked_on = $worked, last_decision = $decision, next_step = $next,
                created_at = $created, updated_at = $updated, last_meaningful_activity_at = $activity,
                revision = $revision, is_archived = $archived, previous_active_stage = $prevStage
            WHERE id = $id AND revision = $expectedRevision
            """;
        AddIdeaParameters(command, idea);
        command.Parameters.AddWithValue("$expectedRevision", expectedRevision);
        var rows = await command.ExecuteNonQueryAsync(ct);
        if (rows == 0)
        {
            throw new RevisionConflictException(idea.Id, expectedRevision);
        }
    }

    private static void AddIdeaParameters(SqliteCommand command, IdeaNode idea)
    {
        command.Parameters.AddWithValue("$id", idea.Id.ToString());
        command.Parameters.AddWithValue("$title", idea.Title);
        command.Parameters.AddWithValue("$summary", idea.Summary);
        command.Parameters.AddWithValue("$stage", idea.Stage.ToString());
        command.Parameters.AddWithValue("$direction", idea.Direction.ToString());
        command.Parameters.AddWithValue("$overrideState", (object?)idea.AttentionOverride?.State.ToString() ?? DBNull.Value);
        command.Parameters.AddWithValue("$overrideExpires", idea.AttentionOverride?.ExpiresAt is { } e ? Timestamp(e) : DBNull.Value);
        command.Parameters.AddWithValue("$outcome", idea.IntendedOutcome);
        command.Parameters.AddWithValue("$worked", idea.LastWorkedOn);
        command.Parameters.AddWithValue("$decision", idea.LastDecision);
        command.Parameters.AddWithValue("$next", idea.NextStep);
        command.Parameters.AddWithValue("$created", Timestamp(idea.CreatedAt));
        command.Parameters.AddWithValue("$updated", Timestamp(idea.UpdatedAt));
        command.Parameters.AddWithValue("$activity", Timestamp(idea.LastMeaningfulActivityAt));
        command.Parameters.AddWithValue("$revision", idea.Revision);
        command.Parameters.AddWithValue("$archived", idea.IsArchived ? 1 : 0);
        command.Parameters.AddWithValue("$prevStage", (object?)idea.PreviousActiveStage?.ToString() ?? DBNull.Value);
    }

    private static async Task InsertRelationRowAsync(SqliteConnection connection, SqliteTransaction transaction, IdeaRelation relation, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO idea_relations(id, from_idea_id, to_idea_id, kind, created_at, rationale)
            VALUES ($id, $from, $to, $kind, $created, $rationale)
            """;
        command.Parameters.AddWithValue("$id", relation.Id.ToString());
        command.Parameters.AddWithValue("$from", relation.FromIdeaId.ToString());
        command.Parameters.AddWithValue("$to", relation.ToIdeaId.ToString());
        command.Parameters.AddWithValue("$kind", relation.Kind.ToString());
        command.Parameters.AddWithValue("$created", Timestamp(relation.CreatedAt));
        command.Parameters.AddWithValue("$rationale", (object?)relation.Rationale ?? DBNull.Value);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task InsertEventRowAsync(SqliteConnection connection, SqliteTransaction transaction, IdeaEvent evt, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO idea_events(id, idea_id, project_root_id, kind, occurred_at, title, detail, payload, operation_id)
            VALUES ($id, $ideaId, $rootId, $kind, $occurred, $title, $detail, $payload, $operationId)
            """;
        command.Parameters.AddWithValue("$id", evt.Id.ToString());
        command.Parameters.AddWithValue("$ideaId", evt.IdeaId.ToString());
        command.Parameters.AddWithValue("$rootId", evt.ProjectRootId.ToString());
        command.Parameters.AddWithValue("$kind", evt.Kind.ToString());
        command.Parameters.AddWithValue("$occurred", Timestamp(evt.OccurredAt));
        command.Parameters.AddWithValue("$title", evt.Title);
        command.Parameters.AddWithValue("$detail", (object?)evt.Detail ?? DBNull.Value);
        command.Parameters.AddWithValue("$payload", SerializePayload(evt.Payload));
        command.Parameters.AddWithValue("$operationId", evt.OperationId.ToString());
        await command.ExecuteNonQueryAsync(ct);
    }

    // ---------- Mapping ----------

    private static string Timestamp(DateTimeOffset value) => value.UtcDateTime.ToString("O");

    private static DateTimeOffset ReadTimestamp(string value) =>
        new(DateTime.SpecifyKind(DateTime.Parse(value, null, System.Globalization.DateTimeStyles.RoundtripKind), DateTimeKind.Utc));

    private static async Task<IReadOnlyList<T>> ReadListAsync<T>(SqliteCommand command, Func<SqliteDataReader, T> map, CancellationToken ct)
    {
        var result = new List<T>();
        using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            result.Add(map(reader));
        }
        return result;
    }

    private static IdeaNode MapIdea(SqliteDataReader r) =>
        new(
            IdeaId.Parse(r.GetString(0)),
            r.GetString(1),
            r.GetString(2),
            Enum.Parse<IdeaStage>(r.GetString(3)),
            Enum.Parse<DirectionState>(r.GetString(4)),
            r.IsDBNull(5) ? null : new AttentionOverride(
                Enum.Parse<AttentionState>(r.GetString(5)),
                r.IsDBNull(6) ? null : ReadTimestamp(r.GetString(6))),
            r.GetString(7),
            r.GetString(8),
            r.GetString(9),
            r.GetString(10),
            ReadTimestamp(r.GetString(11)),
            ReadTimestamp(r.GetString(12)),
            ReadTimestamp(r.GetString(13)),
            r.GetInt64(14),
            r.GetInt64(15) != 0,
            r.IsDBNull(16) ? null : Enum.Parse<IdeaStage>(r.GetString(16)));

    private static IdeaRelation MapRelation(SqliteDataReader r) =>
        new(
            RelationId.Parse(r.GetString(0)),
            IdeaId.Parse(r.GetString(1)),
            IdeaId.Parse(r.GetString(2)),
            Enum.Parse<RelationKind>(r.GetString(3)),
            ReadTimestamp(r.GetString(4)),
            r.IsDBNull(5) ? null : r.GetString(5));

    private static IdeaEvent MapEvent(SqliteDataReader r) =>
        new(
            EventId.Parse(r.GetString(0)),
            IdeaId.Parse(r.GetString(1)),
            IdeaId.Parse(r.GetString(2)),
            Enum.Parse<IdeaEventKind>(r.GetString(3)),
            ReadTimestamp(r.GetString(4)),
            r.GetInt64(5),
            r.GetString(6),
            r.IsDBNull(7) ? null : r.GetString(7),
            DeserializePayload(r.GetString(8)),
            OperationId.Parse(r.GetString(9)));

    private static IdeaReference MapReference(SqliteDataReader r) =>
        new(
            ReferenceId.Parse(r.GetString(0)),
            IdeaId.Parse(r.GetString(1)),
            Enum.Parse<ReferenceKind>(r.GetString(2)),
            r.GetString(3),
            r.IsDBNull(4) ? null : new Uri(r.GetString(4)),
            r.IsDBNull(5) ? null : r.GetString(5),
            r.IsDBNull(6) ? null : r.GetString(6),
            r.IsDBNull(7) ? null : r.GetString(7),
            ReadTimestamp(r.GetString(8)),
            Enum.Parse<ReferenceAvailability>(r.GetString(9)));

    // Payload persistence uses a flat DTO with string-typed enums and "N" guids so the schema stays inspectable.
    private sealed record PayloadDto(
        string? OldStage, string? NewStage, string? PreviousActiveStage,
        string? OldDirection, string? NewDirection,
        string? Rationale, string? RelatedIdeaId, string? RelatedIdeaTitle);

    private static string SerializePayload(EventPayload p) =>
        JsonSerializer.Serialize(new PayloadDto(
            p.OldStage?.ToString(), p.NewStage?.ToString(), p.PreviousActiveStage?.ToString(),
            p.OldDirection?.ToString(), p.NewDirection?.ToString(),
            p.Rationale, p.RelatedIdeaId?.ToString(), p.RelatedIdeaTitle), PayloadJson);

    private static EventPayload DeserializePayload(string json)
    {
        var dto = JsonSerializer.Deserialize<PayloadDto>(json, PayloadJson);
        if (dto is null)
        {
            return EventPayload.Empty;
        }
        return new EventPayload
        {
            OldStage = dto.OldStage is null ? null : Enum.Parse<IdeaStage>(dto.OldStage),
            NewStage = dto.NewStage is null ? null : Enum.Parse<IdeaStage>(dto.NewStage),
            PreviousActiveStage = dto.PreviousActiveStage is null ? null : Enum.Parse<IdeaStage>(dto.PreviousActiveStage),
            OldDirection = dto.OldDirection is null ? null : Enum.Parse<DirectionState>(dto.OldDirection),
            NewDirection = dto.NewDirection is null ? null : Enum.Parse<DirectionState>(dto.NewDirection),
            Rationale = dto.Rationale,
            RelatedIdeaId = dto.RelatedIdeaId is null ? null : IdeaId.Parse(dto.RelatedIdeaId),
            RelatedIdeaTitle = dto.RelatedIdeaTitle,
        };
    }
}
