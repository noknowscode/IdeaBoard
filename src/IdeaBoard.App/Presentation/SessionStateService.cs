using System.Text.Json;

namespace IdeaBoard.App.Presentation;

/// <remarks><paramref name="Theme"/> is optional and defaults to null so session files written
/// before the theme existed still deserialize; null means "never chosen, follow the system".</remarks>
public sealed record SessionState(
    string View,
    Guid? ProjectRootId,
    IReadOnlyList<string> Filters,
    string? Theme = null);

/// <summary>Persists view mode, project selection, and attention filters between sessions (interaction brief §25). Session preference only — never domain state.</summary>
public sealed class SessionStateService
{
    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IdeaBoard", "session.json");

    public SessionState? Load()
    {
        try
        {
            return File.Exists(_path) ? JsonSerializer.Deserialize<SessionState>(File.ReadAllText(_path)) : null;
        }
        catch
        {
            return null;
        }
    }

    public void Save(SessionState state)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(state));
        }
        catch
        {
        }
    }
}
