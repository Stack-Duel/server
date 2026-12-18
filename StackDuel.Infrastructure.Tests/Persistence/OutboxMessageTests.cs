using StackDuel.Infrastructure.Persistence;

namespace StackDuel.Infrastructure.Tests.Persistence;

public sealed class OutboxMessageTests
{
    private static OutboxMessage Create(DateTime occurredAt) =>
        new(Guid.NewGuid(), "FeedbackSubmission", Guid.NewGuid(), new { Value = 1 }, occurredAt);

    [Fact]
    public void ANewMessageIsImmediatelyAvailableAndUnclaimed()
    {
        OutboxMessage message = Create(DateTime.UtcNow);

        Assert.Equal(message.CreatedAt, message.AvailableAt);
        Assert.Equal(0, message.AttemptCount);
        Assert.Null(message.LockedBy);
        Assert.Null(message.LockedUntil);
        Assert.Null(message.PublishedAt);
        Assert.Null(message.LastError);
    }

    [Fact]
    public void ANewMessageCarriesTheFirstSchemaVersionAndItsSerializedPayload()
    {
        OutboxMessage message = Create(DateTime.UtcNow);

        Assert.Equal((short)1, message.SchemaVersion);
        Assert.Equal("FeedbackSubmission", message.AggregateType);
        Assert.Equal("{\"Value\":1}", message.Payload);
        Assert.NotEqual(Guid.Empty, message.Id);
    }

    [Fact]
    public void AnUnspecifiedOccurrenceTimeIsRecordedAsUtc()
    {
        DateTime occurredAt = new(2026, 12, 17, 8, 30, 0, DateTimeKind.Unspecified);

        OutboxMessage message = Create(occurredAt);

        Assert.Equal(DateTimeKind.Utc, message.OccurredAt.Kind);
        Assert.Equal(occurredAt, message.OccurredAt, TimeSpan.Zero);
    }
}