using StackDuel.Application.Messaging.Messages;

namespace StackDuel.Infrastructure.Persistence.Repositories;

internal interface IOutboxMessageRepository
{
    Task<IReadOnlyList<ClaimedOutboxMessage>> ClaimBatchAsync(
        int batchSize,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken
    );
}

internal sealed record ClaimedOutboxMessage(OutboxEventMessage Message, int AttemptCount, string LockOwner);
