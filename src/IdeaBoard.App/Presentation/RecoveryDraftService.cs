using System.Text.Json;
using IdeaBoard.Application.Commands;

namespace IdeaBoard.App.Presentation;

/// <summary>
/// File-based recovery drafts: unsaved focus-editor text survives failed saves and process death.
/// Drafts are never applied silently over committed data (interaction brief §5).
/// </summary>
public sealed class RecoveryDraftService
{
    private sealed record DraftDto(
        string? Title, string? Summary, string? IntendedOutcome,
        string? LastWorkedOn, string? LastDecision, string? NextStep,
        long BaseRevision, DateTimeOffset SavedAt);

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string _directory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IdeaBoard", "recovery");

    private string PathFor(Guid ideaId) => Path.Combine(_directory, $"{ideaId:N}.json");

    public void Save(Guid ideaId, ContinuityEdit draft, long baseRevision)
    {
        Directory.CreateDirectory(_directory);
        var dto = new DraftDto(draft.Title, draft.Summary, draft.IntendedOutcome,
            draft.LastWorkedOn, draft.LastDecision, draft.NextStep, baseRevision, DateTimeOffset.UtcNow);
        File.WriteAllText(PathFor(ideaId), JsonSerializer.Serialize(dto, Options));
    }

    public (ContinuityEdit Draft, long BaseRevision)? TryLoad(Guid ideaId)
    {
        try
        {
            var path = PathFor(ideaId);
            if (!File.Exists(path))
            {
                return null;
            }
            var dto = JsonSerializer.Deserialize<DraftDto>(File.ReadAllText(path));
            return dto is null
                ? null
                : (new ContinuityEdit(dto.Title, dto.Summary, dto.IntendedOutcome, dto.LastWorkedOn, dto.LastDecision, dto.NextStep), dto.BaseRevision);
        }
        catch
        {
            return null; // a corrupt draft must never block opening the idea
        }
    }

    public void Delete(Guid ideaId)
    {
        try
        {
            File.Delete(PathFor(ideaId));
        }
        catch
        {
        }
    }
}
