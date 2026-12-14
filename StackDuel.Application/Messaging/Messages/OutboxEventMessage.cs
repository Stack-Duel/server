using StackDuel.Application.Messaging;
using System.Text.Json;

namespace StackDuel.Application.Messaging.Messages;

public sealed record OutboxEventMessage(
    Guid OutboxMessageId,
    Guid EventTypeId,
    string EventTypeCode,
    short SchemaVersion,
    string AggregateType,
    Guid AggregateId,
    JsonElement Payload,
    DateTime OccurredAt
) : IOutboundMessage, IIdempotentMessage
{
    public static string QueueName => "outbox-events";

    public string IdempotencyKey => OutboxMessageId.ToString("N");
}
