using StackDuel.Application.Messaging;

namespace StackDuel.Application.Messaging.Messages;

public sealed record OutboxMessagesAvailableMessage : IMessage
{
    public static string QueueName => "outbox-messages-available";
}
