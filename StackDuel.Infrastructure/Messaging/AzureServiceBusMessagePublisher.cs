using Azure.Messaging.ServiceBus;
using StackDuel.Application.Messaging;
using System.Text.Json;

namespace StackDuel.Infrastructure.Messaging;

internal sealed class AzureServiceBusMessagePublisher(ServiceBusClient client) : IMessagePublisher
{
    public async Task PublishAsync<T>(T message, CancellationToken cancellationToken = default)
        where T : class, IMessage
    {
        await using var sender = client.CreateSender(QueueNames.ForType<T>());
        await sender.SendMessageAsync(CreateServiceBusMessage(message), cancellationToken);
    }

    public async Task PublishBatchAsync<T>(
        IReadOnlyCollection<T> messages,
        CancellationToken cancellationToken = default
    )
        where T : class, IMessage
    {
        if (messages.Count == 0)
            return;

        await using var sender = client.CreateSender(QueueNames.ForType<T>());
        ServiceBusMessageBatch batch = await sender.CreateMessageBatchAsync(cancellationToken);

        try
        {
            foreach (T message in messages)
            {
                ServiceBusMessage serviceBusMessage = CreateServiceBusMessage(message);
                if (batch.TryAddMessage(serviceBusMessage))
                    continue;

                if (batch.Count == 0)
                    throw new InvalidOperationException(
                        $"Message {serviceBusMessage.MessageId} exceeds the Azure Service Bus message size limit."
                    );

                await sender.SendMessagesAsync(batch, cancellationToken);
                batch.Dispose();
                batch = await sender.CreateMessageBatchAsync(cancellationToken);

                if (!batch.TryAddMessage(serviceBusMessage))
                    throw new InvalidOperationException(
                        $"Message {serviceBusMessage.MessageId} exceeds the Azure Service Bus message size limit."
                    );
            }

            if (batch.Count > 0)
                await sender.SendMessagesAsync(batch, cancellationToken);
        }
        finally
        {
            batch.Dispose();
        }
    }

    private static ServiceBusMessage CreateServiceBusMessage<T>(T message)
        where T : class, IMessage
    {
        var serviceBusMessage = new ServiceBusMessage(JsonSerializer.Serialize(message))
        {
            ContentType = "application/json",
        };

        if (message is IIdempotentMessage idempotentMessage)
            serviceBusMessage.MessageId = idempotentMessage.IdempotencyKey;

        return serviceBusMessage;
    }

    /// <summary>
    /// Schedules delayed delivery natively via Azure Service Bus. Returns the sequence number
    /// so the caller can cancel it later (e.g. if the game is forfeited before its time limit
    /// elapses) via CancelScheduledAsync.
    /// </summary>
    public async Task<long> PublishScheduledAsync<T>(
        T message,
        DateTimeOffset scheduledEnqueueTimeUtc,
        CancellationToken cancellationToken = default
    )
        where T : class, IMessage
    {
        await using var sender = client.CreateSender(QueueNames.ForType<T>());
        var sbMessage = new ServiceBusMessage(JsonSerializer.Serialize(message));
        return await sender.ScheduleMessageAsync(sbMessage, scheduledEnqueueTimeUtc, cancellationToken);
    }

    public async Task CancelScheduledAsync<T>(long sequenceNumber, CancellationToken cancellationToken = default)
        where T : class, IMessage
    {
        await using var sender = client.CreateSender(QueueNames.ForType<T>());

        try
        {
            await sender.CancelScheduledMessageAsync(sequenceNumber, cancellationToken);
        }
        catch (ServiceBusException ex) when (ex.Reason == ServiceBusFailureReason.MessageNotFound)
        {
            // Already delivered/expired/cancelled — nothing to do. The consumer's own
            // idempotency check is the real safety net here, not this cancel call succeeding.
        }
    }
}