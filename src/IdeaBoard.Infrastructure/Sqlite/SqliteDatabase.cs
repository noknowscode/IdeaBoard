using Microsoft.Data.Sqlite;

namespace IdeaBoard.Infrastructure.Sqlite;

/// <summary>
/// Owns the connection string, journal mode, and schema migrations.
/// Migrations are transactional and versioned through schema_info (implementation plan §8).
/// </summary>
public sealed class SqliteDatabase
{
    public const int CurrentSchemaVersion = 1;

    public string ConnectionString { get; }

    public SqliteDatabase(string databasePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databasePath))!);
        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
        }.ToString();
    }

    public SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL;";
        pragma.ExecuteNonQuery();
        return connection;
    }

    public void Migrate()
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();

        var version = GetSchemaVersion(connection, transaction);
        if (version > CurrentSchemaVersion)
        {
            throw new InvalidOperationException(
                $"This data was created by a newer version of Idea Board (schema {version}). Update the app to open it.");
        }

        if (version < 1)
        {
            ApplyV1(connection, transaction);
        }

        SetSchemaVersion(connection, transaction, CurrentSchemaVersion);
        transaction.Commit();
    }

    private static long GetSchemaVersion(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var exists = connection.CreateCommand();
        exists.Transaction = transaction;
        exists.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='schema_info'";
        if ((long)exists.ExecuteScalar()! == 0)
        {
            return 0;
        }
        using var read = connection.CreateCommand();
        read.Transaction = transaction;
        read.CommandText = "SELECT version FROM schema_info LIMIT 1";
        return read.ExecuteScalar() is long v ? v : 0;
    }

    private static void SetSchemaVersion(SqliteConnection connection, SqliteTransaction transaction, int version)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM schema_info; INSERT INTO schema_info(version) VALUES ($v);";
        command.Parameters.AddWithValue("$v", version);
        command.ExecuteNonQuery();
    }

    private static void ApplyV1(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS schema_info(version INTEGER NOT NULL);

            CREATE TABLE ideas(
                id TEXT PRIMARY KEY,
                title TEXT NOT NULL,
                summary TEXT NOT NULL DEFAULT '',
                stage TEXT NOT NULL,
                direction TEXT NOT NULL,
                attention_override_state TEXT NULL,
                attention_override_expires_at TEXT NULL,
                intended_outcome TEXT NOT NULL DEFAULT '',
                last_worked_on TEXT NOT NULL DEFAULT '',
                last_decision TEXT NOT NULL DEFAULT '',
                next_step TEXT NOT NULL DEFAULT '',
                created_at TEXT NOT NULL,
                updated_at TEXT NOT NULL,
                last_meaningful_activity_at TEXT NOT NULL,
                revision INTEGER NOT NULL,
                is_archived INTEGER NOT NULL DEFAULT 0,
                previous_active_stage TEXT NULL);

            CREATE INDEX ix_ideas_stage_updated ON ideas(stage, updated_at);
            CREATE INDEX ix_ideas_activity ON ideas(last_meaningful_activity_at);

            CREATE TABLE idea_relations(
                id TEXT PRIMARY KEY,
                from_idea_id TEXT NOT NULL REFERENCES ideas(id) ON DELETE CASCADE,
                to_idea_id TEXT NOT NULL REFERENCES ideas(id) ON DELETE CASCADE,
                kind TEXT NOT NULL,
                created_at TEXT NOT NULL,
                rationale TEXT NULL);

            CREATE UNIQUE INDEX ux_relations_single_branch_parent ON idea_relations(to_idea_id) WHERE kind = 'Branch';
            CREATE INDEX ix_relations_from ON idea_relations(from_idea_id, kind);
            CREATE INDEX ix_relations_to ON idea_relations(to_idea_id, kind);

            CREATE TABLE idea_events(
                seq INTEGER PRIMARY KEY AUTOINCREMENT,
                id TEXT NOT NULL UNIQUE,
                idea_id TEXT NOT NULL REFERENCES ideas(id) ON DELETE CASCADE,
                project_root_id TEXT NOT NULL,
                kind TEXT NOT NULL,
                occurred_at TEXT NOT NULL,
                title TEXT NOT NULL,
                detail TEXT NULL,
                payload TEXT NOT NULL DEFAULT '{}',
                operation_id TEXT NOT NULL);

            CREATE INDEX ix_events_root_time ON idea_events(project_root_id, occurred_at DESC, seq DESC);
            CREATE INDEX ix_events_idea_time ON idea_events(idea_id, occurred_at DESC, seq DESC);

            CREATE TABLE idea_references(
                id TEXT PRIMARY KEY,
                idea_id TEXT NOT NULL REFERENCES ideas(id) ON DELETE CASCADE,
                kind TEXT NOT NULL,
                display_name TEXT NOT NULL,
                url TEXT NULL,
                managed_relative_path TEXT NULL,
                external_path TEXT NULL,
                media_type TEXT NULL,
                added_at TEXT NOT NULL,
                availability TEXT NOT NULL);

            CREATE INDEX ix_references_idea ON idea_references(idea_id);

            CREATE TABLE app_settings(
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL);
            """;
        command.ExecuteNonQuery();
    }
}
