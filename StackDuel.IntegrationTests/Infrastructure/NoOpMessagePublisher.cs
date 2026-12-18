using StackDuel.Application.Messaging;

namespace StackDuel.IntegrationTests.Infrastructure;

internal sealed class NoOpMessagePublisher : IMessagePublisher
{
    public Task PublishAsync<T>(T message, CancellationToken cancellationToken = default)
        where T : class, IMessage => Task.CompletedTask;

    public Task PublishBatchAsync<T>(IReadOnlyCollection<T> messages, CancellationToken cancellationToken = default)
        where T : class, IMessage => Task.CompletedTask;

    public Task<long> PublishScheduledAsync<T>(
        T message,
        DateTimeOffset scheduledEnqueueTimeUtc,
        CancellationToken cancellationToken = default
    )
        where T : class, IMessage => Task.FromResult(0L);

    public Task CancelScheduledAsync<T>(long sequenceNumber, CancellationToken cancellationToken = default)
        where T : class, IMessage => Task.CompletedTask;
}