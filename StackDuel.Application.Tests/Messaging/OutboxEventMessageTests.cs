using StackDuel.Application.Messaging.Messages;
using System.Text.Json;

namespace StackDuel.Application.Tests.Messaging;

public sealed class OutboxEventMessageTests
{
    private static OutboxEventMessage Create(Guid outboxMessageId) => new(
        outboxMessageId,
        Guid.NewGuid(),
        "bug.reported",
        1,
        "FeedbackSubmission",
        Guid.NewGuid(),
        JsonDocument.Parse("""{"value":1}""").RootElement,
        DateTime.UtcNow
    );

    [Fact]
    public void TheIdempotencyKeyIsTheOutboxRowIdSoARedeliveryIsRecognised()
    {
        Guid outboxMessageId = Guid.NewGuid();

        OutboxEventMessage message = Create(outboxMessageId);

        Assert.Equal(outboxMessageId.ToString("N"), message.IdempotencyKey);
        Assert.Equal(Create(outboxMessageId).IdempotencyKey, message.IdempotencyKey);
    }

    [Fact]
    public void EveryOutboxEventSharesOneQueue()
    {
        Assert.Equal("outbox-events", OutboxEventMessage.QueueName);
    }
}