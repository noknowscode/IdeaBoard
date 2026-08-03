using IdeaBoard.Infrastructure.Sqlite;
using Microsoft.Data.Sqlite;

namespace IdeaBoard.Infrastructure;

/// <summary>Manual backup via the SQLite backup API — never a blind file copy of a live WAL database (arch brief §5.5).</summary>
public sealed class BackupService(SqliteDatabase database)
{
    public string BackupNow(string backupsRoot)
    {
        var directory = Path.Combine(backupsRoot, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(directory);
        var destinationPath = Path.Combine(directory, "ideaboard.db");
        using var source = database.OpenConnection();
        using var destination = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = destinationPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
        }.ToString());
        destination.Open();
        source.BackupDatabase(destination);
        return destinationPath;
    }
}
