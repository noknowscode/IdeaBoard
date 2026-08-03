namespace IdeaBoard.Domain.Primitives;

public readonly record struct IdeaId(Guid Value)
{
    public static IdeaId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString("N");
    public static IdeaId Parse(string text) => new(Guid.ParseExact(text, "N"));
}

public readonly record struct RelationId(Guid Value)
{
    public static RelationId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString("N");
    public static RelationId Parse(string text) => new(Guid.ParseExact(text, "N"));
}

public readonly record struct EventId(Guid Value)
{
    public static EventId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString("N");
    public static EventId Parse(string text) => new(Guid.ParseExact(text, "N"));
}

public readonly record struct ReferenceId(Guid Value)
{
    public static ReferenceId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString("N");
    public static ReferenceId Parse(string text) => new(Guid.ParseExact(text, "N"));
}

/// <summary>Groups all rows written by one atomic command so coupled events and undo entries stay coherent.</summary>
public readonly record struct OperationId(Guid Value)
{
    public static OperationId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString("N");
    public static OperationId Parse(string text) => new(Guid.ParseExact(text, "N"));
}
