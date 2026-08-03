using IdeaBoard.Domain.Primitives;

namespace IdeaBoard.Infrastructure;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

public sealed class GuidGenerator : IIdGenerator
{
    public Guid NewGuid() => Guid.NewGuid();
}
