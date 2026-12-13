namespace StackDuel.Infrastructure.Persistence;

internal sealed class OutboxEventType
{
    public Guid Id { get; private set; }
    public string Code { get; private set; } = null!;
    public string Description { get; private set; } = null!;
}
