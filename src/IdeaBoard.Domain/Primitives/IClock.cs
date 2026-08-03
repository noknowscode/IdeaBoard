namespace IdeaBoard.Domain.Primitives;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public interface IIdGenerator
{
    Guid NewGuid();
}
