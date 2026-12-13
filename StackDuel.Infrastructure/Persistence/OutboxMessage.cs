using System.Text.Json;

namespace StackDuel.Infrastructure.Persistence;

internal sealed class OutboxMessage
{
    private OutboxMessage() { }

    public OutboxMessage(Guid eventTypeId, string aggregateType, Guid aggregateId, object payload, DateTime occurredAt)
    {
        Id = Guid.NewGuid();
        EventTypeId = eventTypeId;
        AggregateType = aggregateType;
        AggregateId = aggregateId;
        Payload = JsonSerializer.Serialize(payload, payload.GetType());
        OccurredAt = DateTime.SpecifyKind(occurredAt, DateTimeKind.Utc);
        CreatedAt = DateTime.UtcNow;
        AvailableAt = CreatedAt;
    }

    public Guid Id { get; private set; }
    public Guid EventTypeId { get; private set; }
    public short SchemaVersion { get; private set; } = 1;
    public string AggregateType { get; private set; } = null!;
    public Guid AggregateId { get; private set; }
    public string Payload { get; private set; } = null!;
    public DateTime OccurredAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime AvailableAt { get; private set; }
    public int AttemptCount { get; private set; }
    public string? LockedBy { get; private set; }
    public DateTime? LockedUntil { get; private set; }
    public DateTime? PublishedAt { get; private set; }
    public string? LastError { get; private set; }
}
